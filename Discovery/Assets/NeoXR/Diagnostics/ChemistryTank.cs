using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;
namespace NeoXR.Diagnostics {
 internal sealed class ChemistryTank {
  readonly Transform root=new GameObject("04 • Anthocyanins").transform;
  readonly List<Object> assets=new();
  readonly Transform tube,jet,contents,band,top;
  readonly Transform[] gas=new Transform[42];
  readonly Material pigment,fluid,stripe;
  readonly Mesh bead;
  float foam,swirl;
  public float Dose {get;private set;}
  public int Phase {get;private set;}
  public bool Pouring {get;private set;}
  public Vector3 Position=>tube.position;
  public void Clear(int phase){Phase=phase;Dose=0;if(phase!=4)foam=swirl=0;Pouring=false;}
  public void Hide()=>root.gameObject.SetActive(false);
  public void Dispose(){if(root)Object.Destroy(root.gameObject);foreach(var a in assets)if(a)Object.Destroy(a);}
  Material Mat(Color color,int order){
   var m=new Material(Resources.Load<Shader>("GlassLab"));m.SetColor("_Tint",color);m.renderQueue=3000+order;assets.Add(m);return m;
  }
  Mesh Turn(params Vector2[] profile){
   const int n=56;
   var mesh=new Mesh();assets.Add(mesh);var v=new Vector3[profile.Length*n];var tris=new int[(profile.Length-1)*6*n];
   for(int j=0;j<profile.Length;j++)for(int i=0;i<n;i++){
    int a=j*n+i,b=j*n+(i+1)%n;float angle=2*PI*i/n;
    v[a]=new Vector3(Cos(angle)*profile[j].x,profile[j].y,Sin(angle)*profile[j].x);
    if(j==profile.Length-1)continue;
    int k=a*6;tris[k]=a;tris[k+1]=a+n;tris[k+2]=b;tris[k+3]=b;tris[k+4]=a+n;tris[k+5]=b+n;
   }
   mesh.vertices=v;mesh.triangles=tris;mesh.RecalculateNormals();return mesh;
  }
  Transform Make(string label,Transform parent,Mesh shape,Material mat,Vector3 p=default){
   var o=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));o.transform.SetParent(parent,false);
   o.GetComponent<MeshFilter>().sharedMesh=shape;o.GetComponent<MeshRenderer>().sharedMaterial=mat;o.transform.localPosition=p;return o.transform;
  }
  Mesh Cylinder(float r,float bottom,float end)=>Turn(new(0,bottom),new(r,bottom),new(r,end),new(0,end));
  public ChemistryTank(){
   var glass=Mat(new Color(.24f,.72f,.9f,.12f),6);var rim=Mat(new Color(.54f,.91f,1,.46f),7);
   pigment=Mat(new Color(.55f,.2f,.98f,.9f),1);fluid=Mat(new Color(.36f,.84f,1,.62f),3);stripe=Mat(Color.cyan,7);
   var vessel=Make("Cuve",root,Turn(new(0,0),new(.192f,0),new(.199f,.006f),new(.2f,.018f),new(.2f,.235f),new(.203f,.24f),new(.196f,.244f),new(.194f,.232f),new(.194f,.01f),new(0,.01f)),glass,new Vector3(.126f,-.147f,0));
   Make("Lip",vessel,Turn(new(.196f,.238f),new(.201f,.239f),new(.201f,.241f),new(.196f,.242f)),rim);
   Make("Foot",vessel,Cylinder(.207f,-.003f,.003f),rim);
   contents=Make("Indicator",vessel,Cylinder(.193f,0,1),pigment,new Vector3(0,.011f,0));
   top=Make("Meniscus",vessel,Turn(new(0,0),new(.191f,0),new(.193f,.003f)),pigment);
   tube=Make("Borosilicate",root,Turn(new(0,-.136f),new(.016f,-.132f),new(.029f,-.118f),new(.033f,-.103f),new(.033f,.125f),new(.037f,.129f),new(.036f,.134f),new(.03f,.132f),new(.03f,-.103f),new(.025f,-.116f),new(0,-.132f)),glass);
   Make("Solution",tube,Turn(new(0,-.131f),new(.018f,-.124f),new(.029f,-.104f),new(.029f,.128f),new(0,.128f)),fluid);
   band=Make("Reagent",tube,Turn(new(.0335f,.073f),new(.0335f,.089f)),stripe);
   for(int j=0;j<6;j++)Make("Graduation",tube,Turn(new(.0335f,0),new(.0335f,.0015f)),rim,Vector3.up*(j*.024f-.088f));
   var stream=Mat(new Color(.45f,.87f,1,.67f),4);
   jet=Make("Flow",root,Cylinder(.009f,0,1),stream);
   var profile=new Vector2[10];for(int j=0;j<10;j++){float a=PI*(j/9f-.5f);profile[j]=new Vector2(Cos(a),Sin(a));}
   bead=Turn(profile);var pearl=Mat(new Color(.7f,.95f,1,.4f),5);
   for(int j=0;j<gas.Length;j++)gas[j]=Make("CO2",vessel,bead,pearl);
   Hide();
  }
  // Equal illustrative volumes. The bicarbonate solution carries a slight excess of base.
  public static Color Indicator(int phase,float f){
   Color purple=new(.52f,.13f,.9f,.92f),dilute=new(.62f,.37f,1,.78f),pink=new(1,.05f,.26f,.95f),blue=new(.035f,.69f,.91f,.88f);
   if(phase<=1)return Color.Lerp(purple,dilute,f);
   if(phase==2)return Color.Lerp(dilute,pink,SmoothStep(0,1,f*5));
   if(phase==4)return blue;
   return Color.Lerp(Color.Lerp(pink,purple,SmoothStep(0,1,(f-.49f)*3)),blue,SmoothStep(0,1,(f-.82f)*6));
  }
  public void Frame(Pose anchor,float travel,float tilt,float dt,bool hot){
   root.gameObject.SetActive(true);root.SetPositionAndRotation(anchor.position+anchor.rotation*new Vector3(0,.075f,1.17f),anchor.rotation);
   float u=Clamp01(travel),a=Clamp(tilt,0,120);
   tube.gameObject.SetActive(Phase<4);
   tube.localPosition=Vector3.Lerp(new Vector3(-.268f,.005f,0),new Vector3(-.038f,.228f,0),u);
   tube.localRotation=Quaternion.Euler(0,0,-a);
   var lip=tube.localPosition+tube.localRotation*new Vector3(.027f,.132f,0);
   var rate=InverseLerp(68,106,a);
   Pouring=Phase<4 && u>.79f && lip.x>-.055f && lip.x<.305f && lip.y>.097f && rate>0 && Dose<1;
   float amount=Pouring?Min(1-Dose,dt*rate*.47f):0;
   Dose+=amount;
   float height=.057f+.046f*(Phase==4?3:Max(0,Phase-1)+Dose);
   contents.localScale=new Vector3(1,height,1);top.localPosition=Vector3.up*(height+.011f);
   swirl=MoveTowards(swirl,Pouring?1:0,dt*1.6f);
   pigment.SetFloat("_Mix",swirl);pigment.SetColor("_Tint",Indicator(Phase,Dose));
   stripe.SetColor("_Tint",Phase<=1?Color.cyan:Phase==2?new Color(1,.58f,.03f):new Color(.18f,1,.63f));
   float rad=a*Deg2Rad;
   float boundary=Abs(Cos(rad))*.132f+Abs(Sin(rad))*.029f;
   fluid.SetFloat("_Tilt",rad);fluid.SetFloat("_Fill",Lerp(-boundary,boundary,(1-Dose)*.74f));
   jet.gameObject.SetActive(Pouring);
   float surface=-.136f+height;
   jet.localPosition=new Vector3(lip.x,surface,0);jet.localScale=new Vector3(rate,Max(.001f,lip.y-surface),rate);
   if(Phase==3 && amount>0 && Dose<.89f)foam=1;else foam=MoveTowards(foam,0,dt*.36f);
   for(int j=0;j<gas.Length;j++){
    var b=gas[j];bool active=j<(hot?16:42)*foam;b.gameObject.SetActive(active);if(!active)continue;
    float t=Repeat(Time.time*(.65f+j%4*.19f)+j*.618f,1),r=.025f+.021f*(j%7);
    b.localPosition=new Vector3(Cos(j*4.1f)*r+.009f*Sin(t*8+j),.014f+t*height,Sin(j*4.1f)*r);
    b.localScale=Vector3.one*((.0025f+.0011f*(j%5))*Sin(PI*t));
   }
  }
 }
}

