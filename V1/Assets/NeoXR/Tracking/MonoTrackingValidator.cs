using System;
using UnityEngine;

namespace NeoXR.Tracking
{
    // Call on one thread, using app-monotonic time sampled at observation.
    public sealed class MonoTrackingValidator
    {
        public const long HeartbeatPeriodNs = 50_000_000;
        public const long MaxHeartbeatGapNs = 100_000_000;
        public const long MaxCameraAgeNs = 200_000_000;
        private const double RotationNormSquaredTolerance = 0.01;

        private readonly string calibrationVersion;
        private long? lastObservedNs;
        private long? lastCameraTimeNs;
        private long? lastUniqueCameraObservedNs;
        private long? lastPoseTimeNs;
        private InvalidReason? clockReset;
        private PoseHeartbeat lastHeartbeat;
        private long cameraDeadline;
        private long heartbeatDeadline;
        private long stableSince;

        public MonoTrackingValidator(string calibrationVersion)
        {
            this.calibrationVersion = calibrationVersion;
            BeginGeneration();
        }

        public long Generation { get; private set; }
        public long WorldEpoch => Generation;

        public long BeginGeneration()
        {
            Generation = checked(Generation + 1);
            lastObservedNs = null;
            lastCameraTimeNs = null;
            lastUniqueCameraObservedNs = null;
            lastPoseTimeNs = null;
            clockReset = null;
            lastHeartbeat = default;
            cameraDeadline = 0;
            heartbeatDeadline = 0;
            stableSince = -1;
            return Generation;
        }

        public CameraObservation ObserveCamera(
            long generation, long sourceSequence, long? cameraTimeNs, long observedMonotonicNs)
        {
            var stamp = new ObservationStamp(generation, ObservationSource.CameraFrame,
                sourceSequence, cameraTimeNs, ClockDomain.ArCameraCapture, observedMonotonicNs,
                calibrationVersion);
            var reason = ValidateObservation(stamp);
            if (reason == InvalidReason.None)
            {
                reason = cameraTimeNs.HasValue
                    ? ValidateSourceTime(cameraTimeNs.Value, ref lastCameraTimeNs)
                    : InvalidReason.MissingCameraTimestamp;
                if (reason == InvalidReason.None)
                {
                    lastUniqueCameraObservedNs = observedMonotonicNs;
                    // Only a new heartbeat can resume output after validity expires.
                    if (GetValidityAt(observedMonotonicNs) == InvalidReason.None)
                        cameraDeadline = Deadline(observedMonotonicNs, MaxCameraAgeNs);
                }
            }

            return new CameraObservation(stamp, reason);
        }

        public PoseHeartbeat ObserveHeartbeat(
            long generation, long sourceSequence, long observedMonotonicNs,
            ProviderTrackingState providerState, string providerReason, Pose? sessionPose,
            long? providerPoseTimeNs = null)
        {
            var stamp = new ObservationStamp(generation, ObservationSource.PoseHeartbeat,
                sourceSequence, providerPoseTimeNs, ClockDomain.ProviderPose, observedMonotonicNs,
                calibrationVersion);
            var reason = ValidateObservation(stamp);
            if (reason == InvalidReason.StaleGeneration)
                return new PoseHeartbeat(stamp, providerState, providerReason, reason, sessionPose, null);

            if (reason == InvalidReason.None && providerPoseTimeNs.HasValue)
                reason = ValidateSourceTime(providerPoseTimeNs.Value, ref lastPoseTimeNs);
            if (reason == InvalidReason.None)
                reason = ValidateTracking(observedMonotonicNs, providerState, sessionPose);

            long? validThroughNs = null;
            if (reason == InvalidReason.None)
            {
                // Inspect the previous deadlines before a new heartbeat overwrites a gap.
                if (stableSince < 0 || GetValidityAt(observedMonotonicNs) != InvalidReason.None)
                    stableSince = observedMonotonicNs;
                heartbeatDeadline = Deadline(observedMonotonicNs, MaxHeartbeatGapNs);
                cameraDeadline = Deadline(lastUniqueCameraObservedNs.Value, MaxCameraAgeNs);
                validThroughNs = Math.Min(heartbeatDeadline, cameraDeadline);
            }

            lastHeartbeat = new PoseHeartbeat(
                stamp, providerState, providerReason, reason, sessionPose, validThroughNs);
            return lastHeartbeat;
        }

