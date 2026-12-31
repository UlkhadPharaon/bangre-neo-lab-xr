using NUnit.Framework;
using UnityEngine;

namespace NeoXR.Tracking.Tests
{
    public sealed class MonoTrackingValidatorTests
    {
        private const long Ms = 1_000_000;
        private static readonly Pose SessionPose = new Pose(new Vector3(0.5f, 0, 0), Quaternion.identity);

        [Test]
        public void InvalidStateDoesNotClaimTracking()
        {
            var validator = new MonoTrackingValidator("identity");
            long generation = validator.Generation;
            Assert.That(validator.GetValidityAt(0), Is.EqualTo(InvalidReason.AwaitingHeartbeat));
            Assert.That(Heartbeat(validator, 1, 0).Reason, Is.EqualTo(InvalidReason.AwaitingCamera));
            validator.ObserveCamera(generation, 1, 1000, 0);
            Assert.That(Heartbeat(validator, 2, 0).ValidSessionPose.HasValue, Is.True);

            var limited = validator.ObserveHeartbeat(
                generation, 3, 50 * Ms, ProviderTrackingState.NotTracking, "InsufficientFeatures", SessionPose);
            Assert.That(limited.Reason, Is.EqualTo(InvalidReason.ProviderNotTracking));
            Assert.That(limited.ProviderReason, Is.EqualTo("InsufficientFeatures"));
            Assert.That(limited.ValidSessionPose.HasValue, Is.False);
            Assert.That(validator.TryGetPose(50 * Ms, out _), Is.False);

            Assert.That(Heartbeat(validator, 4, 60 * Ms).Reason, Is.EqualTo(InvalidReason.None));
            Assert.That(validator.TryGetPose(160 * Ms, out var pose), Is.True);
            Assert.That(pose.position, Is.EqualTo(SessionPose.position));
            Assert.That(validator.GetValidityAt(160 * Ms + 1), Is.EqualTo(InvalidReason.HeartbeatGap));
            validator.ObserveCamera(generation, 2, 1001, 161 * Ms);
            Assert.That(validator.TryGetPose(161 * Ms, out _), Is.False);
            Assert.That(Heartbeat(validator, 5, 161 * Ms).Reason, Is.EqualTo(InvalidReason.None));
        }

        [Test]
        public void MissingPoseTimestampDoesNotUseImageTime()
        {
            var validator = new MonoTrackingValidator("identity");
            validator.ObserveCamera(validator.Generation, 1, 800_000_000, 10 * Ms);
            var heartbeat = Heartbeat(validator, 1, 15 * Ms);

            Assert.That(heartbeat.Reason, Is.EqualTo(InvalidReason.None));
            Assert.That(heartbeat.Stamp.SourceTimeNs.HasValue, Is.False);
            Assert.That(heartbeat.Stamp.SourceClock, Is.EqualTo(ClockDomain.Unavailable));
            Assert.That(heartbeat.Stamp.ObservedMonotonicNs, Is.EqualTo(15 * Ms));
            Assert.That(validator.ObserveHeartbeat(
                validator.Generation, 2, 20 * Ms, ProviderTrackingState.Tracking, null, null).Reason,
                Is.EqualTo(InvalidReason.MissingPose));
        }

