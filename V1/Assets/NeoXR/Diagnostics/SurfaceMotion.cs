using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace NeoXR.Diagnostics
{
    internal struct Fall
    {
        public float gap,speed;
        public float Step(float dt)
        {
            dt=Mathf.Clamp(dt,0,.08f);
            gap=Mathf.Max(0,gap-speed*dt-4.905f*dt*dt);
            speed=gap>0?speed+9.81f*dt:0;
            return gap;
        }
    }

    public sealed partial class LabSpace
    {
        Fall fall;
        int placementToken;
        bool waiting;
        public bool Falling=>fall.gap>0 || waiting;
        public Quaternion Basis=>Ready?anchor.transform.rotation:Quaternion.identity;
        public bool HasMask=>Available || Layers.RawActive || Layers.HandActive || Layers.ChangeActive;

        // Test the actual convex ARPlane boundary in its local XZ coordinates, either winding.
        internal static bool Inside(NativeArray<Vector2> boundary,Vector2 point)
        {
            if(!boundary.IsCreated || boundary.Length<3) return false;
            bool pos=false,neg=false;
            var a=boundary[boundary.Length-1];
            for(int i=0;i<boundary.Length;i++)
            {
                var b=boundary[i]; var d=b-a; var q=point-a;
                float cross=d.x*q.y-d.y*q.x;
                pos|=cross>1e-6f; neg|=cross< -1e-6f;
                if(pos && neg) return false;
                a=b;
            }
            return pos || neg;
        }
        static bool Contact(Ray ray,ARPlane p,out float distance)
        {
            distance=0;
            if(!p || p.subsumedBy || p.trackingState!=TrackingState.Tracking ||
                p.alignment==PlaneAlignment.HorizontalDown || Vector3.Dot(p.normal,ray.direction)>-.08f) return false;
            if(!new Plane(p.normal,p.transform.position).Raycast(ray,out distance)) return false;
            var local=p.transform.InverseTransformPoint(ray.GetPoint(distance));
            return Inside(p.boundary,new Vector2(local.x,local.z));
        }
        public bool Surface(Ray ray,out ARPlane plane,out Pose pose)
        {
            plane=null; pose=Pose.identity;
            if(!planes.isActiveAndEnabled) return false;
            float best=5;
            foreach(var p in planes.trackables)
            {
                if(!Contact(ray,p,out float d) || d<.35f || d>=best) continue;
                best=d; plane=p; pose=new Pose(ray.GetPoint(d),p.transform.rotation);
            }
            return plane!=null;
        }
        public bool Place(Ray ray)
        {
            if(!anchors.isActiveAndEnabled || anchors.subsystem==null || !Surface(ray,out var p,out var pose)) return false;
            return Bind(anchors.AttachAnchor(p,pose),p,0);
        }
        bool Bind(ARAnchor candidate,ARPlane plane,float gap)
        {
            if(!candidate) return false;
            Clear();
            anchor=candidate; support=plane; Placed=true;
            fall=new Fall{gap=gap};
            Debug.Log($"[Lab] contact={(plane?"plane":"depth")} gap={gap:F3}");
            return true;
        }
        // Sweep the lowest model point along gravity. Select the nearest observed support
        // before releasing the original anchor. Lift an already resting model for a repeat drop.
        public bool Drop(Vector3 bottom,Quaternion rotation)
        {
            if(!anchors.isActiveAndEnabled || anchors.subsystem==null || Falling) return false;
            if(Placed && Ready && Normal.y>.98f) { fall=new Fall{gap=.32f}; return true; }
            Ray ray=new Ray(bottom+Vector3.up*.01f,Vector3.down);
            ARPlane target=null;
            float best=4;
            foreach(var p in planes.trackables)
            {
                if(p.normal.y<.98f || !Contact(ray,p,out float d) || d>=best) continue;
                target=p; best=d;
            }
            if(Layers.Field.Floor(ray.origin,best,Time.realtimeSinceStartup,out var hit) &&
                (!target || hit.y>ray.GetPoint(best).y+.045f))
            {
                waiting=true;
                AnchorPatch(new Pose(hit,rotation),Mathf.Max(0,bottom.y-hit.y),++placementToken);
                return true;
            }
            if(!target) return false;
            return Bind(anchors.AttachAnchor(target,new Pose(ray.GetPoint(best),rotation)),target,Mathf.Max(0,best-.01f));
        }
        async void AnchorPatch(Pose pose,float gap,int token)
        {
            try
            {
                var result=await anchors.TryAddAnchorAsync(pose);
                if(!result.status.IsSuccess()) { Debug.LogWarning("[Lab] depth anchor rejected"); return; }
                if(token!=placementToken) { if(result.value) Object.Destroy(result.value.gameObject); return; }
                Bind(result.value,null,gap);
            }
            catch(System.Exception e) { Debug.LogWarning("[Lab] depth anchor "+e.Message); }
            finally { if(token==placementToken) waiting=false; }
        }
    }
}
