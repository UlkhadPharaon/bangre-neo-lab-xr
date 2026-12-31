using System.Collections;
using System.Reflection;
using NeoXR.Diagnostics;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

public class InteractionTests
{
    HandStream a,b;
    SpatialGrip grip;
    [SetUp] public void Setup()
    {
        a=new HandStream();b=new HandStream();grip=new SpatialGrip();
    }
    [Test] public void PriorityRequiresConfidenceOpenHandAndFreshSamples()
    {
        var mode=new Modality();
        Assert.False(mode.Hands);
        a.Observe(Pose.identity,1,.63f,false,false,false);
        Assert.False(a.Ready);
        a.Observe(Pose.identity,1.1,1,true,false,false);
        a.Observe(Pose.identity,1.2,1,true,false,false);
        Assert.False(a.CanPoint);
        a.Observe(Pose.identity,1.3,.68f,false,false,false);
        Assert.True(a.CanPoint);
        Assert.True(mode.Step(a.CanPoint,1.3));
        a.Observe(Pose.identity,1.4,.54f,false,false,false);
        Assert.False(a.Ready);
        Assert.False(mode.Step(a.CanPoint,1.4));
        Assert.True(mode.Step(false,1.5));
        Assert.False(mode.Hands);
        a.Observe(Pose.identity,1.6,1,false,false,false);
        a.Observe(Pose.identity,1.7,1,false,false,false);
        Assert.True(mode.Step(a.CanPoint,1.7));
        Assert.True(mode.Hands);
    }
    static void Prime(HandStream stream,bool left,float x=0)
    {
        var pose=new Pose(Vector3.right*x,Quaternion.identity);
        for(int i=0;i<4;i++)stream.Observe(pose,.7+.1*i,1,i>1,left,false);
        Assert.True(stream.Started);
    }
    [TestCase(false)][TestCase(true)]
    public void RoleFollowsAnatomyAcrossThreeAxes(bool left)
    {
        Prime(a,left);
        var start=new Pose(Vector3.forward,Quaternion.Euler(12,23,4));
        grip.Begin(1,start,1,new GripLimits(.3f,.48f,1.4f),a,b);
        var rotation=Quaternion.Euler(23,-35,44);
        var delta=new Vector3(.11f,.07f,-.18f);
        for(int i=1;i<=8;i++)
        {
            a.Observe(new Pose(delta,rotation),1+i*.1,1,true,!left,true);
            grip.Step(a,b,false,1+i*.1);
        }
        Assert.AreEqual(left?GripPhase.Precision:GripPhase.Single,grip.Phase);
        Assert.Less(Vector3.Distance(start.position+(left?Vector3.zero:delta),grip.Result.position),.002f);
        Assert.Less(Quaternion.Angle(rotation*start.rotation,grip.Result.rotation),.2f);
        Assert.AreEqual(1,grip.Scale);
        a.Observe(new Pose(delta,rotation),1.9,1,false,left,true);grip.Step(a,b,false,1.9);
        Assert.AreEqual(GripPhase.Release,grip.Phase);
    }
    [Test] public void PalmTracksRollAndFlip()
    {
        Quaternion Frame(Quaternion q)
        {
            var p=q*Vector3.up*.08f;
            var x=q*Vector3.right*.035f;
            Assert.True(HandStream.Palm(Vector3.zero,p+x,p+x/3,p-x/3,p-x,out var result));
            return result;
        }
        var turn=Quaternion.Euler(15,175,38);
        Assert.Less(Quaternion.Angle(turn*Frame(Quaternion.identity),Frame(turn)),.1f);
        Assert.False(HandStream.Palm(default,default,default,default,default,out _));
    }
    [Test] public void InterruptedPoseRebasesAndTimesOut()
    {
        Prime(a,false);
        grip.Begin(1,Pose.identity,1,new GripLimits(.1f),a,b);
        a.Reset();grip.Step(a,b,false,1.1);
        Assert.AreEqual(GripPhase.Interrupted,grip.Phase);
        for(int i=2;i<=3;i++)a.Observe(new Pose(Vector3.right*.23f,Quaternion.identity),1+i*.1,1,true,false,true);
        grip.Step(a,b,false,1.3);
        Assert.AreEqual(GripPhase.Recovery,grip.Phase);
        Assert.AreEqual(Vector3.zero,grip.Result.position);
        a.Reset();grip.Step(a,b,false,1.4);grip.Step(a,b,false,1.75);
        Assert.AreEqual(GripPhase.Interrupted,grip.Phase);
        grip.Step(a,b,false,1.4+grip.GraceSeconds+.01);
        Assert.AreEqual(GripPhase.Cancelled,grip.Phase);Assert.Zero(grip.Owner);
    }
    [Test] public void SecondPinchNeedsSameTargetAndRebasesAtBothEdges()
    {
        Prime(a,false);Prime(b,true,.2f);
        grip.Begin(1,Pose.identity,1,new GripLimits(.1f,.75f,1.16f),a,b);
        grip.Step(a,b,false,1);Assert.AreEqual(1,grip.Owner);
        grip.Step(a,b,true,1);Assert.AreEqual(3,grip.Owner);
        Assert.AreEqual(1,grip.Scale);
        for(int i=1;i<=6;i++)
        {
            double t=1+.08*i;
            a.Observe(Pose.identity,t,1,true,false,true);
            b.Observe(new Pose(.42f*Vector3.right,Quaternion.identity),t,1,true,true,true);
            grip.Step(a,b,false,t);
        }
        Assert.That(grip.Scale,Is.InRange(1.14f,1.16f));
        var before=grip.Result;var scale=grip.Scale;
        a.Reset();grip.Step(a,b,false,1.5);
        Assert.AreEqual(3,grip.Owner);Assert.AreEqual(GripPhase.Interrupted,grip.Phase);
        Assert.AreEqual(before,grip.Result);Assert.AreEqual(scale,grip.Scale);
        for(int k=1;k<=10;k++)
        {
            b.Observe(new Pose(Vector3.right*.42f,Quaternion.identity),1.5+k*.1,1,true,true,true);
            grip.Step(a,b,false,1.5+k*.1);
        }
        Assert.AreEqual(2,grip.Owner);Assert.AreEqual(before,grip.Result);Assert.AreEqual(scale,grip.Scale);
        b.Reset();grip.Step(a,b,false,2.6);grip.Step(a,b,false,2.6+grip.GraceSeconds+.01);
        Assert.Zero(grip.Owner);
    }
    [Test] public void MembraneChecksSweptLocalCrossing()
    {
        for(int kind=0;kind<3;kind++)
        foreach(float y in new[]{0,.18f})
        {
            var p=BenchRules.Transport(kind,new Vector3(.25f,y,0),new Vector3(-.32f,y,1),out var result);
            bool passes=kind==0 || kind==1 && y==0;
            Assert.AreEqual(passes,p.x<0);Assert.AreEqual(passes?1:-1,result);
        }
    }
    [Test] public void OsmosisRequiresEffectiveGradientAndWaterPermeability()
    {
        Assert.Zero(Biology.WaterFlux(8,3,0));Assert.Zero(Biology.WaterFlux(8,12,1,0));
        foreach(bool plant in new[]{false,true})
        {
            Assert.Greater(Biology.Volume(0,1,plant),1);
            Assert.AreEqual(1,Biology.Volume(1,1,plant));
            Assert.Less(Biology.Volume(2,1,plant),1);
        }
        Assert.False(BenchRules.Pour(BenchRules.Rim+Vector3.up*.1f,Vector3.up));
        Assert.False(BenchRules.Pour(BenchRules.Rim+Vector3.right,Vector3.down));
    }
    [TestCase((int)Command.TestClick)]
    [TestCase((int)Command.TubeB)]
    [TestCase((int)Command.Specimen)]
    [TestCase((int)Command.Oxygen)]
    public void ReleaseProducesOnlyOneClick(int value)
    {
        var id=(Command)value;
        var intent=new PinchIntent();
        PinchEvent Sample(double t,bool closed,Command target)
        {
            a.Observe(Pose.identity,t,1,closed,false,false);
            return intent.Step(a,target,closed?new Vector2(18,0):Vector2.zero,true);
        }
        Sample(1,false,id); Sample(1.06,false,id);
        Assert.AreEqual(PinchEvent.Press,Sample(1.12,true,Command.None));
        Assert.AreEqual(id,intent.Target);
        Assert.AreEqual(PinchEvent.None,Sample(1.19,true,Command.None));
        Assert.AreEqual(PinchEvent.Click,Sample(1.25,false,Command.ResetTrial));
        Assert.AreEqual(PinchEvent.None,Sample(1.25,false,Command.ResetTrial));
        Assert.AreEqual(PinchEvent.None,Sample(1.31,false,id));
    }

