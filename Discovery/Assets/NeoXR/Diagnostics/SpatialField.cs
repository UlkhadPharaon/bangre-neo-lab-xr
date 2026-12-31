using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace NeoXR.Diagnostics
{
    // Image coordinates have a top-left origin. Poses are Unity camera-to-world in metres.
    internal struct FieldCamera
    {
        public Pose pose;
        public Vector2 focal, center; // normalized by CPU image dimensions
        public Vector3 World(Vector2 uv,float z)
        {
            var r=(uv-center)/focal;
            return pose.position+pose.rotation*new Vector3(r.x,-r.y,1)*z;
        }
        public Vector2 Image(Vector3 p) => center+new Vector2(p.x,-p.y)*focal/p.z;
        public static bool Jump(Pose a,Pose b) =>
            (a.position-b.position).sqrMagnitude>.35f*.35f || Quaternion.Angle(a.rotation,b.rotation)>40;
    }

    internal struct Return
    {
        public float z,weight;
        public int support;
    }

    // Bound the synchronous portion to sampling provider-owned bytes. No retained XRCpuImage.
    [BurstCompile]
    internal struct SampleDepth : IJob
    {
        [ReadOnly] public NativeArray<byte> depth, confidence;
        [WriteOnly] public NativeArray<Return> output;
        public int width,height,zRow,zStep,cRow,cStep;
        public bool Valid=>width>=3 && height>=3 && zStep>=2 && cStep>=1 &&
            zRow>=width*zStep && cRow>=width*cStep &&
            (long)(height-1)*zRow+(width-1)*zStep+1<depth.Length &&
            (long)(height-1)*cRow+(width-1)*cStep<confidence.Length;
        int Mm(int i)=>depth[i]+256*depth[i+1];
        bool Close(int i,int j,int z)=>confidence[j]>=128 && Mathf.Abs(Mm(i)-z)<Mathf.Max(45,z/22);
        public void Execute()
        {
            for(int y=0;y<SpatialField.H;y++)
            {
                int sy=Mathf.Clamp((2*y+1)*height/(2*SpatialField.H),1,height-2);
                for(int x=0;x<SpatialField.W;x++)
                {
                    int sx=Mathf.Clamp((2*x+1)*width/(2*SpatialField.W),1,width-2);
                    int i=sy*zRow+sx*zStep,j=sy*cRow+sx*cStep,z=Mm(i);
                    bool good=z>=150 && z<=8000 && confidence[j]>=160 &&
                        (Close(i+zStep,j+cStep,z) || Close(i-zStep,j-cStep,z) ||
                         Close(i+zRow,j+cRow,z) || Close(i-zRow,j-cRow,z));
                    output[y*SpatialField.W+x]=good?new Return{z=z*.001f,weight=confidence[j]/255f,support=1}:default;
                }
            }
        }
    }

    [BurstCompile]
    internal struct ProjectDepth : IJob
    {
        [ReadOnly] public NativeArray<Return> source;
        public NativeArray<Return> target;
        public FieldCamera from,to;
        public void Execute()
        {
            var inv=Quaternion.Inverse(to.pose.rotation);
            var rotation=inv*from.pose.rotation;
            var offset=inv*(from.pose.position-to.pose.position);
            for(int i=0;i<target.Length;i++) target[i]=default;
            for(int i=0;i<source.Length;i++)
            {
                var cell=source[i];
                if(cell.z<=0) continue;
                var d=(SpatialField.Uv(i)-from.center)/from.focal;
                var p=offset+rotation*new Vector3(d.x,-d.y,1)*cell.z;
                if(p.z<.15f || p.z>8) continue;
                int j=SpatialField.Index(to.Image(p));
                if(j<0 || (target[j].z>0 && target[j].z<=p.z)) continue;
                cell.z=p.z;
                target[j]=cell;
            }
        }
    }

    // Fuse only an independent confirmation of the same surface. Unknown or conflicting
    // samples clear history immediately. Never count a provider reprojection twice.
    [BurstCompile]
    internal struct FuseDepth : IJob
    {
        [ReadOnly] public NativeArray<Return> history;
        public NativeArray<Return> current;
        public NativeArray<int> counts;
        public bool reuse;
        public void Execute()
        {
            int good=0,stable=0,changed=0;
            for(int i=0;i<current.Length;i++)
            {
                var c=current[i];
                if(c.z<=0) continue;
                good++;
                if(!reuse || history[i].z<=0) continue;
                var h=history[i];
                if(Mathf.Abs(h.z-c.z)>Mathf.Max(.032f,c.z*.026f)) {changed++; continue;}
                c.z=Mathf.Lerp(c.z,h.z,Mathf.Min(.58f,h.weight/(h.weight+c.weight)));
                c.weight=Mathf.Min(2,h.weight*.6f+c.weight);
                c.support=Mathf.Min(h.support+1,8);
                current[i]=c;
                stable++;
            }
            counts[0]=good; counts[1]=stable; counts[2]=changed;
        }
    }

    [BurstCompile]
    internal struct EncodeDepth : IJob
    {
        [ReadOnly] public NativeArray<Return> source;
        [WriteOnly] public NativeArray<Color32> pixels;
        public bool stableOnly;
        public void Execute()
        {
            for(int i=0;i<source.Length;i++)
            {
                var c=source[i];
                int mm=Mathf.RoundToInt(c.z*1000);
                pixels[i]=mm==0 || (stableOnly && c.support<2) ? default :
                    new Color32((byte)(mm&255),(byte)(mm>>8),(byte)(Mathf.Min(1,c.weight)*255),255);
            }
        }
    }

    internal sealed class SpatialField : System.IDisposable
    {
        public const int W=96,H=72,N=W*H;
        public static Vector2 Uv(int i)=>new((i%W+.5f)/W,(i/W+.5f)/H);
        public static int Index(Vector2 uv)=>uv.x>=0 && uv.x<1 && uv.y>=0 && uv.y<1 ?
            (int)(uv.y*H)*W+(int)(uv.x*W) : -1;
        static NativeArray<T> Buffer<T>(int n=N) where T:struct => new(n,Allocator.Persistent);
        NativeArray<Return> front=Buffer<Return>(),next=Buffer<Return>(),history=Buffer<Return>(),view=Buffer<Return>();
        NativeArray<int> counts=Buffer<int>(3);
        internal NativeArray<Color32> Pixels=Buffer<Color32>();
        internal NativeArray<Return> Input=>next;
        public int Good {get;private set;}
        public int Stable {get;private set;}
        public int Changed {get;private set;}
        FieldCamera capture,current,pendingCamera;
        JobHandle handle;
        bool pending,abandon,valid;
        float measuredAt,pendingTime;
        public bool Busy=>pending;
        public void Reset() { valid=false; abandon=pending; }
        public void Submit(FieldCamera camera,float time)
        {
            if(pending) throw new System.InvalidOperationException("Depth slot busy");
            bool reuse=valid && time>measuredAt && time-measuredAt<.38f && !FieldCamera.Jump(capture.pose,camera.pose);
            JobHandle prior=default;
            if(reuse) prior=new ProjectDepth {source=front,target=history,from=capture,to=camera}.Schedule();
            handle=new FuseDepth {current=next,history=history,counts=counts,reuse=reuse}.Schedule(prior);
            JobHandle.ScheduleBatchedJobs();
            pending=true; abandon=false; pendingTime=time; pendingCamera=camera;
        }
        public bool Poll()
        {
            if(!pending || !handle.IsCompleted) return false;
            handle.Complete(); pending=false;
            if(abandon) return false;
            (front,next)=(next,front);
            capture=pendingCamera; measuredAt=pendingTime;
            Good=counts[0]; Stable=counts[1]; Changed=counts[2];
            valid=Good>0;
            return true;
        }
        public bool Present(FieldCamera camera,float now)
        {
            float age=now-measuredAt;
            if(!valid || age<-.05f || age>.22f || FieldCamera.Jump(capture.pose,camera.pose)) return false;
            current=camera;
            new ProjectDepth {source=front,target=view,from=capture,to=camera}.Run();
            new EncodeDepth {source=view,pixels=Pixels,stableOnly=age>.115f}.Run();
            return true;
        }
        public bool Point(Vector2 uv,out Vector3 p,out float weight)
        {
            int i=Index(uv);
            p=default; weight=0;
            if(!valid || i<0 || Pixels[i].a==0) return false;
            p=current.World(Uv(i),view[i].z);
            weight=Mathf.Min(1,view[i].weight);
            return true;
        }
        // Four-sided, finite surface element. Reject mixed-depth and grazing patches.
        public bool Patch(int i,out Vector3 center,out Vector3 normal)
        {
            center=normal=default;
            if(!valid || i<W || i>=N-W || i%W==0 || i%W==W-1 || front[i].support<2) return false;
            float z=front[i].z,limit=Mathf.Max(.05f,z*.05f);
            if(!Near(i+1,z,limit) || !Near(i-1,z,limit) || !Near(i+W,z,limit) || !Near(i-W,z,limit)) return false;
            center=Position(i);
            normal=Vector3.Cross(Position(i+1)-Position(i-1),Position(i+W)-Position(i-W)).normalized;
            return Vector3.Dot(normal,(capture.pose.position-center).normalized)>.18f;
        }
        Vector3 Position(int i)=>capture.World(Uv(i),front[i].z);
        bool Near(int i,float z,float limit)=>front[i].support>=2 && Mathf.Abs(front[i].z-z)<limit;
        public bool Floor(Vector3 origin,float maxDistance,float now,out Vector3 hit)
        {
            hit=default;
            if(!valid || now-measuredAt>.38f || Stable<5) return false;
            var local=Quaternion.Inverse(capture.pose.rotation)*(origin-capture.pose.position);
            float best=maxDistance;
            bool found=false;
            for(int i=W;i<N-W;i++)
            {
                var c=front[i];
                if(c.support<2 || Mathf.Abs(c.z-local.z)>best+.1f) continue;
                var p=Position(i);
                var d=origin-p;
                if(d.y<0 || d.y>best || d.x*d.x+d.z*d.z>.0025f) continue;
                if(!Patch(i,out _,out var n) || n.y<.78f) continue;
                float t=Vector3.Dot(n,d)/n.y;
                if(t<0 || t>best) continue;
                best=t; hit=origin-Vector3.up*t; found=true;
            }
            return found;
        }
        public void Dispose()
        {
            if(pending) handle.Complete();
            front.Dispose(); next.Dispose(); history.Dispose(); view.Dispose(); counts.Dispose(); Pixels.Dispose();
        }
    }
}
