using System.Collections.Generic;
using UnityEngine;

namespace NeoXR.Diagnostics
{
    public sealed partial class LabDirector
    {
        void LevelFluids()
        {
            if(!model.Basin.gameObject.activeInHierarchy)return;
            for(int i=0;i<3;i++)
                model.levels[i].Level(1-poured[i],model.Room.transform.up,!reducedMotion && tubeIndex==i && handDrag);
        }
    }

    public sealed partial class LabSpecimen
    {
        internal readonly FluidSurface[] levels=new FluidSurface[3];

        // Closed cylinder clipped against local gravity. A bounded impulse affects
        // only the viewing plane. VesselProfile owns every change of dose.
        internal sealed class FluidSurface
        {
            const int N=24;
            const float H=.334f,R=.048f;
            readonly Transform tr;
            readonly Mesh mesh;
            readonly Color dye;
            readonly Vector3[] rim=new Vector3[N],face=new Vector3[2*N+2],clipped=new Vector3[N+2],cut=new Vector3[2*N+2];
            readonly List<Vector3> verts=new(450),normals=new(450);
            readonly List<Color> colors=new(450);
            readonly List<int> indices=new(800);
            Vector3 normal,previous,velocity,wave;
            float plane,remain=-1;
            int count;
            internal FluidSurface(Transform t,int color)
            {
                tr=t;mesh=t.GetComponent<MeshFilter>().sharedMesh;
                mesh.MarkDynamic();dye=Pigment(color);
                previous=t.position;
                for(int i=0;i<N;i++)rim[i]=RingPoint(i*2*Mathf.PI/N,R,0);
            }
            internal void Level(float fraction,Vector3 up,bool held)
            {
                float dt=Mathf.Clamp(Time.unscaledDeltaTime,.01f,.08f);
                var next=Vector3.ClampMagnitude((tr.position-previous)/dt,1);
                previous=tr.position;
                if(held)wave=Vector3.ClampMagnitude(wave+(next-velocity)*.24f,.17f);
                velocity=held?next:Vector3.zero;
                wave*=Mathf.Exp(-7*dt);
                var n=tr.InverseTransformDirection((up+wave).normalized);
                if(fraction<.0001f || (remain==fraction && (normal-n).sqrMagnitude<.000005f))return;
                remain=fraction;normal=n;
                // Integrate circular segments along the tube. At horizontal
                // tilt all sections have the same area, including thin doses.
                float rise=H*Mathf.Abs(n.y),span=R*Mathf.Sqrt(n.x*n.x+n.z*n.z);
                float bottom=Mathf.Min(n.y*H,0);
                float lo=-span,hi=rise+span;
                for(int k=0;k<16;k++)
                {
                    float z=(lo+hi)*.5f;
                    float filled=span<.00001f?Mathf.Clamp01(z/rise):
                        rise<.0001f?Segment((z-rise*.5f)/span):
                        span*(Integral(z/span)-Integral((z-rise)/span))/rise;
                    if(filled*H<.257f*remain)lo=z;else hi=z;
                }
                plane=bottom+(lo+hi)*.5f;
                verts.Clear();normals.Clear();colors.Clear();indices.Clear();count=0;
                Vector3 h=Vector3.up*H;
                for(int i=0;i<N;i++)
                {
                    Vector3 a=rim[i],b=rim[(i+1)%N];
                    face[0]=a;face[1]=b;face[2]=b+h;face[3]=a+h;
                    Clip(4,(a+b).normalized);
                }
                for(int i=0;i<N;i++)face[i]=rim[i]+h;
                Clip(N,Vector3.up);
                for(int i=0;i<N;i++)face[i]=rim[N-1-i];
                Clip(N,Vector3.down);
                if(count>=3)
                {
                    Vector3 c=default;for(int i=0;i<count;i++)c+=cut[i];c/=count;
                    var u=Vector3.Cross(n,Mathf.Abs(n.y)>.95f?Vector3.right:Vector3.up).normalized;
                    var v=Vector3.Cross(n,u);
                    float Angle(Vector3 p)=>Mathf.Atan2(Vector3.Dot(p-c,v),Vector3.Dot(p-c,u));
                    for(int i=1;i<count;i++)
                    {
                        var p=cut[i];float a=Angle(p);int j=i;
                        while(j>0 && Angle(cut[j-1])>a){cut[j]=cut[j-1];j--;}
                        cut[j]=p;
                    }
                    // Meniscus band shares the cut plane so no additional volume is credited.
                    var inner=face;
                    for(int j=0;j<count;j++)inner[j]=Vector3.Lerp(cut[j],c,.058f);
                    var top=Color.Lerp(dye,Color.white,.27f);
                    Polygon(inner,count,n,top);
                    for(int j=0;j<count;j++){
                        int k=(j+1)%count;
                        clipped[0]=cut[j];clipped[1]=cut[k];clipped[2]=inner[k];clipped[3]=inner[j];
                        Polygon(clipped,4,(n+.38f*(c-cut[j]).normalized).normalized,Color.Lerp(top,Color.white,.36f));
                    }
                }
                mesh.Clear();mesh.SetVertices(verts);mesh.SetNormals(normals);
                mesh.SetColors(colors);mesh.SetTriangles(indices,0);
            }
            static float Segment(float x)
            {
                x=Mathf.Clamp(x,-1,1);
                return .5f+(Mathf.Asin(x)+x*Mathf.Sqrt(1-x*x))/Mathf.PI;
            }
            static float Integral(float x)
            {
                if(x<=-1)return 0;
                if(x>=1)return x;
                return x*Segment(x)+2*Mathf.Pow(1-x*x,1.5f)/(3*Mathf.PI);
            }
            void Clip(int size,Vector3 axis)
            {
                int len=0;
                for(int i=0;i<size;i++)
                {
                    Vector3 a=face[i],b=face[(i+1)%size];
                    float x=Vector3.Dot(a,normal)-plane,y=Vector3.Dot(b,normal)-plane;
                    if(x<=0)clipped[len++]=a;
                    if((x<=0)==(y<=0))continue;
                    Vector3 p=a+(b-a)*(x/(x-y));
                    clipped[len++]=p;
                    bool unique=true;
                    for(int j=0;j<count;j++)if((cut[j]-p).sqrMagnitude<1e-12f){unique=false;break;}
                    if(unique && count<cut.Length)cut[count++]=p;
                }
                if(len>=3)Polygon(clipped,len,axis,dye);
            }
            void Polygon(Vector3[] points,int len,Vector3 axis,Color color)
            {
                int start=verts.Count;
                axis.y*=remain;axis.Normalize();
                for(int j=0;j<len;j++)
                {
                    var p=points[j];p.y/=remain;
                    verts.Add(p);normals.Add(axis);colors.Add(color);
                    if(j<2)continue;
                    indices.Add(start);indices.Add(start+j-1);indices.Add(start+j);
                }
            }
        }
    }
}
