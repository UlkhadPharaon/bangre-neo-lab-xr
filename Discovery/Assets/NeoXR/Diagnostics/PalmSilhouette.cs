using UnityEngine;

namespace NeoXR.Diagnostics
{
    // Screen-space proxy, never a source of world coordinates or collision geometry.
    internal sealed class PalmSilhouette
    {
        const int W=192,H=108;
        readonly Texture2D texture=LiveOcclusion.Map(W,H,TextureFormat.R8);
        readonly byte[] pixels=new byte[W*H];
        readonly Vector2[] points=new Vector2[21];
        int sample=-1;
        public void Dispose()=>Object.Destroy(texture);
        public static bool Eligible(float confidence,float error,float z,double age)=>
            confidence>=.8f && error>=0 && error<=12 && z>.12f && z<1.1f && age>=0 && age<.18;
        public bool Update(HandBench hands,Pose current,long stamp,string property="_LabPalm")
        {
            if(!hands || !hands.GestureReady || !Eligible(hands.Confidence,hands.FitPixels,hands.EstimatedZ,
                Time.realtimeSinceStartupAsDouble-hands.CapturedAt)) return false;
            // Never drag a cached hand across a large head motion or a tracking epoch.
            if(!hands.CapturePose.HasValue || stamp<=0 || hands.CameraStamp<=0 ||
               stamp-hands.CameraStamp>180000000L || stamp-hands.CameraStamp< -50000000L) return false;
            var captured=hands.CapturePose.Value;
            if((captured.position-current.position).sqrMagnitude>.0036f ||
                Quaternion.Angle(captured.rotation,current.rotation)>7) return false;
            if(sample!=hands.Sample)
            {
                for(int i=0;i<points.Length;i++) points[i]=Vector2.Scale(hands.Landmarks[i],new Vector2(W,H));
                float width=Vector2.Distance(points[5],points[17]);
                if(width<5 || width>100) return false;
                System.Array.Clear(pixels,0,pixels.Length);
                // Fill a tapered palm and the chains from MCP to fingertip.
                for(int i=5;i<=17;i+=4) Stroke(points[0],points[i],width*.17f);
                Stroke(points[5],points[17],width*.115f);
                Stroke(points[0],points[1],width*.115f);
                for(int i=1;i<21;i+=4)
                for(int j=0;j<3;j++) Stroke(points[i+j],points[i+j+1],Mathf.Max(1,width*(.105f-j*.014f)));
                texture.SetPixelData(pixels,0);
                texture.Apply(false,false);
                sample=hands.Sample;
            }
            Shader.SetGlobalTexture(property,texture);
            return true;
        }
        void Stroke(Vector2 a,Vector2 b,float radius)
        {
            int x0=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.x,b.x)-radius));
            int x1=Mathf.Min(W-1,Mathf.CeilToInt(Mathf.Max(a.x,b.x)+radius));
            int y0=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(a.y,b.y)-radius));
            int y1=Mathf.Min(H-1,Mathf.CeilToInt(Mathf.Max(a.y,b.y)+radius));
            var axis=b-a;
            float inv=1/Mathf.Max(.0001f,axis.sqrMagnitude);
            for(int y=y0;y<=y1;y++)
            for(int x=x0;x<=x1;x++)
            {
                var p=new Vector2(x+.5f,y+.5f)-a;
                var delta=p-axis*Mathf.Clamp01(Vector2.Dot(p,axis)*inv);
                if(delta.sqrMagnitude<=radius*radius) pixels[y*W+x]=255;
            }
        }
    }
}
