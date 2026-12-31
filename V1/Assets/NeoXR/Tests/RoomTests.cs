using NUnit.Framework;
using UnityEngine;
using NeoXR.Diagnostics;

namespace NeoXR.Tracking.Tests
{
    public class RoomTests
    {
        [TestCase(true, false, false, true)]
        [TestCase(true, true, false, false)]
        [TestCase(true, true, true, true)]
        [TestCase(false, true, true, false)]
        public void CubePlacementSurvivesPendingButHidesOnLoss(bool pose, bool acquired, bool ready, bool visible)
        {
            Assert.AreEqual(visible, ProviderBench.CubeVisible(pose, acquired, ready));
        }

        [Test]
        public void RoomFeedIsIncludedAndImports()
        {
            var shader = Resources.Load<Shader>("RoomFeed");
            Assert.IsNotNull(shader);
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader));
        }

        [TestCase(-.032f, .5f)]
        [TestCase(.032f, 2f)]
        public void EyeCropMatchesInverseWarp(float eye, float z)
        {
            var p = Matrix4x4.Frustum(-.08f,.11f,-.05f,.05f,.1f,20f);
            var point = new Vector3(.12f,.05f,-z);
            var screen = p.MultiplyPoint(point);
            var view = RoomStereo.Crop(p).MultiplyPoint(point - Vector3.right*eye);
            Assert.That(.5f+.25f*view.x+.5f*p.m00*eye/z, Is.EqualTo(.5f+.5f*screen.x).Within(1e-5f));
            Assert.That(view.y, Is.EqualTo(screen.y).Within(1e-5f));
        }
    }
}
