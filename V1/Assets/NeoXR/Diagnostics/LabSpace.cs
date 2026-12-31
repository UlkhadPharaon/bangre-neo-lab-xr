using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace NeoXR.Diagnostics
{
    public sealed partial class LabSpace
    {
        readonly ARPlaneManager planes;
        readonly ARAnchorManager anchors;
        readonly AROcclusionManager depth;
        readonly ARCameraManager camera;
        Texture depthMap;
        Matrix4x4 transform;
        float mappedAt=-10;
        bool room;
        int depthFrames;
        public void Configure(bool mr)
        {
            room=mr;
            // Plane detection remains off for the head-relative lesson table.
            depth.enabled=mr && Mask;
            camera.requestedLightEstimation=mr ? LightEstimation.AmbientIntensity|LightEstimation.AmbientColor : LightEstimation.None;
            planes.requestedDetectionMode=mr || Placed ? PlaneDetectionMode.Horizontal|PlaneDetectionMode.Vertical : PlaneDetectionMode.None;
            depth.requestedEnvironmentDepthMode=mr && Mask ? EnvironmentDepthMode.Fastest : EnvironmentDepthMode.Disabled;
            depth.environmentDepthTemporalSmoothingRequested=mr && Mask;
            depthMap=null;
            lastDepth=mappedAt=cameraAt=-10; timestamp=denseStamp=0;
            Available=false;
            Layers.Reset();
        }
        public void ToggleMask()
        {
            Mask=!Mask;
            Configure(room);
        }
        readonly GameObject shadow;
        readonly Material ink;
        readonly LabLight light=new();
        ARAnchor anchor;
        ARPlane support;
        public bool Placed {get;private set;}
        public bool Ready => anchor && anchor.trackingState==TrackingState.Tracking;
        public bool Mask=true;
        public bool DebugDepth;
        public bool Ground=true;
        public bool Available {get;private set;}
        public int Count => planes.isActiveAndEnabled ? planes.trackables.count : 0;
        public string Report {get;private set;}="";
        float lastDepth=-10, next;
        long timestamp,denseStamp;
        float cameraAt=-10;
        int staleDense;
        internal static bool Timely(long cameraNs,long depthNs,float cameraAge,float depthAge) =>
            cameraNs>0 && cameraAge<.12f && depthAge<.095f &&
            (depthNs<=0 || (cameraNs-depthNs>=-50000000L && cameraNs-depthNs<=120000000L));
        internal LiveOcclusion Layers {get;}

        public LabSpace(ARCameraManager camera)
        {
            var root=camera.transform.root.gameObject;
            planes=root.AddComponent<ARPlaneManager>();
            planes.requestedDetectionMode=PlaneDetectionMode.Horizontal|PlaneDetectionMode.Vertical;
            anchors=root.AddComponent<ARAnchorManager>();
            depth=camera.gameObject.AddComponent<AROcclusionManager>();
            depth.requestedEnvironmentDepthMode=EnvironmentDepthMode.Fastest;
            depth.environmentDepthTemporalSmoothingRequested=true;
            depth.requestedOcclusionPreferenceMode=OcclusionPreferenceMode.NoOcclusion;
            depth.frameReceived+=OnDepth;
            this.camera=camera;
            camera.requestedBackgroundRenderingMode=CameraBackgroundRenderingMode.BeforeOpaques;
            Layers=new LiveOcclusion(camera,depth);
            planes.enabled=anchors.enabled=depth.enabled=false;
            Configure(false);
            camera.frameReceived+=Frame;
            shadow=GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadow.name="Contact shadow";
            Object.Destroy(shadow.GetComponent<Collider>());
            ink=new Material(Resources.Load<Shader>("Footprint"));
            shadow.GetComponent<Renderer>().sharedMaterial=ink;
            if(shadow) shadow.SetActive(false);
        }
        void Frame(ARCameraFrameEventArgs args)
        {
            long stamp=args.timestampNs??0;
            if(stamp<timestamp) { Layers.Reset(); lastDepth=mappedAt=-10; }
            if(stamp!=timestamp) cameraAt=Time.realtimeSinceStartup;
            timestamp=stamp;
            if(!room) return;
            if(args.displayMatrix is {} m)
            {
                transform=m;
                mappedAt=Time.realtimeSinceStartup;
            }
            light.Observe(args.lightEstimation);
        }
        static readonly int EnvironmentId=Shader.PropertyToID("_EnvironmentDepth");
        void OnDepth(AROcclusionFrameEventArgs args)
        {
            if(!room || !Mask) return;
            for(int i=0;i<args.externalTextures.Count;i++)
            {
                var t=args.externalTextures[i];
                if(t.propertyId!=EnvironmentId || !t.texture) continue;
                depthMap=t.texture;
                denseStamp=args.TryGetTimestamp(out var stamp)?stamp:0;
                lastDepth=Time.realtimeSinceStartup;
                depthFrames++;
                Shader.SetGlobalVector("_Grid",new Vector4(depthMap.width,depthMap.height,1f/depthMap.width,1f/depthMap.height));
            }
        }
        // Query only the latest validated raw cells. Unknown space has no invented surface.
        public bool TryObservedPoint(Vector2 viewport,out Vector3 world,out float confidence)
        {
            Vector2 uv=new(viewport.x*transform.m00+viewport.y*transform.m10+transform.m20,
                           viewport.x*transform.m01+viewport.y*transform.m11+transform.m21);
            return Layers.TryPoint(uv,out world,out confidence);
        }
        public void Clear()
        {
            placementToken++; waiting=false; fall=default;
            if(anchor) Object.Destroy(anchor.gameObject);
            anchor=null; Placed=false; support=null;
            if(shadow) shadow.SetActive(false);
        }
        public void Dispose()
        {
            Shader.SetGlobalFloat("_LabMask",0);
            camera.frameReceived-=Frame; depth.frameReceived-=OnDepth;
            Clear();
            Layers.Dispose();
            Object.Destroy(ink);
            if(shadow) Object.Destroy(shadow);
        }
        public void Render(bool live,bool spatial,Transform model,Quaternion rotation,float height,bool economy,HandBench hands,Pose head,bool warm)
        {
            float now=Time.realtimeSinceStartup;
            Available=live && room && Mask && depth.isActiveAndEnabled && depthMap &&
                now-mappedAt<.12f && Timely(timestamp,denseStamp,now-cameraAt,now-lastDepth);
            if(live && Mask && depthMap && !Available) staleDense++;
            // Upload before the environment pass and both virtual eye renders.
            bool mapped=now-mappedAt<.12f && now-cameraAt<.12f;
            if(live)Layers.Update(room && Mask,mapped,economy,warm,now,hands,head,timestamp,Available);
            bool any=HasMask;
            Shader.SetGlobalFloat("_LabMask",any ? (DebugDepth?2:1):0);
            if(Available) Shader.SetGlobalTexture("_LabDepth",depthMap);
            if(mapped) Shader.SetGlobalMatrix("_LabDisplay",transform);
            light.Apply(live);
            bool locked=Placed && spatial && Ready;
            shadow.SetActive(locked && live && Ground && fall.gap<.03f);
            if(locked)
            {
                var t=anchor.transform;
                var n=t.up;
                model.SetPositionAndRotation(t.position+n*height+Vector3.up*fall.Step(Time.unscaledDeltaTime),rotation);
                if(shadow.activeSelf)
                {
                    var drift=Vector3.ProjectOnPlane(-light.Direction,n)*height*.18f;
                    shadow.transform.SetPositionAndRotation(t.position+n*.005f+drift,t.rotation*Quaternion.Euler(90,0,0));
                    shadow.transform.localScale=Vector3.one*height*2.5f;
                }
            }
            if(now<next) return;
            next=now+(economy?2:1);
            string center=TryObservedPoint(new Vector2(.5f,.5f),out var world,out float confidence)
                ? $"{Vector3.Distance(camera.transform.position,world):F2}m {confidence:P0}" : "unknown";
            Report=$"Planes {Count}   {(Ready?"anchor":Placed?"lost":"free")}   {(support?support.alignment.ToString():"")}   Depth {(!Mask?"off":Available?"GPU":live?"no data":"idle")} frames={depthFrames} stale={staleDense} mode={depth.currentEnvironmentDepthMode}\n"+
                $"{Layers.Info}   light {light.Status}   shadow {shadow.activeSelf}\nCenter {center}   Camera ns {timestamp}   smooth {depth.environmentDepthTemporalSmoothingEnabled}";
        }
        public Vector3 Normal=>Ready?anchor.transform.up:Vector3.up;
    }

    public sealed class LabLight
    {
        static readonly Vector3 Default=new Vector3(-.41f,.71f,-.57f).normalized;
        Vector3 direction=Default;
        Color tint=Color.white,ambient=Color.white;
        float time=-10;
        int updates;
        bool hdr;
        public Vector3 Direction=>Time.realtimeSinceStartup-time<1?direction:Default;
        public string Status=>Time.realtimeSinceStartup-time<1?(hdr?"HDR ":"ambient ")+updates:"fixed";
        public void Observe(ARLightEstimationData data)
        {
            hdr=data.mainLightDirection.HasValue;
            if(!hdr && !data.averageBrightness.HasValue && !data.ambientSphericalHarmonics.HasValue) return;
            float now=Time.realtimeSinceStartup;
            if(now-time<.08f) return;
            float a=1-Mathf.Exp(-(now-time)*6);
            time=now; updates++;
            Vector3 target=hdr?-data.mainLightDirection.Value:Default;
            if(target.sqrMagnitude>.1f) direction=Vector3.Slerp(direction,target.normalized,a);
            Color c=data.mainLightColor??data.colorCorrection??Color.white;
            float power=Mathf.Clamp(data.averageMainLightBrightness??data.averageBrightness??1,.35f,1.6f);
            tint=Color.Lerp(tint,c*(power/Mathf.Max(.01f,c.maxColorComponent)),a);
            if(data.ambientSphericalHarmonics is {} sh)
                c=new Color(Mathf.Clamp(sh[0,0],.35f,1.6f),Mathf.Clamp(sh[1,0],.35f,1.6f),Mathf.Clamp(sh[2,0],.35f,1.6f));
            else c=tint;
            ambient=Color.Lerp(ambient,c,a);
        }
        public void Apply(bool live)
        {
            bool fresh=live && Time.realtimeSinceStartup-time<1;
            Shader.SetGlobalVector("_LabSun",fresh?direction:Default);
            Shader.SetGlobalColor("_LabTint",fresh?tint:Color.white);
            Shader.SetGlobalColor("_LabSky",fresh?ambient:Color.white);
        }
    }
}
