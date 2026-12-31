using UnityEngine;
using Unity.Collections;
using Unity.Jobs;
using NUnit.Framework;
using NeoXR.Diagnostics;

namespace NeoXR.Tracking.Tests
{
    public class HybridTests
    {
        [Test]
        public void ZipAssetAndScaleFit()
        {
            Assert.AreEqual(6376183,Resources.Load<TextAsset>("ZipDepth").bytes.Length);
            float[] z=new float[3072],d=new float[3072];
            Assert.False(HybridDepth.Fit(d,z,out _,out _));
            for(int i=0;i<3072;i++){d[i]=.1f+(i%64)*.01f;z[i]=1/(2*d[i]+.1f);}
            Assert.True(HybridDepth.Fit(d,z,out float a,out float b));
            Assert.AreEqual(2,a,.001);Assert.AreEqual(.1,b,.001);
            for(int i=0;i<3072;i+=5)z[i]=5;
            Assert.False(HybridDepth.Fit(d,z,out _,out _));
        }
        [TestCase(0,false)]
        [TestCase(2,true)]
        public void FlowSeparatesCameraFromObject(int residual,bool dynamic)
        {
            using var a=new NativeArray<byte>(3072,Allocator.TempJob);
            using var b=new NativeArray<byte>(3072,Allocator.TempJob);
            using var m=new NativeArray<float>(3072,Allocator.TempJob);
            using var p=new NativeArray<Color32>(3072,Allocator.TempJob);
            using var hold=new NativeArray<byte>(3072,Allocator.TempJob);
            using var counts=new NativeArray<int>(2,Allocator.TempJob);
            var x=a;var y=b;var z=m;
            var rng=new System.Random(81);
            for(int i=0;i<3072;i++){x[i]=(byte)rng.Next(256);z[i]=1;}
            for(int i=0;i<3065;i++)y[i]=x[i+2+residual];
            var view=new FieldCamera{pose=Pose.identity,center=Vector2.one*.5f,focal=Vector2.one};
            var now=view;now.pose.position=Vector3.right*2/64;
            new ResidualFlow{hold=hold,oldGray=a,gray=b,metres=m,result=p,counts=counts,before=view,now=now}.Run();
            Assert.Greater(counts[0],2000);
            Assert.AreEqual(dynamic,p[1500].b>0);
            Assert.AreEqual(255,p[1500].a);
        }
        [Test]
        public void RolesAndScaleRebase()
        {
            var a=new HandStream();var b=new HandStream();
            void Sample(double time,float x)
            {
                a.Observe(Pose.identity,time,1,true,false,false);
                b.Observe(new Pose(Vector3.right*x,Quaternion.identity),time,1,true,true,false);
            }
            Sample(.9,.15f);Sample(1,.15f);
            var g=new SpatialGrip();
            g.Begin(3,Pose.identity,.6f,new GripLimits(.3f,.48f,1.4f),a,b);
            for(int i=1;i<=8;i++){Sample(1+.08*i,.3f);g.Step(a,b,false,1+.08*i);}
            Assert.AreEqual(1.2f,g.Scale,.02f);
            g.Begin(3,Pose.identity,1.2f,new GripLimits(.3f,.48f,1.4f),a,b);
            Assert.AreEqual(1.2f,g.Scale,.001f);
        }
    }
}
