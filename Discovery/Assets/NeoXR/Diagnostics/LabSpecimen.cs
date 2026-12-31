using System.Collections.Generic;
using UnityEngine;

namespace NeoXR.Diagnostics
{
    // One mesh per specimen. No primitive colliders or per-frame geometry rebuild.
    public sealed partial class LabSpecimen
    {
        readonly List<Vector3> vertices = new(), normals = new();
        readonly List<Color> colors = new();
        readonly List<int> indices = new();
        readonly Material material;
        readonly List<Mesh> meshes = new();
        public readonly Transform Root;
        public readonly GameObject Room;
        readonly GameObject dna, cell;
        Transform nucleus,mitochondria;
        public static readonly string[] Labels = {
            "DNA   /   A pairs with T. G pairs with C.",
            "Teal rails   /   Sugar and phosphate form each backbone.",
            "Gold and coral   /   Paired bases join the two strands.",
            "Animal cell   /   A cutaway through the membrane.",
            "Violet nucleus   /   Stores most of the cell’s DNA.",
            "Coral mitochondria   /   Produce ATP for the cell."
        };
        internal LabSpecimen(bool discoveryOnly){
            Root=new GameObject("Spatial reference").transform;
            Room=new GameObject("Origin");
            Root.gameObject.SetActive(false);
            Room.SetActive(false);
        }
        public LabSpecimen()
        {
            material = new Material(Resources.Load<Shader>("Lab"));
            material.SetTexture("_Tissue",Resources.Load<Texture2D>("Grain"));
            Root = new GameObject("Specimen").transform;
            Helix();
            dna = Finish("DNA",Root);
            Cell();
            cell = Finish("Cell",Root);
            nucleus.SetParent(cell.transform,false);
            mitochondria.SetParent(cell.transform,false);
            Room = BuildHall();
            BuildExperiments();
            BuildBench();
            Show(false);
        }
        public void Show(bool animal) { dna.SetActive(!animal); cell.SetActive(animal); }
        public void Dispose()
        {
            foreach(var mesh in meshes) if(mesh) Object.Destroy(mesh);
            Object.Destroy(material);Object.Destroy(aqueous);
            foreach(var finish in crafted.Values)Object.Destroy(finish);
            Object.Destroy(atelier);Object.Destroy(borosilicate);
            if(Root) Object.Destroy(Root.gameObject);
            if(Room) Object.Destroy(Room);
        }
        GameObject Finish(string name, Transform parent)
        {
            var mesh = new Mesh { name = name };
            if(vertices.Count>65534) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            meshes.Add(mesh);
            if(name=="DNA") dnaPoints=vertices.ToArray();
            if(name=="Cell") cellPoints=vertices.ToArray();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            if(parent==null)
                for(int i=0;i<colors.Count;i++){var c=colors[i];c.a=0;colors[i]=c;}
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(false);
            var go = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            go.GetComponent<MeshRenderer>().receiveShadows=false;
            vertices.Clear(); normals.Clear(); colors.Clear(); indices.Clear();
            return go;
        }
        Vector3[] dnaPoints,cellPoints;
        Vector3 previous;
        bool type;
        float extent;
        public float SupportHeight(Vector3 up,bool animal)
        {
            if(type==animal && (up-previous).sqrMagnitude<.000001f) return extent;
            previous=up; type=animal; extent=0;
            var points=animal?cellPoints:dnaPoints;
            foreach(var v in points) extent=Mathf.Max(extent,-Vector3.Dot(up,v));
            return extent;
        }
        public int Identify(Ray ray)
        {
            Vector3 p=Root.InverseTransformPoint(ray.origin);
            Vector3 dir=Root.InverseTransformDirection(ray.direction);
            float best=float.PositiveInfinity;
            int id=0;
            void Test(Vector3 center,float radius,int part)
            {
                Vector3 v=center-p;
                float t=Vector3.Dot(v,dir);
                float delta=radius*radius-(v-dir*t).sqrMagnitude;
                if(t<=0 || delta<0) return;
                float near=t-Mathf.Sqrt(delta);
                if(near<best) { best=near; id=part; }
            }
            Test(new Vector3(-.052f,.027f,-.095f),.11f,1);
            for(int i=0;i<5;i++) Test(Mito(i),.066f,2);
            return id;
        }
        static Vector3 Mito(int i)
        {
            Vector3 p=Quaternion.AngleAxis(72*i+13,Vector3.forward)*Vector3.right;
            return new Vector3(p.x*.225f,p.y*.158f,-.069f);
        }
        void Helix()
        {
            Vector3 x = default, y = default;
            for(int i=0;i<18;i++)
            {
                float a = i*.5984f;
                var mid = Vector3.up*((i-8.5f)*.038f);
                var v = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.123f;
                var l=mid-v; var r=mid+v;
                Ball(l,Vector3.one*.024f,0x39E6CE);
                Ball(r,Vector3.one*.024f,0x64B8FF);
                if(i>0) { Link(x,l,.016f,0x27B2A6); Link(y,r,.016f,0x368DD7); }
                bool flip = i%3==1;
                Link(l,mid,.014f,flip?0xFF745C:0xFFD260);
                Link(mid,r,.014f,flip?0xFFD260:0xFF745C);
                x=l; y=r;
            }
        }
        void Cell()
        {
            var core=V(-.052f,.027f,-.095f);
            Envelope(core,Vector3.one*.106f,1,0x9781EC,.045f);
            for(int i=0;i<27;i++){
                float a=i*2.39996f,r=Mathf.Sqrt((i+.5f)/27);
                Ball(core+V(r*Mathf.Cos(a),r*Mathf.Sin(a),-Mathf.Sqrt(1-r*r))*.105f,Vector3.one*.006f,0xDEC6FF,null,8);
            }
            Ball(new Vector3(-.075f,.043f,-.178f),Vector3.one*.037f,0x5630A0);
            nucleus=Finish("Noyau",Root).transform;
            for (int i=0;i<5;i++)
            {
                var q=Quaternion.AngleAxis(72*i+13,Vector3.forward);
                var p=Mito(i);
                // Cutaway of the outer envelope and folded inner membrane.
                Ball(p,V(.041f,.075f,.035f),0xE55B49,q,18);
                Ball(p+q*V(0,0,-.015f),V(.033f,.066f,.027f),0x973544,q,16);
                Vector3 previous=default;
                for(int j=0;j<=16;j++)
                {
                    float k=(j-8)/8f;
                    var point=p+q*V(Mathf.Sin(j*1.57f)*.021f,k*.054f,-.042f+.013f*k*k);
                    if(j>0)Link(previous,point,.0045f,0xFFBE6E);
                    previous=point;
                }
            }
            mitochondria=Finish("Mitochondries",Root).transform;
            for(int i=0;i<48;i++)
            {
                float a=i*Mathf.PI/24;
                var c=V(.32f*Mathf.Cos(a),.252f*Mathf.Sin(a),-.005f);
                Ball(c,V(.018f,.018f,.018f),0x88D9BB,null,8);
            }
            // Curved sacs of the Golgi apparatus beside the nucleus and small vesicles.
            for(int k=0;k<4;k++){
                Vector3 prev=default;
                for(int j=-5;j<=5;j++){
                    var p=V(.104f+.015f*k-.0011f*j*j,.022f+j*.012f,-.111f);
                    if(j>-5)Link(prev,p,.007f,0xFFD476);
                    prev=p;
                }
                Ball(prev+V(.009f,.014f),V(.006f,.006f,.006f),Gold,null,8);
            }
            // Flattened rough ER follows the nuclear envelope. Ribosomes sit on the cytosolic side.
            for(int k=0;k<3;k++){
                var last=Vector3.zero;
                for(int i=0;i<19;i++){
                    float t=1.34f+i*.149f;
                    var pt=V(-.052f+(.123f+.016f*k)*Mathf.Cos(t),.027f+(.12f+.016f*k)*Mathf.Sin(t),-.1f+.009f*Mathf.Cos(4*t));
                    if(i>0)Rod(last,pt,.0068f,0x7879CE,7);
                    if(i%2==0)Ball(pt+V(0,0,-.009f),Vector3.one*.0054f,0xE9C2FA,null,8);
                    last=pt;
                }
            }
            Envelope(V(0,0,.09f),V(.345f,.28f,.145f),1,0x18646F,.062f);
            Ball(new Vector3(0,0,.043f),new Vector3(.317f,.249f,.139f),0x389E9D,null,32);
        }
        void Link(Vector3 a,Vector3 b,float radius,int rgb) =>
            Ball((a+b)*.5f,new Vector3(radius,radius,(a-b).magnitude*.55f),rgb,Quaternion.LookRotation(b-a,Mathf.Abs((b-a).normalized.y)>.99f ? Vector3.right : Vector3.up),8);
        void Ball(Vector3 p,Vector3 r,int rgb,Quaternion? rotation=null,int sides=16)
        {
            var q=rotation??Quaternion.identity;
            Color color = new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            if(QualitySettings.activeColorSpace==ColorSpace.Linear) color=color.linear;
            for(int j=0;j<=sides/2;j++)
            {
                float a=j*2*Mathf.PI/sides;
                for(int i=0;i<sides;i++)
                {
                    float b=i*2*Mathf.PI/sides;
                    var n=new Vector3(Mathf.Sin(a)*Mathf.Cos(b),Mathf.Cos(a),Mathf.Sin(a)*Mathf.Sin(b));
                    int k=vertices.Count, t=i==sides-1?k-i:k+1;
                    vertices.Add(p+q*Vector3.Scale(r,n));
                    normals.Add(q*new Vector3(n.x/r.x,n.y/r.y,n.z/r.z).normalized);
                    colors.Add(color);
                    if(j==0) continue;
                    indices.Add(k-sides); indices.Add(t-sides); indices.Add(k);
                    indices.Add(k); indices.Add(t-sides); indices.Add(t);
                }
            }
        }
    }
}
