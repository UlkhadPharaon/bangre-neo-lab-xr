using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace NeoXR.Diagnostics
{
    [BurstCompile]
    internal struct ZipPixels:IJob
    {
        [ReadOnly] public NativeArray<byte> y,u,v;
        public int width,height,yr,ur,vr,ys,us,vs;
        public NativeArray<float> rgb;
        public NativeArray<byte> gray;
        public bool color;
        public void Execute()
        {
            for(int j=0;j<48;j++)
            for(int i=0;i<64;i++)
                gray[j*64+i]=y[(2*j+1)*height/96*yr+(2*i+1)*width/128*ys];
            if(!color)return;
            for(int j=0;j<256;j++)
            for(int i=0;i<256;i++)
            {
                int a=(2*i+1)*width/512,b=(2*j+1)*height/512,k=j*256+i;
                float l=(y[b*yr+a*ys]-16)*1.16438f;
                float cb=u[b/2*ur+a/2*us]-128,cr=v[b/2*vr+a/2*vs]-128;
                rgb[k]=Mathf.Clamp01((l+1.596f*cr)/255);
                rgb[65536+k]=Mathf.Clamp01((l-.392f*cb-.813f*cr)/255);
                rgb[131072+k]=Mathf.Clamp01((l+2.017f*cb)/255);
            }
        }
    }

    // Backward block optical flow around the expected camera motion. Unknown matches
    // never produce a depth. A relative prediction alone cannot establish metres.
    [BurstCompile]
    internal struct ResidualFlow:IJob
    {
        [ReadOnly] public NativeArray<byte> oldGray,gray;
        [ReadOnly] public NativeArray<float> metres;
        public NativeArray<Color32> result;
        public FieldCamera before,now;
        public NativeArray<int> counts;
        public NativeArray<byte> hold;
        public void Execute()
        {
            int moving=0,valid=0;
            var inv=Quaternion.Inverse(before.pose.rotation);
            var rot=inv*now.pose.rotation;
            var translation=inv*(now.pose.position-before.pose.position);
            for(int i=0;i<3072;i++)
            {
                result[i]=default;
                int x=i%64,y=i/64;
                if(x<2 || x>=62 || y<2 || y>=46)continue;
                var ray=(new Vector2((x+.5f)/64,(y+.5f)/48)-now.center)/now.focal;
                var r=rot*new Vector3(ray.x,-ray.y,1);
                float z=metres[i]>.2f?metres[i]:1.5f;
                Vector2 uv=before.Image(r*z+translation);
                int cx=(int)(uv.x*64),cy=(int)(uv.y*48);
                int best=9999,second=9999,id=-1;
                for(int dy=-4;dy<=4;dy++)
                for(int dx=-5;dx<=5;dx++)
                {
                    int a=cx+dx,b=cy+dy;
                    if(a<1 || a>=63 || b<1 || b>=47)continue;
                    int j=b*64+a;
                    int sad=2*(Mathf.Abs(dx)+Mathf.Abs(dy));
                    for(int row=-64;row<=64;row+=64)
                    for(int k=row-1;k<=row+1;k++) sad+=Mathf.Abs(gray[i+k]-oldGray[j+k]);
                    if(sad<best){second=best;best=sad;id=j;}
                    else if(sad<second)second=sad;
                }
                if(id<0 || best>155 || second-best<10 || metres[id]<=0 || r.z<.5f)continue;
                float depth=(metres[id]-translation.z)/r.z;
                if(!(depth>.2f && depth<6))continue;
                var expected=before.Image(r*depth+translation);
                float ex=id%64+.5f-expected.x*64,ey=id/64+.5f-expected.y*48;
                bool dynamic=ex*ex+ey*ey>2.25f;
                if(hold.IsCreated)
                {
                    // Carry short motion evidence across a pause at the end of a gesture.
                    hold[i]=dynamic?(byte)5:(byte)Mathf.Max(0,hold[i]-1);
                    dynamic=hold[i]>0;
                }
                if(dynamic)moving++;
                valid++;
                int mm=Mathf.RoundToInt(depth*1000);
                result[i]=new Color32((byte)(mm&255),(byte)(mm>>8),dynamic?(byte)255:(byte)0,255);
            }
            counts[0]=valid;counts[1]=moving;
        }
    }

    internal sealed class HybridDepth:IDisposable
    {
        [DllImport("neohand")] static extern IntPtr zip_open(byte[] model,int n);
        [DllImport("neohand")] static extern int zip_run(IntPtr model,[In]float[] input,[Out]float[] output);
        [DllImport("neohand")] static extern void neo_close(IntPtr model);
        const int N=3072;
        NativeArray<byte> hold=new(N,Allocator.Persistent),gray=new(N,Allocator.Persistent),prior=new(N,Allocator.Persistent);
        NativeArray<float> rgb=new(196608,Allocator.Persistent),metres=new(N,Allocator.Persistent);
        NativeArray<Color32> pixels=new(N,Allocator.Persistent);
        NativeArray<int> counts=new(2,Allocator.Persistent);
        readonly Texture2D map=LiveOcclusion.Map(64,48,TextureFormat.RGBA32);
        readonly float[] input=new float[196608],output=new float[65536],prediction=new float[N],reference=new float[N];
        readonly byte[] snapshot=new byte[N];
        IntPtr handle;
        Task<bool> work;
        FieldCamera pending,source;
        float submitted,next,validAt=-10,lastFlow,latency,until;
        int epoch,token,runs,accepted;
        double previous;
        bool failed;
        internal string Info=>$"Zip {accepted}/{runs} {latency:F0}ms flow {counts[0]}/{counts[1]} {(failed?"failed":"")}";
        internal static bool Fit(float[] d,float[] z,out float a,out float b)
        {
            a=b=0;
            for(int pass=0;pass<3;pass++)
            {
                double x=0,y=0,xx=0,xy=0;int n=0,quadrants=0;
                for(int i=0;i<N;i++)
                {
                    if(i%5==0 || !(z[i]>.25f && z[i]<6 && float.IsFinite(d[i])))continue;
                    double v=1.0/z[i],u=d[i];
                    if(pass>0 && Math.Abs((a*u+b)/v-1)>.26)continue;
                    quadrants|=1<<((i%64)/32+2*(i/1536));
                    n++;x+=u;y+=v;xx+=u*u;xy+=u*v;
                }
                double det=n*xx-x*x;
                if(n<100 || quadrants!=15 || det<1e-9*n*n)return false;
                a=(float)((n*xy-x*y)/det);b=(float)((y-a*x)/n);
                if(!(a>0 && float.IsFinite(b)))return false;
            }
            int total=0,good=0;
            for(int i=0;i<N;i+=5)if(z[i]>.25f && z[i]<6)
            {
                total++;
                if(Mathf.Abs((a*d[i]+b)*z[i]-1)<.2f)good++;
            }
            return total>=25 && good>=.68f*total;
        }
        public void Reset()
        {
            if(until>0)for(int i=0;i<N;i++)hold[i]=0;
            epoch++;validAt=-10;until=0;previous=0;
            Shader.SetGlobalFloat("_ZipOn",0);
        }
        public void Tick(ARCameraManager camera,AROcclusionManager depth,Pose pose,long ns,float time,bool limited)
        {
            Shader.SetGlobalFloat("_ZipOn",time<until?1:0);
#if UNITY_EDITOR
            if(!Application.isPlaying || Application.platform!=RuntimePlatform.Android)return;
#endif
            if(failed)return;
            if(work!=null && work.IsCompleted)
            {
                var done=work;work=null;
                if(done.IsFaulted || !done.Result){failed=true;Debug.LogWarning("[Zip] ORT failed "+done.Exception);return;}
                latency=(time-submitted)*1000;runs++;
                if(token==epoch && latency<360)
                {
                    for(int i=0;i<N;i++)prediction[i]=output[((2*(i/64)+1)*256/96)*256+(i%64)*4+2];
                    if(Fit(prediction,reference,out float a,out float b))
                    {
                        for(int i=0;i<N;i++)
                        {
                            float inv=a*prediction[i]+b;
                            metres[i]=inv>.167f && inv<5?1/inv:0;
                        }
                        prior.CopyFrom(snapshot);source=pending;validAt=submitted;accepted++;
                    }
                }
            }
            if(time-lastFlow<.044f || !camera.TryGetIntrinsics(out var k) || k.resolution.x<1 || k.resolution.y<1 ||
                k.focalLength.x<=0 || k.focalLength.y<=0 || !camera.TryAcquireLatestCpuImage(out var image))return;
            bool launch=work==null && time>=next;
            using(image)
            {
                if(image.format!=XRCpuImage.Format.AndroidYuv420_888 || image.planeCount!=3 || image.timestamp<=previous ||
                   Math.Abs(ns*1e-9-image.timestamp)>.065 || k.resolution!=new Vector2Int(image.width,image.height))return;
                previous=image.timestamp;lastFlow=time;
                var y=image.GetPlane(0);var u=image.GetPlane(1);var v=image.GetPlane(2);
                new ZipPixels{y=y.data,u=u.data,v=v.data,width=image.width,height=image.height,
                    yr=y.rowStride,ur=u.rowStride,vr=v.rowStride,ys=y.pixelStride,us=u.pixelStride,vs=v.pixelStride,
                    rgb=rgb,gray=gray,color=launch}.Run();
            }
            var view=new FieldCamera{pose=pose,focal=k.focalLength/(Vector2)k.resolution,center=k.principalPoint/(Vector2)k.resolution};
            if(time-validAt<.39f && !FieldCamera.Jump(source.pose,pose))
            {
                new ResidualFlow{hold=hold,oldGray=prior,gray=gray,metres=metres,result=pixels,before=source,now=view,counts=counts}.Run();
                map.SetPixelData(pixels,0);map.Apply(false,false);
                until=time+.085f;Shader.SetGlobalTexture("_ZipMap",map);Shader.SetGlobalFloat("_ZipOn",1);
            }
            if(!launch)return;
            next=time+(limited?.32f:.16f);
            if(!depth.TryAcquireEnvironmentDepthCpuImage(out var z))return;
            using(z)
            {
                if(z.format!=XRCpuImage.Format.DepthUint16 || Math.Abs(z.timestamp-previous)>.15)return;
                var plane=z.GetPlane(0);
                for(int i=0;i<N;i++)
                {
                    int p=(2*(i/64)+1)*z.height/96*plane.rowStride+(2*(i%64)+1)*z.width/128*plane.pixelStride;
                    reference[i]=(plane.data[p]+256*plane.data[p+1])*.001f;
                }
            }
            rgb.CopyTo(input);gray.CopyTo(snapshot);
            pending=view;submitted=time;token=epoch;
            byte[] weights=null;
            if(handle==IntPtr.Zero)
            {
                var asset=Resources.Load<TextAsset>("ZipDepth");
                if(!asset){failed=true;return;}
                weights=asset.bytes;Resources.UnloadAsset(asset);
            }
            work=Task.Run(()=>{
                if(weights!=null)handle=zip_open(weights,weights.Length);
                return handle!=IntPtr.Zero && zip_run(handle,input,output)==1;
            });
        }
        public void Dispose()
        {
            Reset();
            if(work!=null)work.ContinueWith(_=>{if(handle!=IntPtr.Zero)neo_close(handle);});
            else if(handle!=IntPtr.Zero)neo_close(handle);
            hold.Dispose();gray.Dispose();prior.Dispose();rgb.Dispose();metres.Dispose();pixels.Dispose();counts.Dispose();
            UnityEngine.Object.Destroy(map);
        }
    }
}
