using UnityEngine;

namespace NeoXR.Diagnostics
{
    // A sample is unprojected at capture time, never at inference completion.
    internal sealed class WorldGrip
    {
        Vector3 previous,gripOffset;
        double lastTime;
        public static Vector3 Unproject(Vector2 uv,float z,Matrix4x4 projection,Pose camera)
        {
            var ray=new Vector3((2*uv.x-1+projection.m02)/projection.m00,
                (2*uv.y-1+projection.m12)/projection.m11,1);
            return camera.position+camera.rotation*(ray*z);
        }
        public void Begin(Vector3 point,Vector3 center,double stamp)
        {
            lastTime=stamp;previous=point;gripOffset=center-point;
        }
        public bool Update(Vector3 point,double timestamp,out Vector3 center)
        {
            center=previous+gripOffset;
            double dt=timestamp-lastTime;
            if(dt==0)return true;
            float delta=Vector3.Distance(point,previous);
            if(dt<0 || dt>.27 || !float.IsFinite(delta) || delta>.07f+2.8f*dt)return false;
            float response=Mathf.Lerp(12,39,Mathf.InverseLerp(.004f,.07f,delta));
            previous=Vector3.Lerp(previous,point,1-Mathf.Exp(-response*(float)dt));
            lastTime=timestamp;center=previous+gripOffset;
            return true;
        }
    }
}