        [Test]
        public void CameraTimestampDedupSeparatesReprojectionOrReset()
        {
            var validator = new MonoTrackingValidator("identity");
            long generation = validator.Generation;
            var missing = validator.ObserveCamera(generation, 1, null, 0);
            Assert.That(missing.Reason, Is.EqualTo(InvalidReason.MissingCameraTimestamp));
            Assert.That(validator.ObserveCamera(generation, 2, 500, 0).IsUnique, Is.True);
            Assert.That(Heartbeat(validator, 1, 150 * Ms).Reason, Is.EqualTo(InvalidReason.None));

            var repeated = validator.ObserveCamera(generation, 3, 500, 190 * Ms);
            Assert.That(repeated.IsUnique, Is.False);
            Assert.That(repeated.Reason, Is.EqualTo(InvalidReason.DuplicateSourceTimestamp));
            Assert.That(validator.GetValidityAt(200 * Ms), Is.EqualTo(InvalidReason.None));
            Assert.That(validator.GetValidityAt(200 * Ms + 1), Is.EqualTo(InvalidReason.CameraStale));
            Assert.That(Heartbeat(validator, 2, 201 * Ms).Reason, Is.EqualTo(InvalidReason.CameraStale));

            Assert.That(validator.ObserveCamera(generation, 4, 501, 202 * Ms).IsUnique, Is.True);
            Assert.That(Heartbeat(validator, 3, 203 * Ms).Reason, Is.EqualTo(InvalidReason.None));
            var reset = validator.ObserveCamera(generation, 5, 1, 204 * Ms);
            Assert.That(reset.Reason, Is.EqualTo(InvalidReason.SourceTimestampReset));
            Assert.That(validator.TryGetPose(204 * Ms, out _), Is.False);
            Assert.That(validator.ObserveCamera(generation, 6, 502, 205 * Ms).IsUnique, Is.False);

            long restarted = validator.BeginGeneration();
            Assert.That(validator.ObserveCamera(restarted, 1, 1, 206 * Ms).IsUnique, Is.True);
            Assert.That(Heartbeat(validator, 1, 207 * Ms).Reason, Is.EqualTo(InvalidReason.None));
            Assert.That(Heartbeat(validator, 2, 390 * Ms).Reason, Is.EqualTo(InvalidReason.None));
            Assert.That(validator.ObserveCamera(restarted, 2, 2, 405 * Ms).IsUnique, Is.True);
            Assert.That(validator.TryGetPose(407 * Ms, out _), Is.True);
        }

        [Test]
        public void GenerationDropsStaleObservation()
        {
            var validator = new MonoTrackingValidator("identity");
            long oldGeneration = validator.Generation;
            validator.ObserveCamera(oldGeneration, 1, 1000, 10 * Ms);
            Assert.That(Heartbeat(validator, 1, 11 * Ms).Reason, Is.EqualTo(InvalidReason.None));

            long generation = validator.BeginGeneration();
            Assert.That(generation, Is.GreaterThan(oldGeneration));
            Assert.That(validator.WorldEpoch, Is.EqualTo(generation));
            Assert.That(validator.TryGetPose(12 * Ms, out _), Is.False);
            long delayedArrival = 1000 * Ms;
            var lateCamera = validator.ObserveCamera(oldGeneration, 2, 1001, delayedArrival);
            Assert.That(lateCamera.Reason, Is.EqualTo(InvalidReason.StaleGeneration));
            Assert.That(lateCamera.Stamp.WorldEpoch, Is.EqualTo(oldGeneration));
            Assert.That(Heartbeat(validator, 1, 13 * Ms).Reason, Is.EqualTo(InvalidReason.AwaitingCamera));

            Assert.That(validator.ObserveCamera(generation, 1, 1, 14 * Ms).IsUnique, Is.True);
            Assert.That(Heartbeat(validator, 2, 15 * Ms).Reason, Is.EqualTo(InvalidReason.None));
            var latePose = validator.ObserveHeartbeat(oldGeneration, 2, delayedArrival,
                ProviderTrackingState.NotTracking, "old state", SessionPose);
            Assert.That(latePose.Reason, Is.EqualTo(InvalidReason.StaleGeneration));
            Assert.That(validator.TryGetPose(16 * Ms, out _), Is.True);

            var earlierArrival = validator.ObserveCamera(generation, 2, 2, 14 * Ms);
            Assert.That(earlierArrival.Reason, Is.EqualTo(InvalidReason.ObservationClockReset));
            Assert.That(validator.TryGetPose(16 * Ms, out _), Is.False);
        }

        [Test]
        public void NonFiniteTransformIsInvalid()
        {
            var validator = new MonoTrackingValidator("identity");
            long generation = validator.Generation;
            validator.ObserveCamera(generation, 1, 1000, 0);
            var badPosition = new Pose(new Vector3(float.NaN, 0, 0), Quaternion.identity);
            var badRotation = new Pose(Vector3.zero, new Quaternion(0, float.PositiveInfinity, 0, 1));
            var zeroRotation = new Pose(Vector3.zero, new Quaternion(0, 0, 0, 0));

            Assert.That(validator.ObserveHeartbeat(
                generation, 1, 0, ProviderTrackingState.Tracking, null, badPosition).Reason,
                Is.EqualTo(InvalidReason.NonFiniteTransform));
            var heartbeat = validator.ObserveHeartbeat(
                generation, 2, Ms, ProviderTrackingState.Tracking, null, badRotation);
            Assert.That(heartbeat.Reason, Is.EqualTo(InvalidReason.NonFiniteTransform));
            Assert.That(heartbeat.ValidSessionPose.HasValue, Is.False);
            Assert.That(validator.ObserveHeartbeat(
                generation, 3, 2 * Ms, ProviderTrackingState.Tracking, null, zeroRotation).Reason,
                Is.EqualTo(InvalidReason.InvalidRotation));
            Assert.That(validator.TryGetPose(2 * Ms, out _), Is.False);
        }

