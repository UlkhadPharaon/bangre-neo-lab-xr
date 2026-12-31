using NUnit.Framework;
using UnityEngine;

namespace NeoXR.Tracking.Tests
{
    public sealed class StereoBenchTests
    {
        [Test]
        public void RotatedMountComposesOnceAndKeepsParallelEyes()
        {
            var camera = new Pose(Vector3.forward, Quaternion.Euler(0, 90, 0));
            var mount = new Pose(Vector3.forward * .1f, Quaternion.Euler(0, 0, 90));
            var rig = new BenchStereo(mount, .064f, 1, 2);
            Assert.IsTrue(rig.TryViews(camera, out var l, out var r));
            Assert.Less(Vector3.Distance(l.position, new Vector3(.1f, -.032f, 1)), 1e-5f);
            Assert.Less(Vector3.Distance(r.position, new Vector3(.1f, .032f, 1)), 1e-5f);
            Assert.AreEqual(l.rotation, r.rotation);
            Assert.AreEqual(Vector3.forward, camera.position);
            Assert.Less(Vector3.Distance(camera.forward, Vector3.right), 1e-5f);
        }

        [Test]
        public void AsymmetricFrustaMeetOnlyAtScreenPlane()
        {
            var rig = new BenchStereo(Pose.identity, .064f, 1, 2);
            Assert.Greater(rig.LeftProjection.m02, 0);
            Assert.AreEqual(-rig.LeftProjection.m02, rig.RightProjection.m02, 1e-6f);
            Assert.AreEqual(0, rig.LeftProjection.MultiplyPoint(new Vector3(.032f, 0, -2)).x, 1e-6f);
            Assert.Greater(rig.LeftProjection.MultiplyPoint(new Vector3(.032f, 0, -1)).x, 0);
            Assert.Less(rig.RightProjection.MultiplyPoint(new Vector3(-.032f, 0, -1)).x, 0);
        }

        [Test]
        public void NoViewsWhenTrackingIsInvalid()
        {
            var rig = new BenchStereo(Pose.identity, .064f, 1, 2);
            Assert.IsFalse(rig.TryViews(null, out _, out _));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new BenchStereo(Pose.identity, float.NaN, 1, 2));
        }

        [Test]
        public void Km7StallRequiresANewPoseButDoesNotDiscardFreshCamera()
        {
            var v = new MonoTrackingValidator("test");
            var g = v.Generation;
            v.ObserveCamera(g, 1, 1, 26614904852L);
            v.ObserveHeartbeat(g, 2, 26623617852L, ProviderTrackingState.Tracking, null, Pose.identity);
            const long now = 26739237314L;
            Assert.IsFalse(v.CanBridgeRenderGap(now));
            v.ObserveCamera(g, 3, 2, 26715365544L);
            Assert.IsTrue(v.CanBridgeRenderGap(now));
            Assert.IsFalse(v.TryGetPose(now, out _));
            Assert.IsFalse(v.CanBridgeRenderGap(26823617853L));
            var fresh = new Pose(Vector3.right, Quaternion.identity);
            v.ObserveHeartbeat(g, 4, now, ProviderTrackingState.Tracking, null, fresh);
            Assert.IsTrue(v.TryGetPose(now, out var pose));
            Assert.AreEqual(fresh.position, pose.position);
            Assert.IsFalse(v.IsStableAt(now));
            v.ObserveHeartbeat(g, 5, now + 1, ProviderTrackingState.NotTracking, null, fresh);
            Assert.IsFalse(v.TryGetPose(now + 1, out _));
            Assert.IsFalse(v.CanBridgeRenderGap(now + 1));
        }

        [Test]
        public void StallDuringWarmupRestartsContinuousTracking()
        {
            var v = new MonoTrackingValidator("test");
            for (int i = 0; i <= 40; i++)
            {
                long t = i * 50_000_000L + (i >= 20 ? 150_000_000L : 0);
                v.ObserveCamera(v.Generation, i, t, t);
                v.ObserveHeartbeat(v.Generation, i, t, ProviderTrackingState.Tracking, null, Pose.identity);
                Assert.AreEqual(i == 40, v.IsStableAt(t), $"heartbeat {i}");
            }
            v.BeginGeneration();
            Assert.IsFalse(v.IsStableAt(0));
        }
    }
}