    [Test] public void HoldAndLossNeverClickOrRetarget()
    {
        var intent=new PinchIntent();
        PinchEvent Sample(double t,bool closed)
        {
            a.Observe(Pose.identity,t,1,closed,false,false);
            return intent.Step(a,closed?Command.Home:Command.TubeA,Vector2.zero,true);
        }
        Sample(1,false);Sample(1.08,false);Sample(1.16,true);
        Assert.AreEqual(Command.TubeA,intent.Target);
        for(int i=0;i<100;i++) Assert.AreEqual(PinchEvent.None,Sample(1.16,true));
        Sample(1.24,true);
        Assert.AreEqual(PinchEvent.Grab,Sample(1.32,true));
        Assert.AreEqual(PinchEvent.None,Sample(1.39,false));
        Sample(1.45,true);a.Reset();
        Assert.AreEqual(PinchEvent.Cancel,intent.Step(a,Command.None,Vector2.zero,false));
        Assert.AreEqual(PinchEvent.None,Sample(1.55,true));
        Assert.AreEqual(PinchEvent.None,Sample(1.63,true));
        Assert.AreEqual(PinchEvent.None,Sample(1.7,false));
    }

    [TestCase(.042f,.18f)][TestCase(.055f,.40f)][TestCase(.072f,.78f)]
    public void ContactUsesHandScaleAndConfirmsOpening(float palm,float depth)
    {
        var c=new ContactSignal();
        void Gap(float ratio,double t)=>c.Sample(ratio*palm,palm,depth,.91f,t,true);
        Gap(1.21f,1);Assert.False(c.Closed);
        Gap(.30f,1.08);Assert.True(c.Closed && c.Firm);
        Gap(.64f,1.15);Assert.True(c.Closed);
        Gap(1.2f,1.22);Assert.True(c.Releasing && c.Closed);
        Gap(1.2f,1.22);Assert.True(c.Closed);
        Gap(.50f,1.30);Assert.True(c.Closed && !c.Releasing);
        Gap(1.2f,1.36);Gap(1.2f,1.44);Assert.False(c.Closed);
    }
    [Test] public void ConstantAngleCropKeepsOrientationAndExpires()
    {
        var velocity=new CropMotion();
        var r=new BangreNeoLab.Hands.HandRegion{center=Vector2.one*50,size=100,rotation=1};
        velocity.Observe(r,1);
        r.center.x+=45;velocity.Observe(r,1.05);
        var next=velocity.Next(r,1.2,false);
        Assert.That(next.center.x-r.center.x,Is.InRange(1f,19.01f));
        Assert.AreEqual(r.rotation,next.rotation);
        Assert.AreEqual(r.center,velocity.Next(r,1.5,true).center);
        Assert.AreEqual(1,BangreNeoLab.Hands.HandPixels.ExposureGain(110));
        Assert.AreEqual(1,BangreNeoLab.Hands.HandPixels.ExposureGain(14));
        Assert.Greater(BangreNeoLab.Hands.HandPixels.ExposureGain(48),1);
    }
    [Test] public void ReappearingOpenObservationParksInsteadOfDropping()
    {
        Prime(a,false);
        grip.Begin(1,Pose.identity,1,new GripLimits(.1f),a,b);
        a.Reset();grip.Step(a,b,false,1.1);
        a.Observe(Pose.identity,1.21,1,false,false,true);
        a.Observe(Pose.identity,1.27,1,false,false,true);
        grip.Step(a,b,false,1.27);
        Assert.AreEqual(GripPhase.Cancelled,grip.Phase);
    }
    [UnityTest,Timeout(600000)]
    public IEnumerator ActualBenchAndProbes()
    {
        EditorSceneManager.OpenScene("Assets/NeoXR/Scenes/StereoBench.unity");
        yield return new EnterPlayMode();
        if(!Application.isPlaying)yield return new EnterPlayMode();
        yield return null;
        var lab=Object.FindAnyObjectByType<LabDirector>();
        lab.UseTestProfile();
        void Tap(Command id)=>lab.TestTap(id);
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        T Get<T>(string name)=>(T)typeof(LabDirector).GetField(name,flags).GetValue(lab);
        object Call(string name,params object[] args)=>typeof(LabDirector).GetMethod(name,flags).Invoke(lab,args);
        Tap(Command.Offline);Tap(Command.Begin);Tap(Command.VR);lab.TestDiscovery();Tap(Command.Proceed);
        var model=Get<LabSpecimen>("model");var room=model.Room.transform;
        var cam=Get<Camera>("left");
        Vector2 Point(Transform t)=>Vector2.Scale(Get<Vector2>("viewport"),(Vector2)cam.WorldToViewportPoint(t.position)-Vector2.one*.5f);
        for(int i=0;i<3;i++)
        {
            var tube=model.Tubes[i];
            var point=Point(tube);
            Assert.AreEqual(Command.TubeA+i,Call("BenchHit",point));
            Call("StartGrip",Command.TubeA+i,point,1);
            var target=new Pose(room.TransformPoint(BenchRules.Rim+Vector3.up*.39f),room.rotation*Quaternion.Euler(0,0,180));
            // Exercise a moderate right-hand tilt with the actual collision
            // constraints and active lesson, then repeat with other solutions.
            var moderate=Quaternion.Euler(0,0,48);
            target=new Pose(room.TransformPoint(BenchRules.Rim+Vector3.up*.38f-moderate*Vector3.up*.174f),room.rotation*moderate);
            for(int k=0;k<60;k++)Call("MoveTube",target,.04f);
            Assert.AreEqual(i,lab.course.P.answer);
            Assert.True(model.Bath.gameObject.activeSelf);
            Call("EndGrip",false);
            Tap(Command.ResetTrial);
            Assert.AreEqual(-1,lab.course.P.answer);
            Assert.False(model.Bath.gameObject.activeSelf);
            Assert.AreEqual(BenchRules.Rack(i),tube.localPosition);
        }
        // A timeout in the middle of a pour must survive future physics ticks.
        var first=model.Tubes[0];
        Call("StartGrip",Command.TubeA,Point(first),1);
        var tilted=new Pose(room.TransformPoint(BenchRules.Rim+Vector3.up*.39f),room.rotation*Quaternion.Euler(0,0,180));
        Call("MoveTube",tilted,.04f);
        var p0=first.position;var r0=first.rotation;var liquid=model.Liquid[0].localScale;
        Assert.Less(liquid.y,1);
        Call("ApplyGrip",false,10d);
        Assert.False(model.Stream.gameObject.activeSelf);
        Call("ApplyGrip",false,11d);
        for(int i=0;i<90;i++)Call("BenchTick");
        Assert.AreEqual(p0,first.position);
        Assert.AreEqual(r0,first.rotation);
        Assert.AreEqual(liquid,model.Liquid[0].localScale);
        Assert.AreEqual(Command.TubeA,Call("BenchHit",Point(first)));
        Call("StartGrip",Command.TubeA,Point(first),1);
        for(int i=0;i<10;i++)Call("MoveTube",tilted,.04f);
        Assert.AreEqual(0,lab.course.P.answer);
        Call("EndGrip",true);
        Tap(Command.Center);
        Assert.AreEqual(0,lab.course.P.answer);
        Assert.True(model.Bath.gameObject.activeSelf);
        Tap(Command.ResetTrial);
        lab.course.Start(2);Tap(Command.Proceed);lab.Tick();
        for(int i=0;i<3;i++)
        {
            var item=model.Cargo[i];var point=Point(item);
            Assert.AreEqual(Command.Oxygen+i,Call("BenchHit",point));
            Call("BeginCargo",Command.Oxygen+i);
            Call("MoveCargo",model.Root.TransformPoint(new Vector3(-.25f,item.localPosition.y,0)));
            Assert.AreEqual(i!=2,item.localPosition.x<0);
            Call("Release");
        }
        Tap(Command.Tools);Tap(Command.Home);
        var original=lab.course;
        Tap(Command.Settings);Tap(Command.Stats);Tap(Command.Validation);
        Assert.AreNotSame(original,lab.course);
        var hud=Get<LabHud>("a");
        Assert.AreEqual(Command.TestClick,hud.LocalHit(new Vector2(-246,208)));
        Assert.AreEqual(Command.TestClick,hud.LocalHit(new Vector2(-246,251)));
        Assert.AreEqual(Command.None,hud.LocalHit(new Vector2(-125,208)));
        var console=GameObject.Find("Lab console").transform;
        var button=console.TransformPoint(new Vector3(-246,208,0)*.8f);
        var cameraPose=new Pose(cam.transform.position,cam.transform.rotation);
        for(int i=-3;i<=3;i++)
        {
            cam.transform.SetPositionAndRotation(cameraPose.position+Vector3.right*i*.045f,Quaternion.Euler(0,i*5,0)*cameraPose.rotation);
            Vector2 hit=Vector2.Scale(Get<Vector2>("viewport"),(Vector2)cam.WorldToViewportPoint(button)-Vector2.one*.5f);
            Assert.AreEqual(Command.TestClick,hud.Hit(hit));
        }
        Tap(Command.TestClick);Assert.AreEqual(1,Get<int>("testClicks"));
        for(int i=0;i<3;i++)Assert.AreEqual(Command.TubeA+i,Call("Hit",Point(model.Tubes[i])));
        tilted=new Pose(room.TransformPoint(BenchRules.Rim+Vector3.up*.39f),room.rotation*Quaternion.Euler(0,0,180));
        Call("StartGrip",Command.TubeA,Point(first),1);
        Call("MoveTube",tilted,.04f);
        var retained=first.position;
        float fraction=Get<float[]>("poured")[0];
        for(int tick=0;tick<12;tick++)Call("PlaceTube",tilted,.04f,false);
        Assert.AreEqual(fraction,Get<float[]>("poured")[0]);
        Assert.That(fraction,Is.InRange(.01f,.99f));
        Call("MoveTube",new Pose(tilted.position,room.rotation),.04f);
        Assert.AreEqual(fraction,Get<float[]>("poured")[0]);
        Call("MoveTube",tilted,.04f);
        Assert.Greater(Get<float[]>("poured")[0],fraction);
        Call("ApplyGrip",false,30d);
        Call("ApplyGrip",false,31d);
        Assert.AreEqual(retained,first.position);
        Assert.False(Get<bool[]>("falling")[0]);
        Assert.False(model.Stream.gameObject.activeSelf);
        Tap(Command.Home);
        Assert.AreSame(original,lab.course);
        yield return new ExitPlayMode();
    }
}
