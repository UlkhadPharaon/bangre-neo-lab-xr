using UnityEngine;

namespace NeoXR.Tracking
{
    public enum ProviderTrackingState
    {
        Unknown,
        NotTracking,
        Tracking
    }

    public enum ObservationSource
    {
        CameraFrame,
        PoseHeartbeat
    }

    public enum ClockDomain
    {
        Unavailable,
        AppMonotonic,
        ArCameraCapture,
        ProviderPose
    }

    public enum InvalidReason
    {
        AwaitingHeartbeat,
        None,
        StaleGeneration,
        InvalidObservationTime,
        ObservationClockReset,
        ProviderNotTracking,
        MissingPose,
        NonFiniteTransform,
        InvalidRotation,
        MissingCameraTimestamp,
        InvalidSourceTimestamp,
        DuplicateSourceTimestamp,
        SourceTimestampReset,
        AwaitingCamera,
        CameraStale,
        HeartbeatGap
    }

    public readonly struct ObservationStamp
    {
        internal ObservationStamp(
            long generation, ObservationSource source, long sourceSequence, long? sourceTimeNs,
            ClockDomain sourceClock, long observedMonotonicNs, string calibrationVersion)
        {
            Generation = generation;
            // The mono bench opens a fresh world epoch on every producer generation.
            WorldEpoch = generation;
            Source = source;
            SourceSequence = sourceSequence;
            SourceTimeNs = sourceTimeNs;
            SourceClock = sourceTimeNs.HasValue ? sourceClock : ClockDomain.Unavailable;
            ObservedMonotonicNs = observedMonotonicNs;
            CalibrationVersion = calibrationVersion;
        }

        public long Generation { get; }
        public long WorldEpoch { get; }
        public ObservationSource Source { get; }
        public long SourceSequence { get; }
        public long? SourceTimeNs { get; }
        public ClockDomain SourceClock { get; }
        public long ObservedMonotonicNs { get; }
        public ClockDomain ObservationClock => ClockDomain.AppMonotonic;
        public string CalibrationVersion { get; }
    }

    public readonly struct CameraObservation
    {
        internal CameraObservation(ObservationStamp stamp, InvalidReason reason)
        {
            Stamp = stamp;
            Reason = reason;
        }

        public ObservationStamp Stamp { get; }
        public InvalidReason Reason { get; }
        public bool IsUnique => Reason == InvalidReason.None;
    }

    public readonly struct PoseHeartbeat
    {
        internal PoseHeartbeat(
            ObservationStamp stamp, ProviderTrackingState providerState, string providerReason,
            InvalidReason reason, Pose? sessionPose, long? validThroughMonotonicNs)
        {
            Stamp = stamp;
            ProviderState = providerState;
            ProviderReason = providerReason;
            Reason = reason;
            ValidSessionPose = reason == InvalidReason.None ? sessionPose : null;
            ValidThroughMonotonicNs = validThroughMonotonicNs;
        }

        public ObservationStamp Stamp { get; }
        public ProviderTrackingState ProviderState { get; }
        public string ProviderReason { get; }
        public InvalidReason Reason { get; }
        public Pose? ValidSessionPose { get; }
        public long? ValidThroughMonotonicNs { get; }
    }
}