        public InvalidReason GetValidityAt(long observedMonotonicNs)
        {
            if (clockReset.HasValue)
                return clockReset.Value;
            if (observedMonotonicNs < 0 ||
                (lastObservedNs.HasValue && observedMonotonicNs < lastObservedNs.Value))
                return InvalidReason.InvalidObservationTime;
            if (lastHeartbeat.Reason != InvalidReason.None)
                return lastHeartbeat.Reason;
            if (observedMonotonicNs <= Math.Min(heartbeatDeadline, cameraDeadline))
                return InvalidReason.None;

            return cameraDeadline < heartbeatDeadline
                ? InvalidReason.CameraStale
                : InvalidReason.HeartbeatGap;
        }

        // A missed Unity tick invalidates the old pose, not necessarily the AR world.
        // Only a fresh frame AND a newly validated heartbeat may restore output.
        public bool CanBridgeRenderGap(long now) =>
            GetValidityAt(now) == InvalidReason.HeartbeatGap &&
            now <= cameraDeadline && lastUniqueCameraObservedNs > lastHeartbeat.Stamp.ObservedMonotonicNs &&
            now - lastHeartbeat.Stamp.ObservedMonotonicNs <= MaxCameraAgeNs;

        public bool IsStableAt(long now) => stableSince >= 0 && now - stableSince >= 1_000_000_000L &&
            GetValidityAt(now) == InvalidReason.None;

        public bool TryGetPose(long observedMonotonicNs, out Pose sessionPose)
        {
            if (GetValidityAt(observedMonotonicNs) == InvalidReason.None)
            {
                sessionPose = lastHeartbeat.ValidSessionPose.Value;
                return true;
            }

            sessionPose = default;
            return false;
        }

        private InvalidReason ValidateObservation(ObservationStamp stamp)
        {
            if (stamp.Generation != Generation)
                return InvalidReason.StaleGeneration;
            if (clockReset.HasValue)
                return clockReset.Value;
            if (stamp.ObservedMonotonicNs < 0)
                return InvalidReason.InvalidObservationTime;
            if (lastObservedNs.HasValue && stamp.ObservedMonotonicNs < lastObservedNs.Value)
                return LatchClockReset(InvalidReason.ObservationClockReset);

            lastObservedNs = stamp.ObservedMonotonicNs;
            return InvalidReason.None;
        }

        private InvalidReason ValidateSourceTime(long sourceTimeNs, ref long? previousTimeNs)
        {
            if (sourceTimeNs < 0)
                return InvalidReason.InvalidSourceTimestamp;
            if (previousTimeNs.HasValue)
            {
                if (sourceTimeNs < previousTimeNs.Value)
                    return LatchClockReset(InvalidReason.SourceTimestampReset);
                if (sourceTimeNs == previousTimeNs.Value)
                    return InvalidReason.DuplicateSourceTimestamp;
            }

            previousTimeNs = sourceTimeNs;
            return InvalidReason.None;
        }

        private InvalidReason LatchClockReset(InvalidReason reason)
        {
            clockReset = reason;
            return reason;
        }

        private InvalidReason ValidateTracking(long observedNs, ProviderTrackingState state, Pose? pose)
        {
            if (state != ProviderTrackingState.Tracking)
                return InvalidReason.ProviderNotTracking;

            if (!pose.HasValue)
                return InvalidReason.MissingPose;

            var position = pose.Value.position;
            var rotation = pose.Value.rotation;
            if (!IsFinite(position.x) || !IsFinite(position.y) || !IsFinite(position.z) ||
                !IsFinite(rotation.x) || !IsFinite(rotation.y) ||
                !IsFinite(rotation.z) || !IsFinite(rotation.w))
                return InvalidReason.NonFiniteTransform;

            double normSquared = (double)rotation.x * rotation.x + (double)rotation.y * rotation.y +
                (double)rotation.z * rotation.z + (double)rotation.w * rotation.w;
            if (Math.Abs(normSquared - 1) > RotationNormSquaredTolerance)
                return InvalidReason.InvalidRotation;
            if (!lastUniqueCameraObservedNs.HasValue)
                return InvalidReason.AwaitingCamera;
            if (observedNs - lastUniqueCameraObservedNs.Value > MaxCameraAgeNs)
                return InvalidReason.CameraStale;

            return InvalidReason.None;
        }

        private static long Deadline(long observedNs, long limitNs) =>
            observedNs > long.MaxValue - limitNs ? long.MaxValue : observedNs + limitNs;

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
