using UnityEngine;
namespace NeoXR.Diagnostics
{
    public sealed partial class LabSpecimen
    {
        const int Brass=0xDBA569, Wood=0x82462C, Dark=0x202D38, Jade=0x25CCBE, Ivory=0xEFD9AD,
            Cyan=0x8DFFF0, Glass=0x266677, Violet=0xB387F5, Red=0xE45258, Gold=0xFFBD46, Blue=0x57C9FF;
        static Vector3 V(float x,float y,float z=0)=>new(x,y,z);
        static Vector3 RingPoint(float a,float r,float y)=>V(Mathf.Sin(a)*r,y,Mathf.Cos(a)*r);
        static Color Pigment(int rgb)
        {
            Color c=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            return QualitySettings.activeColorSpace==ColorSpace.Linear?c.linear:c;
        }
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int rgb)
        {
            int i=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            var n=Vector3.Cross(b-a,c-a).normalized;
            var col=Pigment(rgb);
            for(int j=0;j<4;j++){normals.Add(n);colors.Add(col);}
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);
            indices.Add(i);indices.Add(i+2);indices.Add(i+3);
        }
        void Box(Vector3 center,Vector3 size,int color,Quaternion? rot=null)
        {
            var r=rot??Quaternion.identity;
            var x=r*Vector3.right*size.x*.5f;var y=r*Vector3.up*size.y*.5f;var z=r*Vector3.forward*size.z*.5f;
            void Side(Vector3 p,Vector3 u,Vector3 v)=>Face(center+p-u-v,center+p+u-v,center+p+u+v,center+p-u+v,color);
            Side(x,y,z);Side(-x,z,y);Side(y,z,x);Side(-y,x,z);Side(z,x,y);Side(-z,y,x);
        }
        void Rod(Vector3 a,Vector3 b,float radius,int rgb,int sides=10,float taper=1)
        {
            var y=(b-a).normalized;
            var r=Quaternion.FromToRotation(Vector3.up,y);
            Vector3 prev=r*Vector3.forward*radius;
            for(int i=1;i<=sides;i++)
            {
                Vector3 p=r*RingPoint(2*Mathf.PI*i/sides,radius,0);
                Face(a+prev,a+p,b+p*taper,b+prev*taper,rgb);
                Face(b,b+prev*taper,b+p*taper,b,rgb);
                Face(a,a+p,a+prev,a,rgb);prev=p;
            }
        }
        void Hoop(Vector3 p,float rad,float thick,int col,int count=40,bool vertical=false)
        {
            Vector3 At(float angle)=>vertical?V(Mathf.Cos(angle)*rad,Mathf.Sin(angle)*rad):RingPoint(angle,rad,0);
            for(int i=0;i<count;i++)
            {
                var a=At(i*2*Mathf.PI/count);var b=At((i+1)*2*Mathf.PI/count);
                Box(p+(a+b)*.5f,V(thick,thick,(a-b).magnitude+thick*.18f),col,Quaternion.FromToRotation(Vector3.forward,b-a));
            }
        }
    }
}
