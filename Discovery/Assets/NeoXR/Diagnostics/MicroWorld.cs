using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;
namespace NeoXR.Diagnostics {
 internal sealed class MicroWorld {
 public bool free;public Quaternion rotation;public float scale=1;
 readonly Transform stage=new GameObject("Microscopy").transform;
 readonly Dictionary<int,Material> paints=new();
 readonly List<Mesh> meshes=new();
 readonly List<Transform> detail=new();
 Transform cell,membrane,vacuole,nucleus,grain,pocket;
 Transform[] arms=new Transform[2],seeds=new Transform[6],water=new Transform[16];
 Transform[] flecks=new Transform[45];Vector3[] rest=new Vector3[45];Mesh bead,disc;Vector3[] points;int current=-1;
 float lastShape=-8;
 const int rings=36,sides=80;
 static float PowS(float x,float p)=>Sign(x)*Pow(Abs(x),p);
 // Parametric surfaces. Two shared grids for the resting and active red cells.
 Mesh Surface(int kind,int n=24,int m=48){
  Mesh mesh=new Mesh();meshes.Add(mesh);
  var v=new Vector3[(n+1)*m];int[] indices=new int[n*m*6];
  for(int j=0;j<=n;j++)for(int i=0;i<m;i++){
   float a=2*PI*i/m,b=PI*(j/(float)n-.5f);
   int k=j*m+i;
   float r=Cos(b),x=Cos(a)*r,y=Sin(a)*r,z=Sin(b);
   var p=new Vector3(x,y,z);
   if(kind==1)p.z=z*(.205f+.99f*r*r-.56f*r*r*r*r);
   if(kind==2)p=new Vector3(PowS(x,.28f)+.115f*y+.027f*Sin(y*5),PowS(y,.28f)+.051f*x+.022f*Sin(x*6),PowS(z,.68f));
   if(kind==4){
    float wave=1+.046f*Sin(a*6+.2f)+.019f*Cos(a*11+2*z);
    p=new Vector3(PowS(x,.63f)*wave+.11f*y,PowS(y,.6f)*wave+.073f*x,PowS(z,.7f));
   }
   if(kind==3)p*=1+.061f*Sin(7*a+3*z)*r+.036f*Cos(11*b-4*a)*r+.014f*Sin(21*x+15*y);
   v[k]=p;
   if(j==n)continue;
   int h=j*m+(i+1)%m,t=k*6;
   indices[t]=k;indices[t+1]=h;indices[t+2]=k+m;indices[t+3]=h;indices[t+4]=h+m;indices[t+5]=k+m;
  }
  mesh.vertices=v;mesh.triangles=indices;mesh.RecalculateNormals();return mesh;
 }
 Transform Part(string name,Mesh mesh,int color,float x,float y,float z,float w,float h,float depth){
  var obj=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));var t=obj.transform;t.SetParent(stage,false);
  t.localPosition=new Vector3(x,y,z);t.localScale=new Vector3(w,h,depth);
  if(!paints.TryGetValue(color,out var mat)){
   mat=new Material(Resources.Load<Shader>("CellLight"));
   mat.SetColor("_Tint",new Color32((byte)(color>>16),(byte)(color>>8),(byte)color,255));mat.SetTexture("_Grain",Resources.Load<Texture2D>("Grain"));paints[color]=mat;
  }
  obj.GetComponent<MeshFilter>().sharedMesh=mesh;obj.GetComponent<MeshRenderer>().sharedMaterial=mat;return t;
 }
 void Build(int id){
  foreach(Transform t in stage)Object.Destroy(t.gameObject);
  foreach(var mesh in meshes)Object.Destroy(mesh);meshes.Clear();detail.Clear();
  current=id;lastShape=-8;bead=Surface(0,12,20);
  if(id==0){
   disc=Surface(1,rings,sides);points=disc.vertices;
   cell=Part("Erythrocyte",disc,0xd42942,0,0,0,.185f,.185f,.185f);
   var far=Surface(1);
   for(int i=0;i<8;i++){
    float a=i*PI*.25f+.29f;
    var t=Part("Blood stream",far,0x8f1d37,.69f*Cos(a)+.079f*Sin(i*32),.288f*Sin(a)+.077f*Cos(27*i),.29f+.14f*Cos(a*3),.118f,.118f,.118f);
    t.localRotation=Quaternion.Euler(22+13*i,37*i,0);detail.Add(t);
   }
  }else if(id==1){
   var wall=Surface(2,36,80);var softLayer=Surface(4,38,80);
   for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){
    float x=i*.607f+j*.176f,y=j*.303f+i*.017f;
    var w=Part("Cellulose",wall,0xeace93,x,y,.032f,.307f,.168f,.029f);
    var l=Part("Lumen",wall,0xb6789c,x,y,.009f,.292f,.151f,.027f);
    if(i!=0||j!=0){detail.Add(w);detail.Add(l);detail.Add(Part("Anthocyanins",wall,(i+j)%2==0?0x842057:0x69255a,x,y,-.02f,.272f,.135f,.018f));}
   }
   membrane=Part("Protoplast",softLayer,0xfab38e,0,0,-.033f,1,1,1);
   vacuole=Part("Vacuole",softLayer,0xbb2462,0,0,-.056f,1,1,1);
   for(int n=0;n<45;n++){
    float theta=2*PI*n/45;
    float r=.002f+.0018f*(1+Cos(13*theta));
    var speck=Part("Cytoplasm",bead,0xf8b999,0,0,0,r,r*.8f,r*.52f);
    speck.SetParent(stage,false);speck.localPosition=new Vector3(.268f*PowS(Cos(theta),.62f)+.03f*Sin(theta),.133f*PowS(Sin(theta),.62f)+.008f*Cos(theta),-.071f);
    flecks[n]=speck;rest[n]=speck.localPosition;
   }
   nucleus=Part("Nucleus",bead,0x643453,0,0,-.085f,.028f,.019f,.013f);
  }else{
   var soft=Surface(3,44,84);
   cell=Part("Phagocyte",soft,0x328c98,-.09f,0,0,.194f,.171f,.095f);
   for(int i=0;i<3;i++)Part("Lobulated nucleus",soft,0x584480,-.181f+i*.034f,.034f*Sin(i*2),-.087f,.042f,.048f,.017f);
   for(int i=0;i<24;i++){
    float a=i*2.39996f;detail.Add(Part("Granules",bead,0x80d3bd,-.09f+.153f*Cos(a),.13f*Sin(a),-.059f,.006f,.006f,.006f));
   }
   for(int i=0;i<2;i++)arms[i]=Part("Pseudopod",bead,0x49afac,0,0,0,1,1,1);
   grain=Part("Particle",soft,0xffac32,0,0,0,.039f,.034f,.032f);
   pocket=Part("Vesicle",bead,0xa9fff1,0,0,0,.052f,.05f,.011f);
   for(int i=0;i<6;i++)seeds[i]=Part("Cargo",bead,0xffc152,0,0,0,.011f,.011f,.011f);
  }
  if(id<2)for(int i=0;i<water.Length;i++)water[i]=Part("Water tracer",bead,0x67deff,0,0,0,.006f,.006f,.006f);
 }
 void Red(float f){
  if(Abs(lastShape-f)<.004f)return;lastShape=f;
  for(int j=0;j<=rings;j++)for(int i=0;i<sides;i++){
   float a=2*PI*i/sides,b=PI*(j/(float)rings-.5f),r=Cos(b),z=Sin(b);
   float x=r*Cos(a),y=r*Sin(a);
   var p=new Vector3(x,y,z*(.205f+.99f*r*r-.56f*r*r*r*r));
   if(f>=0)p=Vector3.Lerp(p,new Vector3(x,y,z)*.838f,f);
   else p=Vector3.Lerp(p,new Vector3(x,y,z*.7f)*(.681f+.17f*Pow(Max(0,Cos(13*a+2*Sin(b*5))*Cos(b*11)),2)*r),-f);
   points[j*sides+i]=p;
  }
  disc.vertices=points;disc.RecalculateNormals();
 }
 public void Show(bool visible,int id,int step,float u,Pose anchor,int quality,bool hot,float age){
  stage.gameObject.SetActive(visible);if(!visible)return;
  if(id!=current)Build(id);
  float t=Time.time;
  stage.SetPositionAndRotation(anchor.position+anchor.rotation*new Vector3(0,.112f,1.19f),anchor.rotation);
  stage.localScale=Vector3.one*(id==2?1.28f:id==0?1.12f:1.23f)*(.945f+.055f*SmoothStep(0,1,age/2));
  if(free){stage.localRotation=anchor.rotation*rotation;stage.localScale*=scale;}
  foreach(var part in detail)part.gameObject.SetActive(!free && !hot && quality>0);
  bool second=step>=5;
  if(id==0){
   for(int j=0;j<detail.Count;j++){
    float a=j*PI*.25f+.29f;
    var q=detail[j];q.localPosition=new Vector3(.69f*Cos(a)+.079f*Sin(j*32)+.038f*Sin(t*.39f+j),.288f*Sin(a)+.077f*Cos(27*j)+.023f*Sin(t*.7f+j),.29f+.14f*Cos(a*3));
   }
   Red(second?-u:u);cell.localRotation=free?Quaternion.Euler(22,-14,8):Quaternion.Euler(25+21*Sin(.61f*t),-24+17*Cos(.75f*t),8);
  }else if(id==1){
   float v=second?1-u:u;
   for(int i=0;i<45;i++){
    flecks[i].localPosition=Vector3.Scale(rest[i],new Vector3(1-v*.355f,1-v*.35f,1));
    flecks[i].gameObject.SetActive(!hot);
   }
   membrane.localScale=new Vector3(.287f-.093f*v,.147f-.048f*v,.017f);
   vacuole.localScale=new Vector3(.267f-.103f*v,.126f-.051f*v,.017f);
   nucleus.localPosition=new Vector3(-.211f+.071f*v,-.071f+.026f*v,-.084f);
  }else{
   float approach=SmoothStep(0,1,u*3),close=SmoothStep(0,1,(u-.28f)*2),inside=SmoothStep(0,1,(u-.72f)*3.6f);
   float x=second?Lerp(-.022f,.105f,Min(1,u*1.8f)):.291f-.145f*approach-.166f*inside;
   grain.gameObject.SetActive(!second);grain.localPosition=new Vector3(x,0,-.124f);
   pocket.localPosition=new Vector3(x,0,-.101f);
   pocket.localScale=new Vector3(.054f,.052f,.012f)*(second?1-SmoothStep(0,1,(u-.48f)*4):inside);
   for(int i=0;i<2;i++){
    float sign=i==0?-1:1,k=close*(1-inside);
    arms[i].localPosition=new Vector3(.058f+k*.062f,sign*(.057f-.018f*k),-.023f);
    arms[i].localRotation=Quaternion.Euler(0,0,-sign*k*19);
    arms[i].localScale=new Vector3(.095f,.024f,.028f)*k*(second?0:1);
   }
   for(int i=0;i<6;i++){
    seeds[i].gameObject.SetActive(second);float a=i*PI/3,e=Max(0,(u-.5f)*2);
    seeds[i].localPosition=new Vector3(x+.023f*Cos(a)+e*(.167f+.052f*Cos(a)),(.023f+.079f*e)*Sin(a),-.127f);
   }
  }
  if(id<2)for(int i=0;i<water.Length;i++){
   float a=i*2.39996f,q=Repeat(t*.48f+i*.366f,1);
   bool inward=id==0?!second:second;if(step<2)inward=i%2==0;
   float r=Lerp(.106f,.305f,inward?1-q:q);
   water[i].localPosition=new Vector3(r*Cos(a)*(id==1?1.34f:1),r*Sin(a)*.94f,-.19f);
   water[i].localScale=Vector3.one*(.007f*Sin(q*PI));
   water[i].gameObject.SetActive(step==1||u>.001f&&u<.999f);
  }
 }
 public void Dispose(){foreach(var m in meshes)Object.Destroy(m);foreach(var m in paints.Values)Object.Destroy(m);if(stage)Object.Destroy(stage.gameObject);}
 }
}
