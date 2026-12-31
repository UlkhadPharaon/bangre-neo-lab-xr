using BangreNeoLab.Hands;
using NeoXR.Diagnostics;
using NUnit.Framework;
using Unity.InferenceEngine;
using UnityEngine;

namespace NeoXR.Tracking.Tests
{
    public class PerceptionTests
    {
        [Test]
        public void LoadBothModels()
        {
            var detector = ModelLoader.Load(Resources.Load<ModelAsset>("NeoHands/hand_detector"));
            var landmark = ModelLoader.Load(Resources.Load<ModelAsset>("NeoHands/hand_landmarks_detector"));
            Assert.AreEqual(2, detector.outputs.Count);
            Assert.AreEqual(4, landmark.outputs.Count);
            foreach (var model in new[] { detector, landmark })
            {
                foreach (var layer in model.layers)
                    StringAssert.DoesNotContain("DFT", layer.GetType().Name.ToUpperInvariant());
                foreach (var layer in model.layers)
                    StringAssert.DoesNotContain("STFT", layer.GetType().Name.ToUpperInvariant());
                for (int i = 0; i < model.outputs.Count; i++)
                    Assert.IsTrue(model.outputs.Exists(o => o.name == (i == 0 ? "Identity" : $"Identity_{i}")));
            }
        }

        [Test]
        public void CombinedScanRestartsAfterTrackingLoss()
        {
            var s = new PerceptionSchedule();
            s.Step(0, true, false, .016f);
            Assert.AreEqual(PerceptionSchedule.Phase.Scan, s.Current);
            Assert.IsFalse(s.AllowHand || s.AllowDepth);
            s.Step(5, true, false, .016f);
            Assert.AreEqual(PerceptionSchedule.Phase.Interact, s.Current);
            s.Step(6, false, true, .016f);
            Assert.AreEqual(PerceptionSchedule.Phase.Paused, s.Current);
            Assert.IsFalse(s.AllowDepth || s.AllowHand);
            s.Step(7, true, false, .016f);
            Assert.AreEqual(PerceptionSchedule.Phase.Scan, s.Current);
        }

        [Test]
        public void CombinedDefersDepthDuringInferenceAndSlowFrames()
        {
            var s = new PerceptionSchedule();
            s.Step(0, true, false, .016f);
            s.Step(5, true, false, .016f);
            s.Step(5.1, true, false, .016f);
            Assert.IsTrue(s.AllowHand && !s.AllowDepth);
            s.Step(5.4, true, true, .016f);
            Assert.IsFalse(s.AllowDepth || s.AllowHand);
            s.Step(5.5, true, false, .060f);
            s.Step(5.6, true, false, .016f);
            Assert.IsFalse(s.AllowDepth || s.AllowHand);
            s.Step(5.7, true, false, .016f);
            Assert.IsTrue(s.AllowDepth && !s.AllowHand);
            s.Step(5.8, true, false, .016f);
            Assert.IsTrue(s.AllowHand && !s.AllowDepth);
        }

        [Test]
        public void PinchReleasesOnLoss()
        {
            var p = new PinchDetector();
            Assert.IsTrue(p.Update(.02f));
            Assert.IsTrue(p.Update(.035f));
            p.Reset();
            Assert.IsFalse(p.Update(.035f));
            Assert.IsTrue(p.Update(.02f));
            Assert.IsFalse(p.Update(.05f));
        }

        [Test]
        public void InvertCroppedRotatedDisplay()
        {
            var m = Matrix4x4.zero;
            m.m01 = -.5f; m.m10 = 1; m.m21 = .75f;
            Assert.IsTrue(PerceptionMath.TryScreen(m, new Vector2(.75f,.625f),out var p));
            Assert.AreEqual(new Vector2(.25f,.75f),p);
            Assert.IsFalse(PerceptionMath.TryScreen(Matrix4x4.zero,Vector2.zero,out _));
        }

        [Test]
        public void DepthRejectsStaleOrMismatchedPairs()
        {
            Assert.IsTrue(PerceptionMath.NewPair(2,2,1));
            Assert.IsFalse(PerceptionMath.NewPair(2,2,2));
            Assert.IsFalse(PerceptionMath.NewPair(2,3,1));
            Assert.IsFalse(PerceptionMath.NewPair(double.NaN,double.NaN,1));
            int[] mm = { 9100, 1200, 1100, 1000, 32000 };
            Assert.IsTrue(float.IsNaN(PerceptionMath.MedianMeters(mm,2)));
            Assert.AreEqual(1.15f,PerceptionMath.MedianMeters(mm,4),1e-5f);
        }
    }
}
