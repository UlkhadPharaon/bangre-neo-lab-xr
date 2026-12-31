using System;
using System.Collections;
using System.Reflection;
using System.Diagnostics;
using NeoXR.Diagnostics;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace NeoXR.Tracking.Tests
{
    public class SpatialTests
    {
        static FieldCamera View=>new FieldCamera {pose=Pose.identity,focal=new Vector2(.8f,1),center=new Vector2(.5f,.5f)};
        static void Feed(SpatialField field,FieldCamera camera,float time,float z)
        {
            var input=field.Input;
            for(int i=0;i<input.Length;i++) input[i]=new Return{z=z,support=1,weight=.75f};
            field.Submit(camera,time);
            Wait(field);
        }
        static void Wait(SpatialField field)
        {
            var timer=Stopwatch.StartNew();
            while(field.Busy && timer.ElapsedMilliseconds<5000) field.Poll();
            Assert.IsFalse(field.Busy,"Depth worker stalled");
        }
        [Test]
        public void DepthFieldRejectsGhostsAndExpires()
        {
            using var field=new SpatialField();
            var k=View;
            Feed(field,k,1,1);
            Assert.IsTrue(field.Present(k,1.04f));
            Assert.IsTrue(field.Point(k.center,out var p,out _));
            Assert.AreEqual(1,p.z,.001f);
            Assert.Zero(field.Stable);
            field.Submit(k,1.06f);
            Assert.True(field.Present(k,1.07f));
            field.Reset(); Wait(field);
            Feed(field,k,1.08f,1);
            Feed(field,k,1.1f,1.01f);
            Assert.AreEqual(SpatialField.N,field.Stable);
            Assert.IsTrue(field.Patch(SpatialField.Index(k.center),out _,out var n));
            Assert.Greater(Vector3.Dot(n,Vector3.back),.99f);
            Feed(field,k,1.2f,2);
            Assert.Zero(field.Stable);
            Assert.AreEqual(SpatialField.N,field.Changed);
            field.Present(k,1.21f);
            Assert.True(field.Point(k.center,out var far,out _));
            Assert.AreEqual(2,far.z,.001);
            Assert.False(field.Present(k,1.5f));
            field.Submit(k,1.55f); field.Reset(); Wait(field);
            Assert.False(field.Present(k,1.56f));
        }
        [Test]
        public void TranslationMovesForegroundAndJumpInvalidatesView()
        {
            using var field=new SpatialField();
            var k=View;
            var raw=field.Input;
            int i=SpatialField.Index(k.center);
            raw[i]=new Return{z=1,support=1,weight=1};
            field.Submit(k,2); Wait(field);
            k.pose.position=Vector3.right*.125f;
            Assert.True(field.Present(k,2.05f));
            Assert.False(field.Point(k.center,out _,out _));
            Assert.True(field.Point(SpatialField.Uv(i)-new Vector2(.1f,0),out var p,out _));
            Assert.AreEqual(0,p.x,.015);
            k.pose.position=Vector3.right*.5f;
            Assert.False(field.Present(k,2.07f));
        }
        [Test]
        public void StablePatchCatchesDropOnlyWithinItsExtent()
        {
            using var field=new SpatialField();
            var k=View;
            k.pose.rotation=Quaternion.Euler(90,0,0);
            Feed(field,k,1,1);
            Assert.False(field.Floor(Vector3.zero,2,1.01f,out _));
            Feed(field,k,1.1f,1);
            Assert.True(field.Floor(Vector3.zero,2,1.2f,out var hit));
            Assert.AreEqual(-1,hit.y,.01);
            Assert.False(field.Floor(Vector3.right*3,2,1.2f,out _));
            Assert.False(field.Floor(Vector3.zero,2,2,out _));
        }
        [Test]
        public void ForecastReducesDepthBeforeSuspendingIt()
        {
            Assert.True(LabTorch.Blocked(0,.8f));
            Assert.False(LiveOcclusion.Suspend(0,.8f));
            Assert.True(LiveOcclusion.Suspend(0,.96f));
            Assert.True(LiveOcclusion.Suspend(1,float.NaN));
        }
        [Test]
        public void StaleDenseDeliveryCannotReviveOldGeometry()
        {
            Assert.True(LabSpace.Timely(1000000000,0,.01f,.02f));
            Assert.False(LabSpace.Timely(1000000000,0,.15f,.01f));
            Assert.False(LabSpace.Timely(1000000000,800000000,.01f,.01f));
            Assert.False(LabSpace.Timely(1000000000,1100000000,.01f,.01f));
            Assert.True(LabSpace.Timely(1000000000,980000000,.01f,.01f));
        }
        [Test]
        public void DropCannotTunnelOrSink()
        {
            var fall=new Fall{gap=.6f};
            for(int i=0;i<10;i++) fall.Step(.02f);
            Assert.AreEqual(.6f-.1962f,fall.gap,.001);
            for(int i=0;i<6;i++) fall.Step(.5f);
            Assert.Zero(fall.gap); Assert.Zero(fall.speed);
        }
        [Test]
        public void ConvexTableBoundaryRejectsBoundingBoxCorners()
        {
            using var polygon=new NativeArray<Vector2>(new[]{Vector2.left,Vector2.up,Vector2.right,Vector2.down},Allocator.Temp);
            Assert.True(LabSpace.Inside(polygon,Vector2.zero));
            Assert.True(LabSpace.Inside(polygon,Vector2.right));
            Assert.False(LabSpace.Inside(polygon,Vector2.one*.7f));
        }
        [Test]
        public void EyeCropRespectsPrincipalPoint()
        {
            var p=Matrix4x4.Perspective(55,2,.1f,10);
            p.m02=.08f;
            var crop=SpatialBuffer.Crop(p,Matrix4x4.Perspective(55,1,.1f,10));
            Assert.AreEqual(.5f,crop.x,.001);
            Assert.AreEqual(.46f,crop.z,.001);
            Assert.False(ShaderUtil.ShaderHasError(Resources.Load<Shader>("SpatialBuffer")));
        }
        [Test]
        public void HostDepthBenchmark()
        {
            using var field=new SpatialField();
            using var depth=new NativeArray<byte>(192*144*2,Allocator.Persistent);
            using var conf=new NativeArray<byte>(192*144,Allocator.Persistent);
            var z=depth; var c=conf;
            for(int i=0;i<c.Length;i++) { z[2*i]=232; z[2*i+1]=3; c[i]=230; }
            var times=new double[120];
            var k=View;
            var watch=new Stopwatch();
            for(int it=-10;it<times.Length;it++)
            {
                float t=2+it*.1f;
                k.pose.position=Vector3.right*Mathf.Sin(t)*.08f;
                var job=new SampleDepth{depth=z,confidence=c,output=field.Input,zRow=384,zStep=2,cRow=192,cStep=1,width=192,height=144};
                watch.Restart();
                Unity.Jobs.IJobExtensions.Run(job);
                field.Submit(k,t); Wait(field);
                bool valid=field.Present(k,t+.03f);
                watch.Stop();
                if(it>=0) times[it]=watch.Elapsed.TotalMilliseconds;
                Assert.True(valid);
                Assert.AreEqual(SpatialField.N,field.Good);
            }
            Array.Sort(times);
            UnityEngine.Debug.Log(FormattableString.Invariant($"[FieldBench] n=120 median_ms={times[59]:F4} p95_ms={times[113]:F4} max_ms={times[119]:F4}"));
        }
        [UnityTest, Timeout(600000)]
        public IEnumerator PresentationAndModalLayout()
        {
            EditorSceneManager.OpenScene("Assets/NeoXR/Scenes/StereoBench.unity");
            yield return new EnterPlayMode();
            if(!Application.isPlaying) yield return new EnterPlayMode();
            yield return null;
            var lab=Object.FindAnyObjectByType<LabDirector>();
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var activate=typeof(LabDirector).GetMethod("Activate",flags);
            var hud=(LabHud)typeof(LabDirector).GetField("a",flags).GetValue(lab);
            void Tap(Command cmd)
            {
                activate.Invoke(lab,new object[]{cmd}); lab.Tick(); hud.ValidateLayout();
            }
            lab.Tick(); hud.ValidateLayout();
            foreach(var mode in new[]{Command.Phone,Command.Headset})
            {
                Tap(mode);
                int eyes=mode==Command.Phone?1:2;
                Assert.AreEqual(eyes,Camera.allCamerasCount);
                Tap(Command.Settings); Tap(Command.Stats); Tap(Command.Close);
                Tap(Command.VR); Tap(Command.Proceed); Tap(Command.Tools); Tap(Command.Move);
                Tap(Command.ToggleMode); Tap(Command.Options); Tap(Command.Stats); Tap(Command.Close);
                Assert.AreEqual(eyes,Camera.allCamerasCount);
                Tap(Command.Pause);
                Assert.AreEqual(eyes,Camera.allCamerasCount);
                Tap(Command.Home); Tap(Command.Guide);
            }
            yield return new ExitPlayMode();
        }
    }
}
