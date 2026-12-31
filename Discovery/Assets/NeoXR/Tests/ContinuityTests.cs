using BangreNeoLab.Hands;
using NeoXR.Diagnostics;
using NUnit.Framework;
using UnityEngine;

public class ContinuityTests
{
    [Test] public void RenderStepConvergesWithoutOvershooting()
    {
        var p=Pose.identity;var target=new Pose(Vector3.forward*.15f,Quaternion.Euler(0,75,0));
        for(int i=0;i<30;i++)
        {
            var next=LabDirector.RenderGrip(p,target,1f/30);
            Assert.LessOrEqual(Vector3.Distance(next.position,p.position),.071f);
            Assert.LessOrEqual(Quaternion.Angle(next.rotation,p.rotation),14.1f);
            Assert.That(next.position.z,Is.InRange(p.position.z,.15f));
            p=next;
        }
        Assert.Less(Vector3.Distance(p.position,target.position),.001f);
        Assert.Less(Quaternion.Angle(p.rotation,target.rotation),.2f);
    }
    [Test] public void ForeshortenedClosedHandDoesNotVoteOpen()
    {
        var gate=new OwnerContact();gate.Begin();
        Assert.AreEqual(ContactState.Held,gate.Sample(new FingerEvidence(.787f,.75f,.177f),.85f,true,1));
        Assert.AreEqual(ContactState.Uncertain,gate.Sample(new FingerEvidence(.99f,1.14f,.30f),.95f,true,1.1));
        Assert.False(HandStream.StableRotation(Quaternion.identity,Quaternion.Euler(0,170,0),.13f));
        Assert.True(HandStream.StableRotation(Quaternion.identity,Quaternion.Euler(0,27,0),.1f));
    }
    [Test] public void BusyOwnerGetsPriorityWithoutStarvingASecondHand()
    {
        Assert.True(CapturePriority.DeferSearch(.36,false,false,true));
        Assert.False(CapturePriority.DeferSearch(.36,true,false,true));
        Assert.True(CapturePriority.DeferSearch(.56,false,true,true));
        Assert.False(CapturePriority.DeferSearch(.72,false,true,false));
        Assert.False(CapturePriority.DeferSearch(.43,true,true,false));
        Assert.AreEqual(.078,CapturePriority.CropInterval(true,true,true,true,true));
        Assert.AreEqual(.10,CapturePriority.CropInterval(true,true,true,false,true));
        Assert.AreEqual(.10,CapturePriority.CropInterval(true,true,false,true,true));
        Assert.AreEqual(.052,CapturePriority.CropInterval(false,true,true,true,true));
    }
    [Test] public void LargeHandNeedsStrongPresenceAndSmallRelativeResidual()
    {
        Assert.True(HandBench.FitAccepted(37,.13f,.98f));
        Assert.False(HandBench.FitAccepted(37,.16f,.98f));
        Assert.False(HandBench.FitAccepted(37,.13f,.78f));
        Assert.True(HandBench.FitAccepted(12,.11f,.94f));
    }
    [Test] public void MeasuredPalmKeepsItsAnchorThroughTipNoiseAndARealGap()
    {
        var root=new GameObject("Recorded input");
        root.SetActive(false);
        try
        {
            const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var provider=root.AddComponent<ProviderBench>();
            provider.enabled=false;
            typeof(ProviderBench).GetProperty("StablePose").SetValue(provider,Pose.identity);
            var h=root.AddComponent<HandBench>();h.Lab=true;h.Left=true;
            void Set(string field,object value)=>typeof(HandBench).GetField(field,flags).SetValue(h,value);
            Set("visible",true);Set("expires",double.MaxValue);Set("provider",provider);
            typeof(HandBench).GetProperty("CapturePose",flags).SetValue(h,Pose.identity);
            h.SampleProjection=Matrix4x4.identity;
            h.EstimatedZ=.4f;h.Confidence=.96f;h.Reliable=true;
            root.SetActive(true);
            var a=new HandStream();var b=new HandStream();var grip=new SpatialGrip();
            var wrist=new Vector3(0,0,.4f);
            void Sample(double t,float angle,FingerEvidence fingers)
            {
                var q=Quaternion.AngleAxis(angle,Vector3.up);
                Vector3 Joint(int id,float x,float y)
                {
                    var p=wrist+q*new Vector3(x,y,0);
                    h.Landmarks[id]=Vector2.one*.5f+(Vector2)p/(2*p.z);
                    h.JointZ[id]=p.z;
                    return p;
                }
                Joint(0,0,0);Joint(5,.035f,.08f);Joint(9,.01f,.08f);
                Joint(13,-.01f,.08f);Joint(17,-.035f,.08f);
                var tip=Joint(8,.024f,.12f);Joint(4,.024f-.055f*fingers.Gap,.12f);
                h.Fingers=fingers;h.CapturedAt=t;
                h.Contact.Sample(.055f*fingers.Gap,.055f,.4f,.96f,t,grip.Owner!=0);
                a.Read(h,1,t+.04,grip.Owner!=0);
                grip.Step(a,b,false,t+.04);
                if(a.ShowTip)Assert.Less(Vector3.Distance(tip,a.Tip),.00001f);
            }
            var pinch=new FingerEvidence(.24f,.23f,.2f);
            Sample(.8,0,Open);Sample(.86,0,Open);Sample(.92,0,pinch);Sample(1,0,pinch);
            Assert.True(a.ShowTip && a.Closed);Assert.False(a.Left);
            CheckStereoMarkers(h,root.transform);
            grip.Begin(1,Pose.identity,1,new GripLimits(.05f),a,b);
            Sample(1.03,175,pinch);
            Assert.True(a.RotationHeld && a.Estimated && a.Ready);
            Assert.Less(Quaternion.Angle(Quaternion.identity,grip.Result.rotation),.1f);
            h.Landmarks[0]=Vector2.zero;
            a.Read(h,1,1.10,true);
            Assert.True(a.RotationHeld && a.Estimated);
            for(int k=1;k<=12;k++)Sample(1+k*.06,k*15,pinch);
            Assert.Greater(Quaternion.Angle(Quaternion.identity,grip.Result.rotation),165);
            Sample(1.78f,180,new FingerEvidence(1,.95f,.1f));
            Assert.True(a.Estimated);Assert.False(a.ShowTip);Assert.AreEqual(1,grip.Owner);
            Sample(1.84,180,pinch);
            var pose=grip.Result;
            Sample(1.9,180,Open);Sample(1.96,180,Open);
            Assert.AreEqual(pose,grip.Result);
            a.Read(null,1,2.03,true);grip.Step(a,b,false,2.03);
            Assert.AreEqual(GripPhase.Interrupted,grip.Phase);
            wrist.x+=.18f;
            Sample(2.47,145,pinch);Sample(2.54,145,pinch);
            Assert.AreEqual(GripPhase.Recovery,grip.Phase);Assert.AreEqual(pose,grip.Result);
            for(int i=1;i<=5;i++)Sample(2.54+i*.075,145,Open);
            Assert.AreEqual(GripPhase.Release,grip.Phase);Assert.Zero(grip.Owner);
            Sample(3,145,Open);Sample(3.1,145,Open);
            wrist.x+=.7f;
            Sample(3.2,145,Open);
            Assert.False(a.Ready);Assert.AreEqual("jump",a.Status);
            a.Read(h,1,3.26,false);
            Assert.AreEqual("jump",a.Status);Assert.False(a.Ready);
        }
        finally{Object.DestroyImmediate(root);}
    }
    static void CheckStereoMarkers(HandBench h,Transform parent)
    {
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var hud=new LabHud(parent){Size=new Vector2(1000,660)};
        T Field<T>(string name)=>(T)typeof(LabHud).GetField(name,flags).GetValue(hud);
        try
        {
            var points=new Vector2[21];
            for(int slot=0;slot<2;slot++)
            for(int eye=0;eye<2;eye++)
            foreach(float z in new[]{.25f,.40f,.60f,.80f})
            {
                hud.Begin(true,eye,1);
                points[8]=new Vector2(.5f+((slot==0?.045f:-.045f)+(eye==0?.032f:-.032f))*.54f/z,.61f);
                hud.DrawHand(slot,h,points,false,false,false,true,slot==1);
                var dot=(RectTransform)Field<UnityEngine.UI.Text[]>("pointers")[slot].transform.parent;
                Assert.True(dot.gameObject.activeSelf);
                var expected=Vector2.Scale(points[8]-Vector2.one*.5f,hud.Size);
                Assert.Less(Vector2.Distance(dot.anchoredPosition,expected),.001f);
                hud.DrawHand(slot,h,points,false,false,false,false,slot==1);
                Assert.False(dot.gameObject.activeSelf);
            }
        }
        finally
        {
            Object.DestroyImmediate(Field<RectTransform>("world").gameObject);
            Object.DestroyImmediate(Field<Sprite>("shape"));
            Object.DestroyImmediate(Field<Texture2D>("corners"));
        }
    }
    static readonly FingerEvidence Open=new(1.15f,1,.9f);
    [Test] public void OpeningNeedsAgreementDistinctCapturesAndReliableAnatomy()
    {
        foreach(var fault in new[]{new FingerEvidence(1,1,.2f),new FingerEvidence(1,.4f,.9f),
            new FingerEvidence(1,1,.9f,false),Open})
        {
            var e=new OwnerContact();e.Begin();
            for(int i=0;i<8;i++)Assert.AreEqual(ContactState.Uncertain,
                e.Sample(fault,fault.Equals(Open)?.70f:.93f,false,.06*i));
            e.Sample(Open,.95f,false,.5);
            for(int i=0;i<20;i++)Assert.AreEqual(ContactState.Opening,e.Sample(Open,.95f,false,.59));
            Assert.AreEqual(ContactState.Held,e.Sample(new FingerEvidence(.3f,.4f,.3f),.98f,false,.65));
            Assert.AreEqual(ContactState.Opening,e.Sample(Open,1,false,.71));
            Assert.AreEqual(ContactState.Opening,e.Sample(Open,1,false,.81));
            Assert.AreEqual(ContactState.Released,e.Sample(Open,1,false,.87));
            Assert.False(e.Park);
        }
    }
    [Test] public void InterruptedOpeningNeverBecomesDrop()
    {
        var e=new OwnerContact();e.Begin();
        e.Sample(Open,1,false,1);e.Sample(Open,1,false,1.09);
        e.Break();
        foreach(double t in new[]{1.15,1.22,1.31})Assert.AreEqual(ContactState.Opening,e.Sample(Open,1,true,t));
        Assert.AreEqual(ContactState.Released,e.Sample(Open,1,true,1.39));
        Assert.True(e.Park);
    }
    [Test] public void SimulatedWristSweep()
    {
        int oldDrops=0,newDrops=0,intended=0;
        for(int angle=0;angle<=180;angle+=15)
        foreach(double dt in new[]{.052,.067,.08,.10})
        {
            bool edge=Mathf.Abs(Mathf.Cos(angle*Mathf.Deg2Rad))<.42f;
            var gate=new OwnerContact();gate.Begin();
            var old=new ContactSignal();
            old.Sample(.012f,.055f,.4f,1,0,true);
            for(int i=1;i<=2;i++)
            {
                old.Sample(.061f,.055f,.4f,.95f,i*dt,true);
                gate.Sample(Open,.95f,edge,i*dt);
            }
            if(!old.Closed)oldDrops++;
            if(gate.State==ContactState.Released)newDrops++;
            gate.Sample(new FingerEvidence(.3f,.32f,.25f),1,edge,3*dt);
            for(int i=4;i<=10;i++)gate.Sample(Open,.95f,edge,i*dt);
            if(gate.State==ContactState.Released && !gate.Park)intended++;
        }
        Assert.AreEqual(52,oldDrops);Assert.Zero(newDrops);Assert.AreEqual(52,intended);
    }
    [Test] public void RollWrapBoundAndRetry()
    {
        var tracker=new CropMotion();
        var r=new HandRegion{size=320,rotation=3};
        tracker.Observe(r,1);r.rotation=-2.67f;tracker.Observe(r,1.08);
        Assert.That(tracker.Next(r,1.16,false).rotation-r.rotation,Is.InRange(.30f,.421f));
        Assert.AreEqual(r.rotation,tracker.Next(r,1.16,true).rotation);
        Assert.AreEqual(r.rotation,tracker.Next(r,1.36,false).rotation);
    }
    [Test] public void GravityLipAndAssistedTransfer()
    {
        var v=VesselProfile.Tube;
        Assert.That(v.Start(0),Is.InRange(37,39));
        Assert.Greater(v.Start(.7f),v.Start(0));
        Assert.Greater(v.Rate(70,45),v.Rate(48,45));
        var narrow=new VesselProfile(.03f,.334f,.257f,1,90,0,1);
        Assert.Greater(narrow.Start(0),v.Start(0));
        bool Test(float angle,bool running,float x=0)=>v.CanPour(new Vector3(x,.34f,0),
            Quaternion.AngleAxis(angle,Vector3.forward)*Vector3.up,Vector3.zero,Vector3.up,.139f,
            0,running,out _,out _,out _);
        Assert.False(Test(35,false));Assert.True(Test(36,true));Assert.False(Test(25,true));
        Assert.False(Test(50,true,.8f));Assert.True(Test(45,false));
        Assert.AreEqual(.4f,VesselProfile.Transfer(.4f,2,.3f));
        Assert.AreEqual(.4f,VesselProfile.Transfer(.4f,2,0));
        Assert.AreEqual(1,VesselProfile.Transfer(.95f,2,.1f));
    }
    [Test] public void TenModeratePoursWithInterruptedCaptures()
    {
        var v=VesselProfile.Tube;
        for(int i=0;i<10;i++)
        {
            var axis=Quaternion.AngleAxis(46+i%5,Vector3.forward)*Vector3.up;
            float sent=0;
            for(int k=0;k<48;k++)
            {
                bool ok=v.CanPour(new Vector3((i-5)*.015f,.38f,0),axis,Vector3.zero,Vector3.up,.139f,sent,
                    k>0,out _,out var tilt,out var threshold);
                float next=VesselProfile.Transfer(sent,ok?v.Rate(tilt,threshold):0,k==9?.42f:.06f);
                if(k==9)Assert.AreEqual(sent,next);
                Assert.That(next,Is.InRange(sent,1f));sent=next;
            }
            Assert.AreEqual(1,sent);
        }
    }
}