        [Test]
        public void TraceSchemaKeepsClockTags()
        {
            var validator = new MonoTrackingValidator("fixture-v1");
            long generation = validator.Generation;
            var camera = validator.ObserveCamera(generation, 14, 9_000_000_000, 5 * Ms);
            var heartbeat = validator.ObserveHeartbeat(
                generation, 27, 6 * Ms, ProviderTrackingState.Tracking, null, SessionPose, 43);
            Assert.That(heartbeat.Reason, Is.EqualTo(InvalidReason.None));

            Assert.That(camera.Stamp.Source, Is.EqualTo(ObservationSource.CameraFrame));
            Assert.That(camera.Stamp.SourceSequence, Is.EqualTo(14));
            Assert.That(camera.Stamp.SourceTimeNs, Is.EqualTo(9_000_000_000));
            Assert.That(camera.Stamp.SourceClock, Is.EqualTo(ClockDomain.ArCameraCapture));
            Assert.That(camera.Stamp.ObservationClock, Is.EqualTo(ClockDomain.AppMonotonic));
            Assert.That(camera.Stamp.ObservedMonotonicNs, Is.EqualTo(5 * Ms));
            Assert.That(camera.Stamp.Generation, Is.EqualTo(generation));
            Assert.That(camera.Stamp.WorldEpoch, Is.EqualTo(validator.WorldEpoch));
            Assert.That(camera.Stamp.CalibrationVersion, Is.EqualTo("fixture-v1"));

            Assert.That(heartbeat.Stamp.Source, Is.EqualTo(ObservationSource.PoseHeartbeat));
            Assert.That(heartbeat.Stamp.SourceSequence, Is.EqualTo(27));
            Assert.That(heartbeat.Stamp.SourceTimeNs, Is.EqualTo(43));
            Assert.That(heartbeat.Stamp.SourceClock, Is.EqualTo(ClockDomain.ProviderPose));
            Assert.That(heartbeat.Stamp.ObservationClock, Is.EqualTo(ClockDomain.AppMonotonic));
            Assert.That(heartbeat.Stamp.ObservedMonotonicNs, Is.EqualTo(6 * Ms));
            Assert.That(heartbeat.Stamp.Generation, Is.EqualTo(generation));
            Assert.That(heartbeat.Stamp.WorldEpoch, Is.EqualTo(validator.WorldEpoch));
            Assert.That(heartbeat.Stamp.CalibrationVersion, Is.EqualTo("fixture-v1"));
            Assert.That(heartbeat.ValidThroughMonotonicNs, Is.EqualTo(106 * Ms));

            var repeatedPose = validator.ObserveHeartbeat(
                generation, 28, 7 * Ms, ProviderTrackingState.Tracking, null, SessionPose, 43);
            Assert.That(repeatedPose.Reason, Is.EqualTo(InvalidReason.DuplicateSourceTimestamp));
            var resetPose = validator.ObserveHeartbeat(
                generation, 29, 8 * Ms, ProviderTrackingState.Tracking, null, SessionPose, 42);
            Assert.That(resetPose.Reason, Is.EqualTo(InvalidReason.SourceTimestampReset));
            Assert.That(Heartbeat(validator, 30, 9 * Ms).Reason, Is.EqualTo(InvalidReason.SourceTimestampReset));
        }

        private static PoseHeartbeat Heartbeat(
            MonoTrackingValidator validator, long sequence, long observedMonotonicNs) =>
            validator.ObserveHeartbeat(validator.Generation, sequence, observedMonotonicNs,
                ProviderTrackingState.Tracking, null, SessionPose);
    }
}
