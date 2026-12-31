using NUnit.Framework;
using NeoXR.Diagnostics;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.TestTools;
using System.Collections;
using System.Reflection;
using System;
using Unity.Collections;
using Unity.InferenceEngine;
using BangreNeoLab.Hands;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace NeoXR.Tracking.Tests
{
    public class LabTests
    {
        [Test]
        public void RearCameraSidesAndManualCorrection()
        {
            Assert.IsTrue(HandBench.RearLeft(false,false,false,false));
            Assert.IsFalse(HandBench.RearLeft(true,false,false,false));
            Assert.IsTrue(HandBench.RearLeft(true,true,false,false));
            Assert.AreNotEqual(HandBench.RearLeft(true,false,true,false),HandBench.RearLeft(true,false,true,true));
        }
        [Test]
        public void BothIndexMarkersUseViewportWithoutPanelOffset()
        {
            var left=new Vector2[21];var right=new Vector2[21];
            left[8]=new Vector2(.25f,.75f);right[8]=new Vector2(.75f,.25f);
            var size=new Vector2(1000,660);
            Assert.AreEqual(new Vector2(-250,165),LabHud.IndexPoint(left,size));
            Assert.AreEqual(new Vector2(250,-165),LabHud.IndexPoint(right,size));
        }
        [Test]
        public void FrenchQuestionsStayWithinChapter()
        {
            var book=Chapter.Load();
            Assert.AreEqual(book.lessons[0].example,LabDirector.AnswerQuestion(book,2,"C’est quoi la concentration ?"));
            Assert.AreEqual(book.lessons[0].basics,LabDirector.AnswerQuestion(book,2,"Qu’est-ce qu’une HÉMATIE ?"));
            StringAssert.Contains("ne reconnais",LabDirector.AnswerQuestion(book,0,"Quel temps fait-il ?"));
        }
        [Test]
        public void MutedGazeDoesNotTrigger()
        {
            var dwell=new Dwell();
            for(int i=0;i<600;i++)Assert.IsFalse(dwell.Step(0,1f/60));
        }
        [Test]
        public void SlowTrialDoesNotBounceBackToSixty()
        {
            var b=new FrameBudget();
            for(int i=0;i<4;i++) b.Sample(true,false,0,30,34);
            Assert.AreEqual(60,b.Target);
            b.Sample(true,false,0,44,90);
            Assert.AreEqual(30,b.Sample(true,false,0,44,90));
            for(int i=0;i<30;i++) Assert.AreEqual(30,b.Sample(true,false,0,30,34));
        }
        [Test]
        public void SplitHandsAndHeatLimitRendering()
        {
            var b=new FrameBudget();
            for(int i=0;i<12;i++) Assert.AreEqual(30,b.Sample(true,true,0,30,34));
            for(int i=0;i<4;i++) b.Sample(true,false,0,30,34);
            Assert.AreEqual(60,b.Target);
            Assert.AreEqual(30,b.Sample(true,false,1,60,17));
        }
        [Test]
        public void RangeIsBounded()
        {
            Assert.AreEqual(.70f,LabPolicy.Distance(-2));
            Assert.AreEqual(5,LabPolicy.Distance(10));
        }

        [TestCase(52,7,100)]
        [TestCase(64,0,92)]
        [TestCase(80,-7,65)]
        public void OpticalCentersRespectCutoutAndSeparation(float lens,float height,float visible)
        {
            var safe=new Rect(108,0,2292,1080);
            Rect Eye(int side)=>Viewer.Window(side,new Vector2(2400,1080),safe,157,lens,height,visible);
            Rect left=Eye(-1), right=Eye(1);
            Assert.GreaterOrEqual(left.xMin,107.99f);
            Assert.LessOrEqual(left.xMax,right.xMin+.01f);
            Assert.AreEqual(left.size,right.size);
            Assert.AreEqual(lens*2400/157,right.center.x-left.center.x,.01f);
            Assert.AreEqual(left.center.y,right.center.y,.01f);
            Assert.GreaterOrEqual(left.yMin,-.01f);
            Assert.LessOrEqual(right.yMax,1080.01f);
        }

        [Test]
        public void StallsCancelAndBackOffWithoutPermanentlyDisablingHands()
        {
            var gate=new HandBackoff();
            Assert.IsFalse(gate.Stall(1));
            Assert.IsFalse(gate.Stall(7));
            Assert.IsTrue(gate.Stall(7.2));
            Assert.IsTrue(gate.Waiting(7.5));
            Assert.IsFalse(gate.Stall(7.6));
            Assert.IsFalse(gate.Waiting(8.2));
            Assert.IsTrue(gate.Slow(8.2));
            Assert.IsFalse(gate.Stall(8.3));
            Assert.IsTrue(gate.Stall(8.6));
            Assert.IsTrue(gate.Waiting(10));
            Assert.IsFalse(gate.Waiting(11));
            Assert.IsFalse(gate.Slow(22));
        }

        [Test]
        public void HandLeadIsBoundedAndOnlyChangesDisplay()
        {
            var track=new HandMotion();
            var raw=new Vector2[21];
            var display=new Vector2[21];
            raw[9]=new Vector2(0,.2f);
            track.Observe(raw,1);
            for(int i=0;i<21;i++) raw[i].x=.1f;
            track.Observe(raw,1.04);
            track.Draw(raw,display,1.12);
            Assert.AreEqual(.1f,raw[8].x);
            Assert.Greater(display[8].x,.1f);
            Assert.LessOrEqual(display[8].x,.147f);
            for(int i=0;i<21;i++) raw[i].x=.03f;
            track.Observe(raw,1.08);
            track.Draw(raw,display,1.15);
            Assert.AreEqual(.03f,display[8].x,.001f);
            track.Reset();
            track.Draw(raw,display,1.16);
            CollectionAssert.AreEqual(raw,display);
        }

        [Test]
        public void NoPredictionAfterLossOrJump()
        {
            var track=new HandMotion();
            var raw=new Vector2[21];
            var display=new Vector2[21];
            track.Observe(raw,0);
            for(int i=0;i<21;i++) raw[i].x=.95f;
            track.Observe(raw,.05);
            track.Draw(raw,display,.1);
            CollectionAssert.AreEqual(raw,display);
            track.Draw(raw,display,.3);
            CollectionAssert.AreEqual(raw,display);
        }

        [Test]
        public void CameraCropUsesPaddedRowsAndChromaStride()
        {
            using var y=new NativeArray<byte>(12,Allocator.TempJob);
            using var u=new NativeArray<byte>(4,Allocator.TempJob);
            using var v=new NativeArray<byte>(4,Allocator.TempJob);
            using var dst=new NativeArray<float>(12,Allocator.TempJob);
            var data=new HandPixels {Y=y,U=u,V=v,RGB=dst,Width=4,Height=2,Size=2,
                YRow=6,URow=4,VRow=4,YStep=1,UStep=2,VStep=2,Gain=1,
                First=new Vector2(1,0),Right=Vector2.right,Down=Vector2.up};
            var yy=y; var uu=u; var vv=v;
            yy[1]=16; yy[2]=81; yy[7]=235; yy[8]=81;
            uu[0]=128; vv[0]=128; uu[2]=90; vv[2]=240;
            Assert.IsTrue(data.Valid);
            data.Execute();
            Assert.AreEqual(0,dst[0],.01);
            Assert.Greater(dst[3],.98); Assert.Less(dst[4],.02); Assert.Less(dst[5],.02);
            Assert.AreEqual(1,dst[6],.01);
            data.YRow=16;
            Assert.IsFalse(data.Valid);
        }

        [Test]
        public void HandGraphicDrawsPalmFingersAndJoints()
        {
            var obj=new GameObject("Test",typeof(RectTransform));
            try
            {
                var parent=(RectTransform)obj.transform;
                parent.sizeDelta=new Vector2(800,600);
                var surface=HandSurface.InViewport(parent);
                var points=new Vector2[21];
                points[0]=new Vector2(.5f,.15f);
                for(int i=1;i<21;i++) points[i]=new Vector2(.25f+(i-1)/4*.12f,.35f+(i-1)%4*.13f);
                surface.Show(points,false,Time.realtimeSinceStartupAsDouble+1);
                using var mesh=new UnityEngine.UI.VertexHelper();
                typeof(HandSurface).GetMethod("OnPopulateMesh",BindingFlags.Instance|BindingFlags.NonPublic,null,
                    new[]{typeof(UnityEngine.UI.VertexHelper)},null).Invoke(surface,new object[]{mesh});
                Assert.Greater(mesh.currentVertCount,300);
                Assert.Greater(surface.color.g,surface.color.r);
                surface.Show(points,true,Time.realtimeSinceStartupAsDouble+1);
                Assert.Greater(surface.color.r,surface.color.g);
            }
            finally { UnityEngine.Object.DestroyImmediate(obj); }
        }

        [TestCase(false,false,LabTier.Touch)]
        [TestCase(false,true,LabTier.Rotation)]
        [TestCase(true,false,LabTier.Spatial)]
        [TestCase(true,true,LabTier.Spatial)]
        public void ProviderPriority(bool valid,bool sensor,LabTier result)
            => Assert.AreEqual(result,LabPolicy.Choose(valid,sensor));

        [Test]
        public void RejectStaleAndInvalidAttitudes()
        {
            Assert.False(LabPolicy.Valid(default,0));
            Assert.False(LabPolicy.Valid(Quaternion.identity,.36));
            Assert.False(LabPolicy.Valid(new Quaternion(float.NaN,0,0,1),0));
            Assert.True(LabPolicy.Valid(Quaternion.Euler(10,30,40),.03));
        }
        [Test]
        public void DwellRequiresContinuousAttentionAndExit()
        {
            var d=new Dwell();
            for(int i=0;i<70;i++) Assert.False(d.Step(2,1f/30));
            Assert.False(d.Step(1,1f/30));
            int activations=0;
            for(int i=0;i<200;i++) if(d.Step(1,1f/30)) activations++;
            Assert.AreEqual(1,activations);
            d.Step(0,.01f);
            Assert.Zero(d.Progress);
            d.Step(1,.1f); d.Step(1,.1f); d.Step(1,.3f);
            Assert.Zero(d.Progress);
        }
        [Test]
        public void ReappearingClosedHandCannotGrab()
        {
            var p=new PinchGate();
            Assert.False(p.Observe(true)); Assert.False(p.Observe(true));
            p.Observe(false);
            Assert.False(p.Observe(true)); Assert.True(p.Observe(true));
            Assert.False(p.Observe(true)); Assert.True(p.Held);
            p.Reset();
            Assert.False(p.Held);
            Assert.False(p.Observe(true)); Assert.False(p.Observe(true));
            p.Observe(false); p.Observe(true); p.Observe(false);
            Assert.False(p.Held);
        }
        [TestCase(false,0,false,30)]
        [TestCase(true,0,false,60)]
        [TestCase(true,1,false,30)]
        [TestCase(true,2,false,30)]
        [TestCase(true,0,true,30)]
        public void RateBudget(bool fast,int thermal,bool lagging,int target)
            => Assert.AreEqual(target,LabPolicy.Rate(fast,thermal,lagging));

        [Test]
        public void TranslationPreservesThreeAxes()
            => Assert.AreEqual(new Vector3(.9f,-.46f,.8f),LabPolicy.Limit(new Vector3(.9f,-.46f,.8f)));

        [Test]
        public void SpecimenShaderImports()
        {
            var shader=Resources.Load<Shader>("Lab");
            Assert.NotNull(shader);
            Assert.False(ShaderUtil.ShaderHasError(shader));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator BlackFrameCannotSelect()
        {
            yield return new EnterPlayMode();
            // Initial Android settings synchronization may return Unity to Edit Mode.
            if(!Application.isPlaying) yield return new EnterPlayMode();
            Assert.IsTrue(Application.isPlaying, "Inference must start in Play Mode");
            using(var model=new DualHandInference(Resources.Load<ModelAsset>("NeoHands/hand_detector"),
                Resources.Load<ModelAsset>("NeoHands/hand_landmarks_detector"),true))
            using(var image=new NativeArray<byte>(320*240*4,Allocator.Persistent))
            {
                var task=model.Detect(image,320,240);
                while(!task.IsCompleted) yield return null;
                Assert.Zero(task.GetAwaiter().GetResult().count);
                var landmarks=model.Landmark(image,320,240,new HandRegion {center=new Vector2(160,120), size=180},
                    new Vector2(210,210),new Vector2(160,120));
                while(!landmarks.IsCompleted) yield return null;
                var result=landmarks.GetAwaiter().GetResult();
                Assert.IsFalse(result.Valid && result.Presence>=.65f);
            }
            yield return new ExitPlayMode();
        }

        [Test]
        public void HandheldControlsNeverDriftWithHeadRotation()
        {
            foreach(float angle in new[]{-.9f,-.4f,0f,.3f,.85f,2.9f})
                Assert.AreEqual(Vector2.zero,LabPolicy.DeckShift(false,new Vector2(angle,angle)));
            Assert.AreNotEqual(Vector2.zero,LabPolicy.DeckShift(true,Vector2.right*.2f));
        }

        [Test]
        public void BehindViewerOrOffscreenOffersRecenter()
        {
            Assert.IsTrue(LabPolicy.Outside(new Vector3(.5f,.5f,-1)));
            Assert.IsTrue(LabPolicy.Outside(new Vector3(.98f,.5f,1)));
            Assert.IsTrue(LabPolicy.Outside(new Vector3(.5f,-.2f,1)));
            Assert.IsFalse(LabPolicy.Outside(new Vector3(.5f,.5f,1)));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator OfflineSceneWalkthrough()
        {
            EditorSceneManager.OpenScene("Assets/NeoXR/Scenes/StereoBench.unity");
            yield return new EnterPlayMode();
            yield return null;
            yield return null;
            var lab=UnityEngine.Object.FindAnyObjectByType<LabDirector>();
            Assert.NotNull(lab);
            var activate=typeof(LabDirector).GetMethod("Activate",BindingFlags.NonPublic|BindingFlags.Instance);
            void Tap(string name) => activate.Invoke(lab,new[]{Enum.Parse(activate.GetParameters()[0].ParameterType,name)});
            lab.Tick();
            var screen=InputSystem.AddDevice<Touchscreen>();
            float scale=Mathf.Min(Screen.width/1000f,Screen.height/660f);
            Vector2 pixel=new Vector2(Screen.width,Screen.height)*.5f+(Vector2.left*Mathf.Max(0,Screen.width/scale*.5f-475)*.82f+new Vector2(-153,-107)*.88f)*scale;
            try
            {
                InputSystem.QueueStateEvent(screen,new TouchState {touchId=1,position=pixel,phase=UnityEngine.InputSystem.TouchPhase.Began});
                InputSystem.Update();
                Assert.IsTrue(screen.primaryTouch.press.isPressed);
                Assert.AreEqual(pixel,screen.position.ReadValue());
                lab.Tick();
                InputSystem.QueueStateEvent(screen,new TouchState {touchId=1,position=pixel,phase=UnityEngine.InputSystem.TouchPhase.Ended});
                InputSystem.Update();
                lab.Tick();
            }
            finally { InputSystem.RemoveDevice(screen); }
            Assert.AreEqual("Home",typeof(LabDirector).GetField("page",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(lab).ToString());
            Tap("Calibrate"); lab.Tick(); yield return null;
            Assert.AreEqual(2,Camera.allCamerasCount);
            Tap("Parameter"); Tap("Center"); lab.Tick();
            Tap("Home"); lab.Tick();
            Tap("Split");
            foreach(string mode in new[]{"VR","MR","VRHands","MRHands"})
            {
                lab.UseTestProfile();
                Tap(mode); lab.Tick(); yield return null; yield return null;
                Assert.NotNull(GameObject.Find("Specimen"));
                Assert.AreEqual(2,Camera.allCamerasCount);
                Assert.IsFalse(GameObject.Find("AR Session"));
                // The opening question captures input until the discovery is complete.
                var initial=GameObject.Find("Specimen").transform.position;
                Tap("Right"); lab.Tick();
                Assert.AreEqual(initial,GameObject.Find("Specimen").transform.position);
                lab.TestDiscovery();
                Tap("Proceed"); lab.Tick();
                Tap("Bigger"); Tap("Right"); Tap("Turn"); lab.Tick(); yield return null;
                var specimen=GameObject.Find("Specimen").transform;
                Assert.Greater(specimen.position.x,0);
                Assert.Greater(specimen.localScale.x,1);
                Assert.Greater(Quaternion.Angle(Quaternion.identity,specimen.rotation),20);
                float z=specimen.position.z;
                Tap("Nearer"); lab.Tick();
                Assert.Less(specimen.position.z,z);
                Tap("Farther"); lab.Tick();
                Assert.AreEqual(z,specimen.position.z,.001f);
                Tap("ExitLesson"); lab.Tick();
                Assert.IsTrue(specimen.gameObject.activeSelf);
                var before=specimen.position;
                Tap("ToggleMode"); Tap("Hands"); lab.Tick();
                Assert.AreEqual(before,specimen.position);
                Assert.Greater(specimen.localScale.x,1);
                Tap("ToggleMode"); Tap("Hands"); lab.Tick();
                Tap("Center"); lab.Tick(); yield return null;
                Assert.AreEqual(Vector3.one,specimen.localScale);
                Tap("Pause"); lab.Tick(); yield return null;
                Assert.IsNull(GameObject.Find("Specimen"));
                Tap("Resume"); yield return null;
                Tap("Home"); yield return null;
                Tap("Change");
            }
            yield return new ExitPlayMode();
        }
    }
}
