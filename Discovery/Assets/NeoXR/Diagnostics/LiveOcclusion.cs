using Unity.Jobs;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace NeoXR.Diagnostics
{
    // Current view, not a persistent room mesh. All image buffers are reused.
    internal sealed class LiveOcclusion
    {
        const int W=128,H=96;
        internal readonly SpatialField Field=new();
        readonly byte[] reference=new byte[W*H],current=new byte[W*H],mask=new byte[W*H];
        readonly Texture2D rawTex=Map(SpatialField.W,SpatialField.H,TextureFormat.RGBA32);
        readonly Texture2D changeTex=Map(W,H,TextureFormat.R8);
        readonly PalmSilhouette hand=new(),second=new();
        readonly HybridDepth hybrid=new();
        bool secondOn;
        readonly ARCameraManager camera;
        readonly AROcclusionManager depth;
        double lastRaw,lastImage;
        float nextRaw,nextImage,changeUntil,pauseUntil,rateAt,rate,ageMs,lagMs,submitted;
        int attempts,pairs,duplicates,rejected,displayed,lastUpdates,misses;
        long attemptedNs;
        string rejection="none";
        int updates;
        bool learn,referenceSet;
        Pose baseline;
        FieldCamera calibration;
        public static Vector3 Unproject(Vector2 uv,float metres,Vector2 resolution,Vector2 focal,Vector2 principal,Pose pose)
        {
            Vector2 p=(uv*resolution-principal)/focal;
            return pose.position+pose.rotation*new Vector3(p.x,-p.y,1)*metres;
        }
        internal bool TryPoint(Vector2 uv,out Vector3 point,out float confidence)
        {
            point=default; confidence=0;
            return RawActive && Field.Point(uv,out point,out confidence);
        }
        public static bool Suspend(int status,float forecast)=>status>=1 || forecast>=.95f;
        public bool Learning=>learn;
        public bool ReferenceSet=>referenceSet;
        public bool RawActive {get;private set;}
        public bool HandActive {get;private set;}
        public bool ChangeActive {get;private set;}
        public float CostMs {get;private set;}
        public string Info=>hybrid.Info+"\n"+$"Raw {updates} ({Field.Good} px) stable={Field.Stable} change={Field.Changed} {rate:F1}Hz age={ageMs:F0}ms publish={lagMs:F1}ms CPU={CostMs:F2}ms\n"+
            $"tries={attempts} pairs={pairs} repeat={duplicates} missing={misses} rejected={rejected} last={rejection} uploads={displayed} hand={HandActive} view={ChangeActive}";
        public LiveOcclusion(ARCameraManager camera,AROcclusionManager depth)
        {
            this.camera=camera; this.depth=depth;
        }
        internal static Texture2D Map(int w,int h,TextureFormat format)=>new(w,h,format,false,true)
            {filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        public void Reset()
        {
            hybrid.Reset(); Shader.SetGlobalFloat("_Palm2Z",0);
            nextRaw=0; lastRaw=0; attemptedNs=0; Field.Reset();
            RawActive=HandActive=ChangeActive=false;
            Forget();
            Shader.SetGlobalVector("_LabLayers",Vector4.zero);
        }
        public void Forget()
        {
            learn=referenceSet=ChangeActive=false;
            changeUntil=nextImage=0; lastImage=0;
        }
        public void ToggleView()
        {
            bool enable=!learn;
            Forget();
            learn=enable;
        }
        public void Dispose()
        {
            Reset();
            Field.Dispose(); Object.Destroy(rawTex); Object.Destroy(changeTex); hand.Dispose(); second.Dispose(); hybrid.Dispose();
        }
        public static bool SameView(Pose a,Pose b)=>(a.position-b.position).sqrMagnitude<.000625f &&
            Quaternion.Angle(a.rotation,b.rotation)<1.5f;

        public void Update(bool live,bool mapped,bool limited,bool warm,float now,HandBench hands,Pose pose,long cameraNs,bool dense)
        {
            if(!live) { Reset(); return; }
            if(referenceSet && !SameView(pose,baseline)) Forget();
            if(warm && learn) Forget();
            double start=Time.realtimeSinceStartupAsDouble;
            if(Field.Poll()) { updates++; lagMs=(now-submitted)*1000; }
            calibration.pose=pose;
            if(now>=rateAt+2) { rate=(updates-lastUpdates)/(now-rateAt); lastUpdates=updates; rateAt=now; }
            bool work=false;
            if(mapped && !warm && now>=pauseUntil)
            {
                if(!Field.Busy && attemptedNs!=cameraNs && now>=nextRaw && depth.isActiveAndEnabled && depth.currentEnvironmentDepthMode!=EnvironmentDepthMode.Disabled)
                {
                    attemptedNs=cameraNs;
                    nextRaw=now+(limited ? .128f : hands ? .080f : .058f);
                    ReadRaw(now,cameraNs);
                    work=true;
                }
                else if(learn && now>=nextImage)
                {
                    nextImage=now+.065f;
                    ReadView(now,pose);
                    work=true;
                }
            }
            RawActive=mapped && !warm && Field.Present(calibration,now);
            if(RawActive)
            {
                rawTex.SetPixelData(Field.Pixels,0); rawTex.Apply(false,false);
                displayed++;
            }
            if(work || RawActive)
            {
                CostMs=(float)((Time.realtimeSinceStartupAsDouble-start)*1000);
                if(CostMs>6) pauseUntil=now+1;
            }

            ChangeActive=mapped && learn && now<changeUntil;
            if(mapped && dense && !warm)hybrid.Tick(camera,depth,pose,cameraNs,now,limited || hands!=null);
            else hybrid.Reset();
            bool primary=hand.Update(hands,pose,cameraNs);
            var peer=hands?hands.Peer:null;
            secondOn=second.Update(peer,pose,cameraNs,"_Palm2");
            Shader.SetGlobalFloat("_Palm2Z",secondOn?peer.EstimatedZ:0);
            HandActive=primary || secondOn;
            if(RawActive) Shader.SetGlobalTexture("_LabFresh",rawTex);
            if(ChangeActive) Shader.SetGlobalTexture("_LabChange",changeTex);
            Shader.SetGlobalVector("_LabLayers",new Vector4(RawActive?1:0,primary?hands.EstimatedZ:0,ChangeActive?1:0,dense?0:1));
        }

        // 16-bit axial millimetres and confidence are sampled as a pair. Old reprojections
        // never renew the lifetime. Reject isolated returns at depth discontinuities.
        void ReadRaw(float now,long cameraNs)
        {
            attempts++;
            if(!depth.TryAcquireRawEnvironmentDepthCpuImage(out var z)) { misses++; rejection="noZ"; return; }
            using(z)
            {
                if(z.timestamp==lastRaw) { duplicates++; return; }
                if(!depth.TryAcquireEnvironmentDepthConfidenceCpuImage(out var c)) { misses++; rejection="noC"; return; }
                using(c)
                {
                    pairs++;
                    if(z.format!=XRCpuImage.Format.DepthUint16 || c.format!=XRCpuImage.Format.OneComponent8 ||
                        z.width!=c.width || z.height!=c.height) { Reject("format"); return; }
                    if(!PerceptionMath.NewPair(z.timestamp,c.timestamp,lastRaw)) { Reject("pair"); return; }
                    double age=cameraNs*1e-9-z.timestamp;
                    if(cameraNs<=0 || age<-.05 || age>.18) { Reject("clock"); return; }
                    if(!camera.TryGetIntrinsics(out var k) || k.resolution.x<=0 || k.resolution.y<=0 ||
                       !(k.focalLength.x>0 && k.focalLength.y>0)) { Reject("intrinsics"); return; }
                    var dp=z.GetPlane(0); var cp=c.GetPlane(0);
                    var sampler=new SampleDepth{depth=dp.data,confidence=cp.data,output=Field.Input,
                        width=z.width,height=z.height,zRow=dp.rowStride,zStep=dp.pixelStride,cRow=cp.rowStride,cStep=cp.pixelStride};
                    if(!sampler.Valid) { Reject("stride"); return; }
                    sampler.Run();
                    calibration.focal=k.focalLength/(Vector2)k.resolution;
                    calibration.center=k.principalPoint/(Vector2)k.resolution;
                    lastRaw=z.timestamp; submitted=now; ageMs=(float)(age*1000);
                    Field.Submit(calibration,now-Mathf.Max(0,(float)age));
                }
            }
        }
        void Reject(string reason) { rejection=reason; rejected++; }

        // Explicit fixed-view silhouette aid. Luminance change is never converted to metres.
        void ReadView(float now,Pose pose)
        {
            if(!camera.TryAcquireLatestCpuImage(out var image)) return;
            using(image)
            {
                if(image.format!=XRCpuImage.Format.AndroidYuv420_888 || image.timestamp<=lastImage) return;
                lastImage=image.timestamp;
                var plane=image.GetPlane(0);
                for(int y=0;y<H;y++)
                {
                    int row=(2*y+1)*image.height/(2*H)*plane.rowStride;
                    for(int x=0;x<W;x++) current[y*W+x]=plane.data[row+(2*x+1)*image.width/(2*W)*plane.pixelStride];
                }
            }
            if(!referenceSet)
            {
                current.CopyTo(reference,0);
                baseline=pose; referenceSet=true;
                return;
            }
            changeUntil=0;
            if(!Difference(reference,current,mask,W,H)) return;
            changeTex.SetPixelData(mask,0); changeTex.Apply(false,false);
            changeUntil=now+.145f;
        }
        internal static bool Difference(byte[] before,byte[] after,byte[] output,int w,int h)
        {
            System.Array.Clear(output,0,output.Length);
            int changed=0;
            for(int i=0;i<before.Length;i++) if(Mathf.Abs(after[i]-before[i])>36) changed++;
            if(changed>before.Length*.45f || changed<6) return false;
            int kept=0;
            for(int y=1;y<h-1;y++)
            for(int x=1;x<w-1;x++)
            {
                int i=y*w+x;
                if(Mathf.Abs(after[i]-before[i])<=36) continue;
                int n=0;
                for(int k=-w;k<=w;k+=w)
                for(int j=-1;j<=1;j++) if(Mathf.Abs(after[i+k+j]-before[i+k+j])>30) n++;
                if(n>=6) { output[i]=255; kept++; }
            }
            return kept>=4;
        }
    }
}
