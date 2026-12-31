using System.Collections;
using System.Reflection;
using System.IO;
using NeoXR.Diagnostics;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
public class DiscoveryWalk {
 void FastTapAndVolumeLimits(){
  var signal=new ContactSignal{Close=.56f,Open=.735f};
  signal.Sample(.061f,.055f,.38f,.95f,1,false);
  signal.Sample(.028f,.055f,.38f,.95f,1.05,false);
  Assert.True(signal.Firm && signal.Closed);
  signal.Sample(.061f,.055f,.38f,.95f,1.1,false);Assert.False(signal.Closed);
  var tank=new ChemistryTank();
  try{
   tank.Clear(2);tank.Frame(Pose.identity,0,115,2,false);Assert.AreEqual(0,tank.Dose);
   tank.Frame(Pose.identity,1,0,2,false);Assert.AreEqual(0,tank.Dose);
   tank.Frame(Pose.identity,1,110,1,false);Assert.That(tank.Dose,Is.InRange(.4f,.5f));
   tank.Frame(Pose.identity,1,110,3,false);Assert.AreEqual(1,tank.Dose);
   Assert.Greater(ChemistryTank.Indicator(2,1).r,ChemistryTank.Indicator(3,1).r);
  }finally{tank.Dispose();}
 }
 [Test] public void RoomBeforeHands(){
  var gate=new RoomLock();
  Assert.False(gate.Sample(true,0));Assert.False(gate.Sample(true,2.99f));
  Assert.False(gate.Sample(false,3));Assert.AreEqual(0f,gate.Progress);
  Assert.False(gate.Sample(true,4));Assert.True(gate.Sample(true,7));
  Assert.False(gate.Sample(false,7.1f));Assert.False(gate.Sample(true,8));
  Assert.True(gate.Sample(true,9.25f));
  gate.Clear();Assert.False(gate.Sample(true,10));Assert.False(gate.Sample(true,12));
 }
 [Test] public void NoGazeDuringBriefMiss(){
  var mode=new Modality();
  Assert.True(mode.Step(true,1,.55));Assert.False(mode.Step(false,1.4,.55));
  Assert.True(mode.Hands);Assert.True(mode.Step(false,1.6,.55));Assert.False(mode.Hands);
 }
 [UnityTest, Timeout(240000)]
 public IEnumerator BilingualWalk(){
  EditorSceneManager.OpenScene("Assets/NeoXR/Scenes/StereoBench.unity");
  yield return new EnterPlayMode();
  yield return null;
  FastTapAndVolumeLimits();var lab=Object.FindAnyObjectByType<LabDirector>();
  const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
  object Get(string n)=>typeof(LabDirector).GetField(n,flags).GetValue(lab);
  void Set(string n,object v)=>typeof(LabDirector).GetField(n,flags).SetValue(lab,v);
  void Call(string n,params object[] args)=>typeof(LabDirector).GetMethod(n,flags).Invoke(lab,args);
  void Click(Command c){Call("DiscoveryClick",c);lab.Tick();}
  yield return new WaitForSecondsRealtime(4.7f);
  lab.Tick();
  Set("lang",0);
  Call("Library");lab.Tick();
  int lastInput=PlayerPrefs.GetInt("input13",-1);
  Click(Command.Settings);Save("Inputs");
  bool OnPhoneMenu()=>(bool)typeof(LabDirector).GetProperty("PhoneMenu",flags).GetValue(lab);
  Assert.IsTrue(OnPhoneMenu());
  Set("stereo",true);Assert.IsFalse(OnPhoneMenu());Set("stereo",false);
  Set("quality",0);
  Click(Command.Hands);Click(Command.Retry);
  Assert.AreEqual("Hands",Get("applied").ToString());
  Assert.IsTrue((bool)Get("wantHands"));
  Assert.AreEqual("Training",Get("view").ToString());Assert.IsFalse(OnPhoneMenu());
  Assert.IsFalse((bool)Get("sessionOn"),"Editor must never pretend AR permission");
  Save("Trial");
  Click(Command.Settings);Click(Command.Offline);Click(Command.Back);
  Assert.IsFalse((bool)Get("wantHands"));
  Assert.IsTrue((bool)Get("offline"));
  Click(Command.Settings);Click(Command.VR);Click(Command.Retry);
  Assert.AreEqual("Spatial",Get("applied").ToString());
  Assert.IsFalse((bool)Get("wantHands"));
  Click(Command.Settings);Click(Command.Hands);Click(Command.Retry);
  Assert.IsTrue((bool)Get("wantHands"));
  Set("entered",Time.realtimeSinceStartup-2);lab.Tick();Click(Command.Begin);
  Assert.AreEqual("Library",Get("view").ToString());
  if(lastInput<0)PlayerPrefs.DeleteKey("input13");else PlayerPrefs.SetInt("input13",lastInput);
  Set("quality",PlayerPrefs.GetInt("preset",1));
  foreach(string key in new[]{"tap","bubble","success","logo","score","bed"})Assert.Greater(Resources.Load<AudioClip>("Listening/"+key).length,.05f);
  for(int lang=0;lang<2;lang++){
   for(int j=0;j<39;j++)Assert.Greater(Resources.Load<AudioClip>("Discovery/"+lang+"_"+j).length,.2f);
   Set("lang",lang);
   Call("Library");lab.Tick();
   Save("Library"+lang);
   Click(Command.Probe);Set("entered",Time.realtimeSinceStartup-2);lab.Tick();Click(Command.Begin);
   Assert.AreEqual(3,Get("lesson"));
   var tank=(ChemistryTank)Get("vat");
   tank.Frame(Pose.identity,1,112,3,false);lab.Tick();Click(Command.Next);
   Assert.AreEqual(1,Get("step"));
   for(int phase=1;phase<=3;phase++){
    Click(Command.Begin);Set("workspaceTime",3f);lab.Tick();
    tank.Frame(Pose.identity,1,112,1,false);lab.Tick();
    yield return null; Save($"Chem{lang}-{phase}");
    tank.Frame(Pose.identity,1,112,3,false);lab.Tick();Assert.AreEqual(phase+1,Get("step"));
   }
   Click(Command.Next);
   for(int i=0;i<3;i++){
    Click((Command)((int)Command.One+i));Set("entered",Time.realtimeSinceStartup-2);lab.Tick();Click(Command.Begin);
    yield return null;
    Assert.AreEqual("Course",Get("view").ToString());
    Click(Command.Inspect);Click(Command.Plus);Click(Command.Right);Click(Command.ToggleMode);
    Assert.Greater((float)Get("labZoom"),1);
    yield return null;Save($"Explore{lang}-{i}");Click(Command.Back);
    for(int k=0;k<8;k++){
     Assert.AreEqual(k,Get("step"));
     if(k==3||k==6){
      Assert.IsFalse((bool)Get("playingAction"));
      Click(Command.Begin);
      if(i==2&&k==3){Assert.IsFalse((bool)Get("playingAction"));Click(Command.Begin);}
      Assert.IsTrue((bool)Get("playingAction"));
      Set("acted",Time.realtimeSinceStartup-4);lab.Tick();
     }else if(k==7){
      Click(i==1?Command.One:Command.Two);Assert.IsFalse((bool)Get("done"));
      Click(i==1?Command.Two:Command.One);Assert.IsTrue((bool)Get("done"));Click(Command.Next);
     }else{
      if(k==2||k==4){yield return null;Save($"S0{i+1}-{lang}-{k}");}
      Click(Command.Next);
     }
    }
   }
  }
  yield return new ExitPlayMode();
 }
    static void Save(string name,bool recording=false)
    {
        var cam=GameObject.Find("Lab view").GetComponent<Camera>();
        var canvas=GameObject.Find("Bangre Néo Lab").GetComponent<Canvas>();
        var target=RenderTexture.GetTemporary(1600,720,24);
        var prior=RenderTexture.active;
        var texture=new Texture2D(1600,720,TextureFormat.RGB24,false);
        var clip=(RectTransform)canvas.transform.Find("Viewport");
        var oldScale=clip.localScale;
        var oldSize=clip.sizeDelta;
        try
        {
            cam.targetTexture=target;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;
            canvas.worldCamera=cam;
            canvas.planeDistance=.15f;
            clip.localScale=Vector3.one*(720f/oldSize.y);
            clip.sizeDelta=new Vector2(1600,720)/(720f/oldSize.y);
            Canvas.ForceUpdateCanvases();
            cam.Render();
            // Frustum candidates, not GPU submissions. Excludes UI and driver batching.
            if(!recording){
            var planes=GeometryUtility.CalculateFrustumPlanes(cam);
            int objects=0,glass=0;
            long triangles=0;
            foreach(var renderer in Object.FindObjectsByType<MeshRenderer>())
            {
                if(!renderer.enabled || (cam.cullingMask & (1<<renderer.gameObject.layer))==0 ||
                   !GeometryUtility.TestPlanesAABB(planes,renderer.bounds))continue;
                if(!renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh)continue;
                objects++;
                if(renderer.sharedMaterial && renderer.sharedMaterial.renderQueue>=3000)glass++;
                for(int k=0;k<filter.sharedMesh.subMeshCount;k++)
                    triangles+=filter.sharedMesh.GetIndexCount(k)/3;
            }
            var audit=Path.Combine(Application.dataPath,"..","geometry.tsv");
            if(name=="ouverture")File.WriteAllText(audit,"view\tmesh_renderers\ttransparent\ttriangles\tgrain_editor_bytes\n");
            var grain=Resources.Load<Texture2D>("Grain");
            File.AppendAllText(audit,$"{name}\t{objects}\t{glass}\t{triangles}\t{UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(grain)}\n");
            }
            RenderTexture.active=target;
            texture.ReadPixels(new Rect(0,0,1600,720),0,0);
            texture.Apply();
            if(recording)File.WriteAllBytes(Path.Combine(Application.dataPath,"..",name+".jpg"),texture.EncodeToJPG(95));
            else File.WriteAllBytes(Path.Combine(Application.dataPath,"..",name+".png"),texture.EncodeToPNG());
        }
        finally
        {
            clip.localScale=oldScale;
            clip.sizeDelta=oldSize;
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            cam.targetTexture=null;
            RenderTexture.active=prior;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(texture);
        }
    }
}





