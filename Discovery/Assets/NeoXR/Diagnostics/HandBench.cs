using System;
using BangreNeoLab.Hands;
using Unity.InferenceEngine;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace NeoXR.Diagnostics
{
    internal sealed class HandBackoff
    {
        double last=-10, resume, slowUntil;
        int strikes, pauses;
        public bool Waiting(double now) => now<resume;
        public bool Slow(double now) => now<slowUntil;
        public bool Stall(double now)
        {
            if(Waiting(now)) return false;
            if(now-last>5) strikes=0;
            if(now-last>20) pauses=0;
            last=now;
            if(++strikes<2) return false;
            strikes=0;
            resume=now+(++pauses==1 ? .85 : pauses==2 ? 2 : 5);
            slowUntil=resume+10;
            return true;
        }
    }

    // Presentation only. Limit independent joint motion relative to the palm.
    internal sealed class HandMotion
    {
        readonly Vector2[] pose=new Vector2[21], speed=new Vector2[21];
        double stamp=-1;
        float span;
        public void Reset() => stamp=-1;
        public void Observe(Vector2[] points,double time)
        {
            float dt=(float)(time-stamp);
            span=Mathf.Max(.025f,Mathf.Max((points[0]-points[9]).magnitude,(points[5]-points[17]).magnitude));
            Vector2 palm=((points[0]-pose[0])+(points[5]-pose[5])+(points[9]-pose[9])+(points[17]-pose[17]))*.25f;
            bool fresh=stamp<0 || dt<.012f || dt>.16f || palm.magnitude>span*.84f;
            for(int i=0;i<21;i++)
            {
                Vector2 delta=points[i]-pose[i];
                float change=delta.magnitude/span;
                if(fresh || change>.9f) { pose[i]=points[i]; speed[i]=default; continue; }
                float gain=Mathf.Lerp(.58f,1f,Mathf.InverseLerp(.01f,.09f,change));
                pose[i]+=delta*gain;
                Vector2 v=(palm+Vector2.ClampMagnitude(delta-palm,span*.14f)*.7f)/dt;
                if(change<.018f || Vector2.Dot(speed[i],v)<0) speed[i]=default;
                else speed[i]=Vector2.Lerp(speed[i],v,.72f);
            }
            stamp=time;
        }
        public void Draw(Vector2[] raw,Vector2[] result,double now)
        {
            float age=(float)(now-stamp);
            if(stamp<0 || age<0 || age>.16f) { raw.CopyTo(result,0); return; }
            float lead=Mathf.Min(.056f,age*.78f)*(1-Mathf.InverseLerp(.108f,.16f,age));
            for(int i=0;i<21;i++) result[i]=pose[i]+Vector2.ClampMagnitude(speed[i]*lead,span*.23f);
        }
    }

    // One frame in flight. Room mode shares the worker between two hands.
    [DefaultExecutionOrder(600)]
    public sealed class HandBench : MonoBehaviour
    {
        ARCameraManager cameraManager;
        ProviderBench provider;
        Transform target;
        Text caption;
        DualHandInference model;
        readonly PinchDetector pinch = new();
        readonly Vector3[] joints = new Vector3[HandGeometry.JointCount];
        HandRegion? region;
        HandRegion? other;
        HandSurface primary, secondary;
        RoomStereo room;
        double search, lastWork, candidateExpiry;
        int misses;
        readonly HandBackoff backoff=new();
        double lastFrame=-1, lastSeen=-10;
        internal float Light=-1;
        internal bool Direct, Reliable, Warm;
        // Use a peer proposal only for cropping a NEW image. Each stream must
        // independently pass the complete depth, contact and identity checks.
        void Suggest(HandRegion candidate,double now){
            if(!isActiveAndEnabled || region.HasValue || busy || Gripping || !Lab)return;
            forecast.Reset();region=candidate;candidateExpiry=now+.32;misses=0;next=0;
        }
        internal int Accepted;
        internal bool Focus => cameraManager && cameraManager.autoFocusEnabled;
        internal double Expiry => expires;
        internal bool FreshImage => display.HasValue && Projection.HasValue && lastFrame>0 && Time.realtimeSinceStartupAsDouble-lastFrame<.16;
        bool HasFrame => provider.StablePose.HasValue && (!Lab || FreshImage);
        internal bool GestureReady => Available && Reliable && provider.StablePose.HasValue;

        public void EnableOverlay(Camera camera)
        {
            room = GetComponent<RoomStereo>();
            primary = HandSurface.Create(camera);
            secondary = HandSurface.Create(camera);
        }
        Matrix4x4? display;
        bool busy, destroyed, active, visible;
        internal bool Busy => busy;
        internal int OverlayCount => (primary && primary.enabled ? 1 : 0) +
                                     (secondary && secondary.enabled ? 1 : 0);
        internal readonly ContactSignal Contact=new();
        readonly CropMotion forecast=new();
        internal bool Pinched => Lab?Contact.Closed:pinch.IsPinched;
        internal InteractionTrace Trace;
        internal string Outcome="idle";
        internal double AcquireMs,PrepareMs,InferMs=-1,DecodeMs,PipelineMs,ExposureMs=-1,FrameAgeMs,FrameDeltaMs;
        internal double LastInferenceMs=-1;
        internal int Completed,NoImage,Duplicates,IdentityRejects,Misses;
        internal float RawPresence;
        internal bool Pressing;
        double observedFrame,previousFrame;
        bool suspectSide;

        internal Pose TrackingMap=Pose.identity;
        internal Pose Map(Pose raw)=>new(TrackingMap.position+TrackingMap.rotation*raw.position,TrackingMap.rotation*raw.rotation);
        internal bool Lab;
        internal HandBench Peer;
        internal bool Auxiliary;
        internal bool Left;
        float handed;
        bool sideSet;
        internal bool Swap;
        // Rear camera input is unmirrored. If both estimates agree on the
        // same side, keep the stronger estimate and give its peer the other side.
        internal static bool RearLeft(bool label,bool swap,bool collision,bool weaker)
            => (label==swap) ^ (collision && weaker);
        internal bool IsLeft
        {
            get
            {
                bool conflict=Peer && Peer.Available && Peer.Left==Left;
                bool weaker=conflict && (Mathf.Abs(handed-.5f)<Mathf.Abs(Peer.handed-.5f) ||
                    (Mathf.Abs(handed-.5f)==Mathf.Abs(Peer.handed-.5f) && Auxiliary));
                return RearLeft(Left,Swap,conflict,weaker);
            }
        }
        internal bool Economy, Conserve, OwnerBudget, CanJoin;
        internal bool Available => visible && isActiveAndEnabled && Time.realtimeSinceStartupAsDouble < expires;
        internal Vector2 Pointer { get; private set; }
        internal float Confidence, Side, Milliseconds;
        internal int Sample;
        internal float EstimatedZ,FitPixels;
        internal double CapturedAt;
        internal Pose? CapturePose {get; private set;}
        internal long CameraStamp {get; private set;}
        internal Matrix4x4? Projection,SampleProjection;
        internal string Stage="Waiting for camera";
        internal int Attempts, Detected, Stale, Rejected;
        internal Vector2[] Landmarks => uv;
        // Publish depths only together with the matching UVs. Inference writes its own scratch.
        internal readonly float[] JointZ = new float[21];
        internal float FitRatio;
        // A near palm can cover hundreds of pixels. Accept larger residuals
        // only with high presence and a tight palm-relative fit.
        internal static bool FitAccepted(float pixels,float relative,float presence)=>
            pixels<=25 || (relative<=.15f && presence>=.90f);
        internal FingerEvidence Fingers;
        Vector2 lastPalm, velocity;
        Vector2? lastOwnerCenter;
        internal bool Gripping;
        readonly HandMotion motion=new();
        internal void Visual(Vector2[] output)
        {
            if(!GestureReady || Pinched) { motion.Reset(); uv.CopyTo(output,0); }
            else motion.Draw(uv,output,Time.realtimeSinceStartupAsDouble);
        }
        internal PerceptionSchedule Schedule { get; set; }
        double next, expires, lastStamp = -1, report;
        int generation;
        float startX;
        Quaternion startRotation;
        readonly Vector2[] uv = new Vector2[HandGeometry.JointCount];
        readonly Vector2[] projected = new Vector2[HandGeometry.JointCount];

        public void Configure(ARCameraManager manager, ProviderBench tracking, Transform marker, Text badge)
        {
            cameraManager = manager;
            provider = tracking;
            target = marker;
            caption = badge;
            cameraManager.frameReceived += Frame;
#if UNITY_ANDROID && !UNITY_EDITOR
            if(Lab) { Contact.Close=.56f;Contact.Open=.735f;StartNative(); return; }
#endif
            StartUnity();
        }

        async void StartNative()
        {
            busy=true;
            Stage="Starting hands";
            try
            {
                var palm=Resources.LoadAsync<TextAsset>("NeoHands/hand_detector_ort");
                var jointsRequest=Resources.LoadAsync<TextAsset>("NeoHands/hand_landmarks_detector_ort");
                while(!palm.isDone || !jointsRequest.isDone) await Awaitable.NextFrameAsync();
                if(destroyed) return;
                var a=palm.asset as TextAsset;
                var b=jointsRequest.asset as TextAsset;
                if(!a || !b) throw new InvalidOperationException("Native models missing");
                model=await DualHandInference.OpenNative(a.bytes,b.bytes);
                Resources.UnloadAsset(a);
                Resources.UnloadAsset(b);
                if(destroyed) model.Dispose();
                else Debug.Log("[Lab] hands backend=ORT CPU");
            }
            catch(Exception e)
            {
                if(!destroyed) { Debug.LogWarning("[Lab] using Unity CPU "+e.Message); StartUnity(); }
            }
            finally { busy=false; }
        }

        void StartUnity()
        {
            try
            {
                model = new DualHandInference(Resources.Load<ModelAsset>("NeoHands/hand_detector"),
                    Resources.Load<ModelAsset>("NeoHands/hand_landmarks_detector"),Lab);
                if(Lab) Debug.Log("[Lab] hands backend=CPU");
            }
            catch (Exception e) { Fail(e); }
        }

        void Frame(ARCameraFrameEventArgs frame)
        {
            if(!isActiveAndEnabled)return;
            lastFrame=Time.realtimeSinceStartupAsDouble;
            previousFrame=observedFrame;
            observedFrame=lastFrame;
            FrameDeltaMs=previousFrame>0?(observedFrame-previousFrame)*1000:0;
            ExposureMs=frame.exposureDuration.HasValue?frame.exposureDuration.Value*1000:-1;
            display = frame.displayMatrix;
            Projection = frame.projectionMatrix;
        }
        void Fail(Exception e)
        {
            Stage="Worker failed";
            Debug.LogException(e);
            enabled = false;
            if (caption) caption.text = "HANDS UNAVAILABLE / NOT FOR WEAR";
        }

        void Clear()
        {
            Reliable=false; velocity=default;forecast.Reset();
            if(!Gripping)Contact.Reset();
            motion.Reset();
            misses=0;
            region = null;
            other = null;
            if (primary) primary.enabled = secondary.enabled = false;
            visible = false;
            pinch.Reset();
        }

        void Invalidate()
        {
            ++generation;Contact.Reset();suspectSide=false;
            active = false;
            display = null;
            Projection = null;
            lastStamp = -1;
            lastFrame=-1; lastSeen=-10; if(!Gripping)sideSet=false;
            Clear();
        }

        internal void DiscardFrame(){++generation;Clear();lastSeen=-10;}
        void OnDisable() => Invalidate();
        void OnApplicationPause(bool pause) { if (pause) Invalidate(); }
        void OnDestroy()
        {
            destroyed = true;
            if (cameraManager) cameraManager.frameReceived -= Frame;
            if (!busy) model?.Dispose();
        }

        void LateUpdate()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if(Lab && backoff.Waiting(now)) return;
            if(Lab && lastWork>0 && (busy || now-lastWork<.12) && Time.unscaledDeltaTime>.1f && backoff.Stall(now))
            {
                // Invalidate outstanding work without destroying the long-lived worker.
                Invalidate();
                lastWork=0;
                Stage="Hands cooling down";
                Debug.LogWarning("[Lab] Hand inference paused briefly after frame stalls");
                return;
            }
            if ((!provider.StablePose.HasValue && (!Lab || now-lastFrame>.16)) || (Schedule != null && Schedule.Current != PerceptionSchedule.Phase.Interact))
            {
                if (active) Invalidate();
                return;
            }
            active = true;
            if (visible && now >= expires)
            {
                visible=Reliable=false; motion.Reset();
                pinch.Reset();
                if(!Lab) Clear();
            }
            if(Lab && !visible && region.HasValue && now>candidateExpiry) Clear();
            string hint = !visible ? "SHOW HAND" : pinch.IsPinched ? "DRAG TO ROTATE" : "PINCH TO ROTATE";
            if (!Lab) caption.text = room ? (room.DepthActive ? "DEPTH / " : "FLAT / ") + hint + " / NOT FOR WEAR"
                : hint + " / NOT FOR WEAR";
            if (busy || model==null || now < next || !display.HasValue || Schedule?.AllowHand == false) return;
            if(Lab && Auxiliary && !region.HasValue && Peer && !Peer.Gripping &&
                (!Peer.Available || now-Peer.CapturedAt>.24)){next=now+.038;return;}
            bool searchPeer=Lab && !region.HasValue && !Gripping && Peer && (Peer.Gripping || Peer.Pressing);
            // A second detector can consume a full frame budget even when it
            // only rediscovers the primary crop. Stagger search during hover.
            if(Lab && !region.HasValue && !Gripping && !searchPeer && Peer && Peer.Available &&
                Peer.Busy && now-lastWork<(Conserve?.57:Warm?.41:.32)){next=now+.012;return;}
            if(searchPeer && CapturePriority.DeferSearch(now-lastWork,Peer.CanJoin,Peer.Busy,Peer.Reliable))
            {next=now+.012;return;}
            double interval;
            if(!Lab)interval=region.HasValue?(Economy?.125:.083):(Economy?.4:.25);
            else if(region.HasValue)
                interval=model.Native?CapturePriority.CropInterval(Conserve,Gripping,!Peer || !Peer.Available,
                    OwnerBudget,Gripping || Pressing || Available || !Economy):(Economy?.078:.055);
            else interval=Gripping && !Conserve?.085:now-lastSeen<1?(Conserve?.13:.085):Conserve?.32:Warm?.22:.16;
            // Each active crop can consume the next distinct camera timestamp as soon as its worker completes.
            // Backpressure comes from the outstanding inference, thermal load and the stall guard.
            if(Lab && model.Native && region.HasValue)
                interval=Conserve?.091:Warm?.055:.028;
            next=now+interval;
            if(Lab && backoff.Slow(now)) next=Math.Max(next,now+(region.HasValue ? .092 : .28));
            if(Auxiliary && !Gripping && !region.HasValue && Peer && Peer.enabled && !Peer.Available && now-lastSeen>.6) return;
            // Stagger the two CPU image conversions, keeping separate tracking crops.
            if(Auxiliary && !region.HasValue && Peer && now-Peer.lastWork<.012 && now-lastWork<.14) {next=now+.012;return;}
            if(Auxiliary && !region.HasValue && !Gripping)next=now+(Conserve?.56:Warm?.38:.29);
            if(searchPeer)next=Math.Max(next,now+(Peer.CanJoin?.26:.55));
            Run(generation, now, display.Value);
        }

        async void Run(int token, double started, Matrix4x4 matrix)
        {
            busy = true;
            Pose? capturePose=provider.StablePose is Pose raw?Map(raw):null;
            FrameAgeMs=(started-lastFrame)*1000;
            double sampledExposure=ExposureMs,sampledInterval=FrameDeltaMs;
            float sampleFit=-1,sampleDepth=-1,sampleSide=-1;
            AcquireMs=PrepareMs=DecodeMs=InferMs=-1;
            RawPresence=-1;Outcome="camera";
            var captureProjection=Projection;
            Attempts++;
            lastWork=started;
            Stage="Camera image";
            try
            {
                if (!cameraManager.TryGetIntrinsics(out var k) || !cameraManager.TryAcquireLatestCpuImage(out var image)){NoImage++;return;}
                AcquireMs=1000*(Time.realtimeSinceStartupAsDouble-started);
                XRCpuImage.AsyncConversion request=default;
                int w = image.width, h = image.height;
                var crop=region;
                if(Lab && crop.HasValue){
                    if(misses<2)crop=forecast.Next(crop.Value,started,misses>0);
                    else if(lastOwnerCenter.HasValue){
                        // Final local search centred on the last measured palm, without extrapolation.
                        var retry=crop.Value;retry.center=lastOwnerCenter.Value;crop=retry;
                    }
                }
                using (image)
                {
                    if (!double.IsFinite(image.timestamp) || image.timestamp <= lastStamp || k.resolution != new Vector2Int(w,h)){Outcome="duplicateOrSize";NoImage++;return;}
                    lastStamp = image.timestamp;
                    Direct=Lab && model.Prepare(image,crop,out Light);
                    PrepareMs=1000*(Time.realtimeSinceStartupAsDouble-started)-AcquireMs;
                    if(!Direct) request = image.ConvertAsync(new XRCpuImage.ConversionParams(image, TextureFormat.RGBA32));
                }
                using (IDisposable lease=Direct ? null : request)
                {
                    Unity.Collections.NativeArray<byte> data=default;
                    if(!Direct)
                    {
                        Stage="Converting";
                        while (!request.status.IsDone())
                        {
                            if (token != generation || destroyed || Time.realtimeSinceStartupAsDouble - started > .25) return;
                            await Awaitable.NextFrameAsync();
                        }
                        if (request.status != XRCpuImage.AsyncConversionStatus.Ready || token != generation || destroyed) return;
                        data = request.GetData<byte>();
                        if (data.Length != w * h * 4) return;
                    }
                    HandRegion? candidate = other;
                    if (!crop.HasValue || (primary && started >= search && !pinch.IsPinched))
                    {
                        search = started + .6;
                        Stage="Searching";
                        Outcome="noPalm";
                        var palms = await model.Detect(data, w, h,Lab && Peer && Peer.Available && Peer.region.HasValue?Peer.region:null);
                        InferMs=model.Native?model.NativeMs:-1;
                        DecodeMs=model.LastDetectorTiming.DecodeMs;
                        if (destroyed || generation != token || palms.count == 0) return;
                        Detected++;
                        if (Time.realtimeSinceStartupAsDouble - started > .25) { Outcome="lateDetector";Stale++; return; }
                        bool swap = crop.HasValue && palms.count > 1 &&
                            (palms.second.center - crop.Value.center).sqrMagnitude <
                            (palms.first.center - crop.Value.center).sqrMagnitude;
                        crop = swap ? palms.second : palms.first;
                        if(Lab)
                        {
                            // Keep a recently lost owner reserved while its detector restarts.
                            if(Peer && Peer.Gripping && !Gripping && !Peer.Available && started-Peer.CapturedAt<SpatialGrip.DefaultGrace+.22)
                            {Outcome="reserved";return;}
                            // When both hands re-enter, start the owner's detector track
                            // nearest its last accepted crop, then verify side and motion below.
                            if(Gripping && palms.count>1 && (!Peer || !Peer.Available) && lastOwnerCenter.HasValue &&
                                (palms.second.center-lastOwnerCenter.Value).sqrMagnitude<
                                (palms.first.center-lastOwnerCenter.Value).sqrMagnitude)crop=palms.second;
                            if(Peer && Peer.Available && Peer.region.HasValue)
                            {
                                var peer=Peer.region.Value;
                                if(palms.count>1 && (palms.second.center-peer.center).sqrMagnitude>
                                    (palms.first.center-peer.center).sqrMagnitude)crop=palms.second;
                                if(Vector2.Distance(crop.Value.center,peer.center)<peer.size*.27f){Outcome="peerCrop";return;}
                            }
                            if(palms.count==2 && Peer && !Peer.Available && !Peer.region.HasValue){
                                var proposal=(palms.first.center-crop.Value.center).sqrMagnitude<1?palms.second:palms.first;
                                if(Vector2.Distance(proposal.center,crop.Value.center)>.30f*Mathf.Min(proposal.size,crop.Value.size))
                                    Peer.Suggest(proposal,Time.realtimeSinceStartupAsDouble);
                            }
                            // Do not chain two networks on a single aging camera frame.
                            Outcome="detected";forecast.Reset();
                            region=crop;
                            misses=0;
                            candidateExpiry=started+.32;
                            next=0;
                            return;
                        }
                        if (primary) candidate = palms.count > 1 ? (swap ? palms.first : palms.second) : null;
                    }
                    Stage="Landmarks";
                    var hand = await model.Landmark(data, w, h, crop.Value, k.focalLength, k.principalPoint, joints);
                    if (destroyed || generation != token) return;
                    double now = Time.realtimeSinceStartupAsDouble;
                    InferMs=model.Native?model.NativeMs:-1;
                    DecodeMs=model.LastLandmarkTiming.DecodeMs;
                    RawPresence=hand.Presence;
                    float span=Mathf.Max(Vector3.Distance(joints[0],joints[9]),Vector3.Distance(joints[5],joints[17]));
                    float residual=hand.FitError*hand.Depth/Mathf.Max(1,k.focalLength.x*span);
                    if(hand.Valid){sampleFit=residual;sampleDepth=hand.Depth;sampleSide=hand.Handedness;}
                    bool fit=Lab?FitAccepted(hand.FitError,residual,hand.Presence):hand.FitError<=25;
                    if (!hand.Valid || hand.Presence < (Lab ? .55f : .65f) || !fit || now - started > .25 ||
                        (!provider.StablePose.HasValue && (!Lab || now-lastFrame>.16)))
                    {
                        Outcome=now-started>.25?"late":!hand.Valid?"invalid":hand.Presence<.55f?"presence":!fit?"fit":"pose";
                        if(now-started>.25) Stale++; else Rejected++;
                        Misses++;
                        if(Lab && ++misses<=2 && now-started<=.20 && (misses==1 || now-lastSeen<.23))
                        {
                            Reliable=false; motion.Reset();
                            pinch.Reset();
                            var retry=crop.Value;
                            retry.size*=1.18f;
                            region=retry;
                            candidateExpiry=now+.18;
                            next=0;
                            return;
                        }
                        Clear();
                        next=0;
                        return;
                    }
                    if (!Project(matrix, k, w, h)) { Outcome="projection"; Clear(); return; }
                    // Preserve the established track during overlap. Discard duplicate crops
                    // before a second copy of a pinch can become a scale gesture.
                    if(Lab && Peer && Peer.Available && now-Peer.CapturedAt<.17 &&
                       Vector2.Distance(projected[9],Peer.uv[9])<.34f*Mathf.Max(Vector2.Distance(projected[0],projected[9]),Vector2.Distance(projected[5],projected[17])) &&
                       (Peer.Gripping!=Gripping ? Peer.Gripping : Auxiliary)) {Outcome="duplicate";Duplicates++;Clear();return;}
                    bool contrary=sideSet && Mathf.Abs(hand.Handedness-.5f)>.32f && (hand.Handedness>.5f)!=Left;
                    suspectSide=Gripping && contrary && (!Reliable || suspectSide || now-lastSeen>.22);
                    if(suspectSide){IdentityRejects++;Outcome="side";Clear();next=0;return;}
                    if(Lab && Peer && Peer.Gripping && !Gripping && !Peer.Reliable && started-Peer.CapturedAt<SpatialGrip.DefaultGrace+.22 &&
                       Vector2.Distance(projected[9],Peer.lastPalm)<.16f && (!Reliable || Vector2.Distance(projected[9],lastPalm)>.10f))
                    {Outcome="reserved";Clear();return;}
                    if(Lab && now-lastSeen<(Gripping?SpatialGrip.DefaultGrace+.22:.36) && sideSet)
                    {
                        float dt=Mathf.Max(.01f,(float)(started-CapturedAt));
                        Vector2 predicted=lastPalm+velocity*Mathf.Min(dt,.12f);
                        float error=(projected[9]-predicted).magnitude;
                        bool opposite=Mathf.Abs(hand.Handedness-.5f)>.32f && (hand.Handedness>.5f)!=Left;
                        if(error>.18f+1.7f*Mathf.Min(dt,.14f) || (opposite && error>.09f && Gripping))
                        {IdentityRejects++;Outcome="identity";Clear();next=0;return;}
                        velocity=Vector2.Lerp(velocity,Vector2.ClampMagnitude((projected[9]-lastPalm)/dt,2),.55f);
                    }
                    else velocity=default;
                    lastPalm=projected[9];
                    if(!sideSet || (!Gripping && now-lastSeen>.45)){handed=hand.Handedness;sideSet=true;Left=handed>.5f;}
                    if(!Pinched && !Gripping && !Pressing){
                        handed=Mathf.Lerp(handed,hand.Handedness,.3f);
                        if(Mathf.Abs(handed-.5f)>.18f)Left=handed>.5f;
                    }
                    projected.CopyTo(uv,0);
                    region = hand.Region;
                    if(Lab)forecast.Observe(hand.Region,started);
                    other = candidate;
                    if (secondary && !other.HasValue) secondary.enabled = false;
                    visible = true;
                    expires = started + .25;
                    bool held = pinch.IsPinched;
                    float x = (uv[4].x + uv[8].x) * .5f;
                    if (Lab)
                    {
                        Stage="Tracked";
                        misses=0;
                        Accepted++;
                        lastSeen=now;
                        candidateExpiry=started+.34;
                        FitRatio=residual;
                        for(int i=0;i<21;i++)JointZ[i]=joints[i].z;
                        Reliable=hand.Presence>=.60f && FitRatio<.28f && HasFrame && capturePose.HasValue;
                        if(Reliable)lastOwnerCenter=hand.Region.center;
                        Confidence = hand.Presence;
                        EstimatedZ=hand.Depth;
                        FitPixels=hand.FitError;
                        CapturedAt=started;
                        CapturePose=capturePose;
                        SampleProjection=captureProjection;
                        CameraStamp=(long)(lastStamp*1e9);
                        Side = hand.Handedness;
                        Milliseconds = (float)(now-started)*1000;
                        Pointer = uv[8];
                        Outcome=Reliable?"tracked":"quality";
                        Fingers=new FingerEvidence(joints,model.ShapeGap);
                        if(Reliable && Fingers.Plausible)Contact.Sample(Vector3.Distance(joints[4],joints[8]),HandGeometry.PalmSize(joints),
                            EstimatedZ,Confidence*(1-.35f*Mathf.InverseLerp(.08f,.26f,FitRatio)),started,Gripping);
                        else if(!Gripping)Contact.Reset();
                        if(Reliable && !Pinched) motion.Observe(uv,started);
                        else motion.Reset();
                        Sample++;
                    }
                    else if (!target.gameObject.activeInHierarchy) pinch.Reset();
                    else if (pinch.Update(Vector3.Distance(joints[4], joints[8])))
                    {
                        if (!held) { startX = x; startRotation = target.rotation; }
                        target.rotation = Quaternion.AngleAxis((x - startX) * 180, Vector3.up) * startRotation;
                    }
                    if (now >= report || (!Lab && held != pinch.IsPinched))
                    {
                        report = now + 1;
                        var t=model.LastLandmarkTiming;
                        Debug.Log($"[NeoXR] hands presence={hand.Presence:F2} pinch={Pinched} pipeline_ms={(now-started)*1000:F1} estimated_z={hand.Depth:F2} direct={Direct} submit={t.SubmitMs:F1} wait={t.ReadbackMs:F1} accepted={Accepted} reject={Rejected} luma={Light:F0}");
                    }
                    if (primary) primary.Show(uv, pinch.IsPinched, expires);
                    if (other.HasValue && now - started < .18)
                    {
                        var second = await model.Landmark(data, w, h, other.Value, k.focalLength, k.principalPoint, joints);
                        if (destroyed || generation != token || !provider.StablePose.HasValue) return;
                        if (second.Valid && second.Presence >= .65f && second.FitError <= 25 &&
                            Time.realtimeSinceStartupAsDouble < expires && Project(matrix, k, w, h))
                        {
                            other = second.Region;
                            secondary.Show(uv, false, expires);
                        }
                        else { other = null; secondary.enabled = false; }
                    }
                }
            }
            catch (Exception e) { if (!destroyed) Fail(e); }
            finally
            {
                busy=false;
                PipelineMs=1000*(Time.realtimeSinceStartupAsDouble-started);Completed++;
                if(InferMs>=0)LastInferenceMs=InferMs;
                if(destroyed) model?.Dispose();
                else if(token==generation && Trace!=null)
                    Trace.Add($"{Time.realtimeSinceStartupAsDouble:F4}\tsample\t{(Auxiliary?"B":"A")}\t{Outcome}\t{Attempts}\t{AcquireMs:F2}\t{PrepareMs:F2}\t{InferMs:F2}\t{DecodeMs:F2}\t{PipelineMs:F2}\t{FrameAgeMs:F1}\t{sampledInterval:F1}\t{sampledExposure:F2}\t{Light:F1}\t{RawPresence:F3}\t{sampleFit:F3}\t{sampleDepth:F3}\t{sampleSide:F2}\t{(IsLeft?"L":"R")}\t{Contact.Strength:F2}\t{Pinched}\t{Reliable}\t{Direct}");
            }
        }

        bool Project(Matrix4x4 matrix, XRCameraIntrinsics k, int w, int h)
        {
            for (int i = 0; i < joints.Length; i++)
            {
                var j = joints[i];
                if (!(j.z > 0) || !PerceptionMath.TryScreen(matrix,
                    new Vector2((j.x / j.z * k.focalLength.x + k.principalPoint.x) / w,
                                (j.y / j.z * k.focalLength.y + k.principalPoint.y) / h), out projected[i]))
                    return false;
            }
            if(!Lab)projected.CopyTo(uv,0);
            return true;
        }

        void OnGUI()
        {
            if (primary || Lab) return;
            if (!visible || Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = pinch.IsPinched ? Color.yellow : Color.cyan;
            foreach (var p in uv) GUI.DrawTexture(new Rect(p.x*Screen.width-5, (1-p.y)*Screen.height-5, 10, 10), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}

