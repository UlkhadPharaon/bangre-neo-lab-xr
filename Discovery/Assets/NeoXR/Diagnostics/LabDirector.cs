using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.ARFoundation;
using static NeoXR.Diagnostics.LabHud;

namespace NeoXR.Diagnostics
{
    // ProviderBench already validates timestamps and the first second of tracking.
    // Require additional uninterrupted position tracking before spending CPU on hands.
    internal sealed class RoomLock
    {
        float since=-1;
        bool acquired;
        public bool Open {get;private set;}
        public float Progress {get;private set;}
        public void Clear(){since=-1;acquired=Open=false;Progress=0;}
        public bool Sample(bool spatial,float now){
            if(!spatial){since=-1;Open=false;Progress=0;return false;}
            if(Open)return true;
            if(since<0)since=now;
            Progress=Mathf.Clamp01((now-since)/(acquired?1.25f:3f));
            if(Progress>=1)acquired=Open=true;
            return Open;
        }
    }

    [DefaultExecutionOrder(700)]
    public sealed partial class LabDirector : MonoBehaviour
    {
        enum Page { Guide, Home, Explore, Pause, Cooling, Optics }
        Page page;
        Camera source, left, right;
        ARSession session;
        ARCameraManager manager;
        ARCameraBackground background;
        ProviderBench provider;
        Transform marker;
        Text badge;
        LabSpecimen model;
        LabTorch torch;
        UniversalRenderPipelineAsset pipeline;
        float initialScale;
        HandBench hands,otherHand;
        LabHud a,b;
        bool options,tools,settings;
        bool Modal=>options || tools || settings || showStats || Dialog;
        readonly LabAttitude attitude=new();
        readonly Dwell dwell=new();
        PinchGate pinch=>streamA.Pinch;
        readonly LabMetrics metrics=new();
        readonly FrameBudget budget=new();
        float distance=1.45f,confirmUntil;
        bool lastStereo;
        LabTier tier;
        Pose head=Pose.identity, origin=Pose.identity;
        Quaternion reference=Quaternion.identity, menu, spin=Quaternion.identity;
        Vector3 offset;
        Vector2 last, finger;
        readonly Vector2[] leftHand=new Vector2[21], rightHand=new Vector2[21];
        const bool record=false;
        bool autofocus=true;
        Command tool=Command.Rotate, grab, hover;
        bool sessionOn, offline, split, fast, showStats, mr, wantHands, animal;
        bool stereo, live, selected, needCenter=true, menuReset=true, handDrag, touchDrag;
        bool permissionPending, failed, timedOut, wasSpatial, paused, lagging;
        float recoverAt,lowSince, suppressUntil, permissionStart, zoom=1, placedAt;
        int fact, recoveries;
        Vector3 panelOrigin;
        Pose trackingMap=Pose.identity;
        bool alignProvider,worldMenu,recall;
        readonly RoomLock roomLock=new();
        float roomReadyAt;
        bool mappingRoom=>ready && sessionOn && !roomLock.Open;
        void UpdateRoom(bool spatial){
            bool previous=roomLock.Open;
            if(!ready || !sessionOn || roomLock.Sample(spatial,Now)==previous)return;
            Cancel("room lock");suppressUntil=Now+.55f;
            if(roomLock.Open){
                roomReadyAt=Now;if(view==Screen3.Training){menuReset=true;needCenter=true;}
                Debug.Log("[Lab] room locked, enabling requested controls");
                SyncHands();
            }else{
                Debug.Log("[Lab] room lost, pausing gestures");
                alignProvider=true;
                if(hands){hands.enabled=false;otherHand.enabled=false;}
            }
        }
        const float ConsoleDepth=1.08f;
        Vector2 rightAim;
        Quaternion recallRotation;
        Pose MapCamera(Pose raw)=>new(trackingMap.position+trackingMap.rotation*raw.position,trackingMap.rotation*raw.rotation);
        bool ignorePress;
        Vector2 viewport;
        Vector2 aim;
        bool offscreen, gazeReady;
        // A handheld menu moves through the reticle while lifting the phone.
        // Keep the dashboard touch-first, without changing lesson or headset dwell.
        bool PhoneMenu => ready && !stereo && (page!=Page.Explore || view==Screen3.Settings);
        bool RoomPrompt=>mappingRoom && view==Screen3.Training;
        bool AimEnabled => !PhoneMenu && !(RoomPrompt && !stereo) && !modality.Hands && !handDrag && tier!=LabTier.Touch && !permissionPending;
        float scale;
        static float Now => Time.realtimeSinceStartup;

        public void Setup(ARSession ar,Camera camera,ProviderBench bench,Transform target,Text caption)
        {
            hideTeacher=PlayerPrefs.GetInt("teacher39")==1;reducedMotion=PlayerPrefs.GetInt("motion39")==1;
            swapHands=PlayerPrefs.GetInt("swapHands15",0)==1;
            session=ar; source=camera; provider=bench; marker=target; badge=caption;
            manager=source.GetComponent<ARCameraManager>();
            background=source.GetComponent<ARCameraBackground>();
            marker.GetComponent<MeshRenderer>().enabled=false;
            provider.Profile="lab";
            Screen.sleepTimeout=SleepTimeout.NeverSleep;
            Application.targetFrameRate=30;
            left=Eye("Lab view"); right=Eye("Right eye");
            // No MR compositing buffers in the biology chapter.
            var canvas=new GameObject("Bangre Néo Lab",typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=20;
            a=new LabHud(canvas.transform); b=new LabHud(canvas.transform);
            model=new LabSpecimen(true); viewer=new Viewer(); space=new LabSpace(manager); torch=new LabTorch(manager);
            pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if(pipeline) initialScale=pipeline.renderScale;
            attitude.Start();
            metrics.Start();
            SetupCourse();OpenBrand(canvas.transform);
            InitDiscovery();Navigate(Page.Guide);speech.volume=PlayerPrefs.GetFloat("narrator",1);
        }

        Camera Eye(string name)
        {
            var eye=new GameObject(name).AddComponent<Camera>();
            eye.transform.SetParent(transform,false);
            eye.clearFlags=CameraClearFlags.SolidColor;
            eye.backgroundColor=new Color32(6,18,34,255);
            eye.allowHDR=false;eye.allowMSAA=true;
            eye.nearClipPlane=.05f; eye.farClipPlane=20;
            eye.fieldOfView=60;
            eye.enabled=false;
            return eye;
        }
        void OnDestroy()
        {
            if(pipeline) pipeline.renderScale=initialScale;
            if(handDrag)Cancel("destroy");
            CloseValidation();CloseCourse();
            attitude.Stop();
            metrics.Dispose();
            torch?.Stop();
            vat?.Dispose();micro?.Dispose();a?.Dispose(); b?.Dispose(); space?.Dispose(); model?.Dispose();
        }
        void OnApplicationFocus(bool focus)
        {
            if(!focus){torch?.Stop(); if(model!=null)Cancel("focus");}
        }
        void OnApplicationPause(bool value)
        {
            paused=value;
            if(value && handDrag)Cancel("pause");
            if(value && (page==Page.Explore || Calibrating) && !permissionPending) Navigate(Page.Pause);
            menuReset=true;
        }
        static bool Authorized()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera);
#else
            return false;
#endif
        }
        void Request()
        {
            offline=failed=timedOut=false;
            if(Authorized()) { permissionStart=0; Enter(); return; }
#if UNITY_ANDROID && !UNITY_EDITOR
            permissionStart=Now;
            permissionPending=true;
            var callbacks=new UnityEngine.Android.PermissionCallbacks();
            callbacks.PermissionDenied+=_=> { permissionPending=false; offline=true; failed=true; };
            callbacks.PermissionGranted+=_=> { permissionPending=false; };
            UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera,callbacks);
#else
            failed=offline=true;
#endif
        }
        void Enter()
        {
            if(page==Page.Guide) Navigate(Page.Home);
            else if(page==Page.Explore) StartSession();
        }
        void StartSession()
        {
            if(sessionOn || offline || !Authorized() || metrics.Thermal>=2) return;
            session.requestedTrackingMode=TrackingMode.PositionAndRotation;
            Debug.Log($"[Lab] requesting position and rotation, state={ARSession.state}");
            provider.Capture=record;
            lowSince=Now;
            timedOut=false;
            sessionOn=true;alignProvider=true;
            wasSpatial=false;
            recoveries=0;
            source.enabled=false;
            background.enabled=false;
            manager.autoFocusRequested=autofocus;
            space.Configure(mr);
            session.gameObject.SetActive(true);
            source.transform.root.gameObject.SetActive(true);
            provider.gameObject.SetActive(true);
            roomLock.Clear();
            // Warm model weights during initial AR map acquisition. No camera input
            // reaches either detector until the continuous pose gate opens.
            SyncHands();
            if(ready && hands){hands.enabled=false;if(otherHand)otherHand.enabled=false;}
        }
        void SyncHands()
        {
            if(!wantHands && hands) { hands.enabled=false; if(otherHand)otherHand.enabled=false; }
            if(sessionOn && wantHands)
            {
                if(handFailed){
                    if(hands)Destroy(hands);
                    if(otherHand)Destroy(otherHand);
                    hands=otherHand=null;handFailed=false;
                }
                if(!hands)
                {
                    hands=gameObject.AddComponent<HandBench>();
                    hands.Lab=true; hands.Economy=true;
                    hands.Configure(manager,provider,marker,badge);
                    if(!hands.enabled) handFailed=true;
                    otherHand=gameObject.AddComponent<HandBench>();
                    otherHand.Lab=otherHand.Economy=otherHand.Auxiliary=true;
                    otherHand.Peer=hands;hands.Peer=otherHand;
                    otherHand.Configure(manager,provider,marker,badge);
                    hands.Swap=otherHand.Swap=swapHands;hands.TrackingMap=otherHand.TrackingMap=trackingMap;
                }
                else if(!handFailed) {hands.enabled=true;otherHand.enabled=true;}
            }
        }
        float settleUntil;
        bool handFailed;
        void StopSession()
        {
            torch?.Stop();
            if(hands)
            {
                if(sessionOn && roomLock.Open && wantHands && (!hands.enabled || !otherHand || !otherHand.enabled)) handFailed=true;
                hands.enabled=false; if(otherHand)otherHand.enabled=false;
            }
            if(!sessionOn) return;
            space.Clear(); sessionOn=false;roomLock.Clear();
            provider.gameObject.SetActive(false);
            background.enabled=false; source.enabled=false;
            source.transform.root.gameObject.SetActive(false);
            session.gameObject.SetActive(false);
            if(page!=Page.Explore)needCenter=true;
        }
        void Cancel(string reason="mode")
        {
            ClearObjectGrip();
            intentA.Reset();intentB.Reset();
            FinishGrip(true,reason,grip.Owner);
            dragPart=sliding=false;
            grab=Command.None;
            handDrag=touchDrag=false;
            streamA.Reset();streamB.Reset();modality.Reset();gazeReady=false;
            dwell.Step(0,0);
        }
        void Navigate(Page next)
        {
            Debug.Log($"[Lab] page={next} mr={mr} hands={wantHands} split={split} log={record}");
            Cancel("navigation");
            menuReset=true;
            ignorePress=Pointer.current?.press.isPressed==true;
            suppressUntil=Now+.65f;
            if(Calibrating) PlayerPrefs.Save();
            retryAt=0; retries=0;
            confirmUntil=0;
            options=tools=settings=showStats=false;
            CoursePage(next);
            page=next;
            gazeReady=false;
            if(next==Page.Guide) { split=false;  }
            if(next==Page.Explore) {budget.Reset(fast); settleUntil=Now+4;}
            if(next==Page.Home) { mr=wantHands=false; space.DebugDepth=false; }
            if(next==Page.Cooling) Debug.LogWarning($"[Lab] thermal stop {metrics.Thermal}");
            Application.targetFrameRate=next==Page.Cooling?15:next==Page.Explore && fast?60:30;
            if(Calibrating) needCenter=true;
            if(next==Page.Explore) { needCenter=true; StartSession(); }
            else StopSession();
        }
        void Track()
        {
            if(permissionPending && (Authorized() || Now-permissionStart>12))
            {
                permissionPending=false;
                if(!Authorized()) failed=offline=true;
            }
            if(!permissionPending && failed && permissionStart>0 && page==Page.Guide)
            {
                permissionStart=0; Navigate(Page.Home);
            }
            if(!permissionPending && !failed && !offline && Authorized() && permissionStart>0)
            {
                permissionStart=0;
                Enter();
            }
            if(retryAt>0 && Now>=retryAt && page==Page.Explore)
            {
                retryAt=0;
                StartSession();
            }
            if(sessionOn && (!Authorized() || ARSession.state==ARSessionState.Unsupported ||
                (!provider.StablePose.HasValue && !HandFeed && Now-lowSince>25 && ARSession.state!=ARSessionState.Installing)))
            {
                StopSession();
                timedOut=true;
                if(Authorized() && ARSession.state!=ARSessionState.Unsupported && retries<2)
                    retryAt=Now+2*(++retries);
            }
            bool spatial=sessionOn && provider.StablePose.HasValue && session.currentTrackingMode==TrackingMode.PositionAndRotation;
            if(spatial && tier==LabTier.Spatial && FieldCamera.Jump(head,MapCamera(provider.StablePose.Value)))
            {
                Debug.LogWarning("[Lab] pose discontinuity, stabilizing");
                recoverAt=Now+.45f;alignProvider=true;
            }
            spatial &= Now>=recoverAt;
            UpdateRoom(spatial);
            bool rotation=attitude.Read(out var q);
            var next=LabPolicy.Choose(spatial,rotation);
            if(next!=tier)
            {
                if(ready && hands && otherHand){
                    hands.DiscardFrame();otherHand.DiscardFrame();
                    Cancel("tracking transition");
                }
                if(rotation && !spatial)reference=head.rotation*Quaternion.Inverse(q);
                if(spatial && wasSpatial) recoveries++;
                if(spatial)wasSpatial=true;
                tier=next;
                // Invalidate observations without reparenting the room or releasing a grab.
                ResetDwell();
                intentA.Reset();intentB.Reset();streamA.Reset();streamB.Reset();
                Debug.Log($"[Lab] tier={tier} reason={ARSession.notTrackingReason}");
            }
            if(spatial)
            {
                lowSince=Now;retries=0;
                var raw=provider.StablePose.Value;
                if(alignProvider || FieldCamera.Jump(head,MapCamera(raw)))
                {
                    var r=head.rotation*Quaternion.Inverse(raw.rotation);
                    trackingMap=new Pose(head.position-r*raw.position,r);
                    alignProvider=false;
                    if(hands){hands.TrackingMap=otherHand.TrackingMap=trackingMap;
                        hands.DiscardFrame();otherHand.DiscardFrame();}
                }
                head=MapCamera(raw);
            }
            else if(rotation)
            {
                if(needCenter)reference=Quaternion.Inverse(q);
                head.rotation=reference*q;
            }
            if(needCenter)
            {
                origin=head;
                placedAt=Now;
                model.Room.transform.SetPositionAndRotation(head.position,head.rotation);
                needCenter=false;
                menuReset=true;
                suppressUntil=Now+.7f;
            }
            if(menuReset) { ResetDwell();menu=head.rotation; panelOrigin=head.position; menuReset=false; }
            bool previousFeed=live;
            live=spatial && mr && page==Page.Explore && !split;
            stereo=Calibrating || (split && page!=Page.Guide);
            if(background.enabled!=live) background.enabled=live;
            if(!live && hands && hands.enabled && hands.Projection.HasValue)
                source.projectionMatrix=hands.Projection.Value;
            source.enabled=live;
            left.enabled=!live || stereo; right.enabled=stereo;
            if(stereo) { viewer.Apply(left,a,-1); viewer.Apply(right,b,1); }
            else if(lastStereo)
            {
                left.rect=new Rect(0,0,1,1);
                left.ResetAspect(); left.ResetProjectionMatrix();
            }
            lastStereo=stereo;
            Vector3 axis=head.rotation*Vector3.right*viewer.Eye;
            left.transform.SetPositionAndRotation(head.position-(stereo?axis:Vector3.zero),head.rotation);
            right.transform.SetPositionAndRotation(head.position+axis,head.rotation);
            // The provider reports physical poses. Render through its mono background
            // with the same mapped view used for virtual hits and world-space controls.
            if(live){
                left.projectionMatrix=source.projectionMatrix;
                source.worldToCameraMatrix=left.worldToCameraMatrix;
            }else if(previousFeed){
                source.ResetWorldToCameraMatrix();
                if(!stereo)left.ResetProjectionMatrix();
            }
            if(ready){DiscoveryTick();return;}
            model.Background(!live);
            model.Room.SetActive(true);
            model.Root.gameObject.SetActive(Calibrating || (page==Page.Explore && (!space.Placed || (spatial && space.Ready))));
            model.Root.SetPositionAndRotation(origin.position+origin.rotation*(Vector3.forward*distance+offset+Vector3.up*.092f),origin.rotation*spin);
            model.Root.localScale=Vector3.one*zoom;
            SpatialUpdate(spatial);
            
            CourseTick();
            BenchTick();
            bool arrival=page==Page.Guide || page==Page.Home;
            bool guidance=arrival || (page==Page.Explore && !cleanView && (sheet==Sheet.Help || sheet==Sheet.Demo || speech.isPlaying));
            model.Present(arrival,arrival || P.index<2 || Validation,guidance && !hideTeacher,speech.isPlaying,P.Checkpoints,lagging,reducedMotion);
            LevelFluids();FluidSound();
        }

        void LateUpdate() => Tick();
        internal void Tick()
        {
            if(paused || model==null) return;
            if(ready && page==Page.Explore && offline && applied!=InputChoice.Minimal && !permissionPending && Authorized()){
                permissionStart=0;offline=failed=false;StartSession();
            }
            if(trace!=null)tickStart=Now;
            if(metrics.Tick(head,tier,provider.Frames,hands,record,recoveries,sessionOn))
            {
                if(metrics.Thermal>=2 && page==Page.Explore) Navigate(Page.Cooling);
                bool heavy=stereo || wantHands;
                int pressure=metrics.Headroom>=.70f?Mathf.Max(1,metrics.Thermal):metrics.Thermal;
                // Ignore loading and AR startup frames, retaining thermal limits.
                int targetRate=page==Page.Explore && fast && pressure<1 && Now<settleUntil?60:budget.Sample(fast && page==Page.Explore,false,pressure,metrics.Fps,metrics.WorstMs);
                Protect(pressure);lagging=budget.Reduced;
                left.allowMSAA=right.allowMSAA=quality>0 && pressure<1;
                if(page==Page.Explore)Debug.Log($"[Lab] fps={metrics.Fps:F1} target={targetRate} thermal={metrics.Thermal} tracks={hands?.Accepted}/{otherHand?.Accepted} handMs={hands?.InferMs:F1}/{otherHand?.InferMs:F1} found={hands?.Detected}/{otherHand?.Detected} rejected={hands?.Rejected}/{otherHand?.Rejected} active={streamA.CanPoint}/{streamB.CanPoint} thermalForecast={metrics.Headroom:F2}");
                int rate=page==Page.Cooling?15:targetRate;
                if(Application.targetFrameRate!=rate) Application.targetFrameRate=rate;
                if(pipeline)
                {
                    float target=Now<protectUntil?.82f:quality==2?1.14f:quality==1?1f:.9f;
                    if(Mathf.Abs(pipeline.renderScale-target)>.01f) pipeline.renderScale=target;
                }
                if(hands)
                {
                    // The render budget latches low after a startup hitch. Perception follows live load.
                    hands.Conserve=metrics.Thermal>=1 || metrics.Headroom>=.93f || metrics.Fps<23 || metrics.WorstMs>140;
                    hands.Warm=pressure>=1 || metrics.Fps<28;
                    hands.Economy=true;
                    // Reduced can remain latched after startup. Only spend the
                    // freed budget on a solo owner under current healthy pacing.
                    hands.OwnerBudget=metrics.Thermal==0 && metrics.Fps>=28 && metrics.WorstMs<75;
                    if(otherHand){otherHand.Warm=hands.Warm;otherHand.Conserve=hands.Conserve;otherHand.OwnerBudget=hands.OwnerBudget;}
                }
            }
            torch.Update(Now,sessionOn,metrics.Thermal,metrics.Headroom);
            Track();
            float w=Screen.width/(stereo?2f:1f);
            var safe=Screen.safeArea;
            var extent=stereo?a.Size:new Vector2(w-2*Mathf.Max(safe.xMin,w-safe.xMax),
                Screen.height-2*Mathf.Max(safe.yMin,Screen.height-safe.yMax));
            if(extent.x<1 || extent.y<1) return;
            scale=Mathf.Min(extent.x/1000f,extent.y/660f);
            viewport=(stereo?extent:new Vector2(w,Screen.height))/scale;
            var f=Quaternion.Inverse(menu)*head.rotation*Vector3.forward;
            var delta=new Vector2(Mathf.Atan2(f.x,f.z),Mathf.Asin(Mathf.Clamp(f.y,-1,1)));
            worldMenu=!PhoneMenu && !(RoomPrompt && !stereo) && !Calibrating && (stereo || page==Page.Explore);
            var console=new Pose(panelOrigin+menu*Vector3.forward*ConsoleDepth,menu);
            var center=left.WorldToViewportPoint(console.position);
            bool wasRecall=recall;
            recall=worldMenu && !handDrag && (center.z<.28f || center.x<-.20f || center.x>1.20f ||
                center.y<-.20f || center.y>1.20f || Vector3.Dot(console.position-head.position,menu*Vector3.forward)<.28f);
            a.Shift=b.Shift=ready?Vector2.zero:(page==Page.Guide || (page==Page.Home && !Dialog && !settings && !showStats && !stereo))?Vector2.left*Mathf.Max(0,viewport.x*.5f-475)*(page==Page.Guide?.82f:1.04f):Vector2.zero;
            aim=worldMenu?EyePoint(left,head.position+head.rotation*Vector3.forward*ConsoleDepth):delta*900;
            rightAim=worldMenu && stereo?EyePoint(right,head.position+head.rotation*Vector3.forward*ConsoleDepth):aim;
            if(stereo && worldMenu && !recall)
            {
                var ray=new Ray(head.position,head.rotation*Vector3.forward);
                if(new Plane(menu*Vector3.forward,console.position).Raycast(ray,out float eyeDistance))
                {
                    aim=EyePoint(left,ray.GetPoint(eyeDistance));
                    rightAim=EyePoint(right,ray.GetPoint(eyeDistance));
                }
            }
            if(recall)
            {
                if(!wasRecall){recallRotation=head.rotation;ResetDwell();}
                var look=Quaternion.Inverse(recallRotation)*head.rotation*Vector3.forward;
                aim=rightAim=new Vector2(look.x,look.y)*700;
            }
            offscreen=page==Page.Explore && LabPolicy.Outside((live && !stereo?source:left).WorldToViewportPoint(model.Root.position));
            float reach=stereo?.76f:.94f;
            float unit=2*ConsoleDepth/(viewport.y*left.projectionMatrix.m11);
            a.Anchor(left,console,worldMenu,unit);
            a.Begin(stereo,0,scale,reach); b.Begin(stereo,1,scale,reach);
            if(ready){DiscoveryUI(a);if(stereo && !worldMenu)DiscoveryUI(b);}
            else {Draw(a);if(stereo && !worldMenu)Draw(b);}
            ReadHands();
            bool visible=streamA.ShowTip;
            bool second=streamB.ShowTip;
            if(visible)visible=ProjectHand(hands,streamA,leftHand,rightHand,out finger);
            if(!visible)finger=Vector2.positiveInfinity;
            if(second)second=ProjectHand(otherHand,streamB,leftB,rightB,out otherFinger);
            if(!second)otherFinger=Vector2.positiveInfinity;
            InputStep(w);
            // Labels read final constrained poses after this frame's input.
            if(!ready)DrawAnchors(a,left);
            if(!ready && stereo)DrawAnchors(b,right);
            DrawSignals(a,leftHand,leftB,aim,visible,second);
            if(stereo)DrawSignals(b,rightHand,rightB,rightAim,visible,second);
            Ambience();
        }
        Vector2 EyePoint(Camera cam,Vector3 world)=>Vector2.Scale((Vector2)cam.WorldToViewportPoint(world)-Vector2.one*.5f,viewport);
        Vector2 Across(Vector2 p,Camera from,Camera to)
        {
            if(!worldMenu || recall)return p;
            var ray=from.ViewportPointToRay(p/viewport+Vector2.one*.5f);
            var plane=new Plane(menu*Vector3.forward,panelOrigin+menu*Vector3.forward*ConsoleDepth);
            return plane.Raycast(ray,out float d)?EyePoint(to,ray.GetPoint(d)):p;
        }
        void DrawSignals(LabHud hud,Vector2[] first,Vector2[] other,Vector2 sight,bool visible,bool second)
        {
            if(trace!=null && trace.Failed)hud.Label(new Vector2(0,125),"Écriture interrompue",245,32,true);
            if(recall && ready)hud.Label(new Vector2(0,-100),L("Recentrer","Recenter"),230,60,true);else if(recall)hud.Label(new Vector2(0,-100),hover==Command.Aim?"• Replacer le menu •":"Replacer le menu",230,60,true);
            if(grip.Phase==GripPhase.Interrupted && handDrag)hud.Label(new Vector2(0,90),"Suivi interrompu • objet maintenu",350,38,true);
            else if(handDrag && (streamA.Estimated || streamB.Estimated))hud.Label(new Vector2(0,90),"Paume seule • débit suspendu",350,38,true);
            else if(!ready && Now<feedbackUntil)hud.Label(new Vector2(0,90),"Sélection",114,34,true);
            hud.DrawHand(0,visible?hands:null,first,pinch.Held,intentA.Pending,(grip.Owner&1)!=0,streamA.ShowTip,streamA.Left);
            hud.DrawHand(1,second?otherHand:null,other,secondPinch.Held,intentB.Pending,(grip.Owner&2)!=0,streamB.ShowTip,streamB.Left);
            hud.End(hover,dwell.Progress,AimEnabled && !touchDrag,sight,Now<feedbackUntil?feedback:Command.None);
        }
        Command MenuHit(Vector2 p)
        {
            if(recall)return Mathf.Abs(p.x)<=120 && Mathf.Abs(p.y+100)<=35?Command.Aim:Command.None;
            return a.Hit(p);
        }
        readonly Vector2[] leftB=new Vector2[21],rightB=new Vector2[21];
        bool ProjectHand(HandBench track,HandStream stream,Vector2[] l,Vector2[] r,out Vector2 point)
        {
            point=default;
            var points=track.Landmarks;
            if((live && !stereo) || tier!=LabTier.Spatial)
            {
                points.CopyTo(l,0);
                if(stereo)points.CopyTo(r,0);
            }
            else
            {
                var projection=track.SampleProjection.Value;
                var pose=track.CapturePose.Value;

                for(int i=0;i<points.Length;i++)
                {
                    var p=i==8?(ready?stream.DisplayTip:stream.Tip):WorldGrip.Unproject(points[i],track.JointZ[i]*handCalibration,projection,pose);
                    if(i==8 && (left.WorldToViewportPoint(p).z<.045f || (stereo && right.WorldToViewportPoint(p).z<.045f)))return false;
                    l[i]=left.WorldToViewportPoint(p);
                    if(stereo)r[i]=right.WorldToViewportPoint(p);
                }
            }
            point=LabHud.IndexPoint(l,viewport);
            return float.IsFinite(point.x) && float.IsFinite(point.y);
        }
        Command Hit(Vector2 p)
        {
            var hit=MenuHit(p);if(ready)return hit;
            if(hit!=Command.None || Modal || space.Falling || page!=Page.Explore || !model.Root.gameObject.activeSelf) return hit;
            var physical=BenchHit(p);
            if(physical!=Command.None)return physical;
            var cam=live && !stereo?source:left;
            var uv=cam.WorldToViewportPoint(model.Root.position);
            Vector2 center=Vector2.Scale(new Vector2(uv.x-.5f,uv.y-.5f),viewport);
            float radius=.5f*viewport.y*cam.projectionMatrix.m11*.36f*zoom/Mathf.Max(.05f,uv.z);
            if(uv.z<=.05f || Vector2.Distance(p,center)>=radius) return Command.None;
            if(live && !stereo && space.TryObservedPoint(p/viewport+Vector2.one*.5f,out var real,out _) &&
                source.WorldToViewportPoint(real).z+.36f*zoom+.05f<uv.z && !handDrag) return Command.None;
            return Command.Specimen;
        }
        void InputStep(float w)
        {
            Pointer pointer=Pointer.current;
            var screen=Touchscreen.current;
            if(screen!=null && (screen.primaryTouch.press.isPressed || screen.primaryTouch.press.wasPressedThisFrame || screen.primaryTouch.press.wasReleasedThisFrame))
                pointer=screen;
            // A complete short contact can arrive between two LateUpdate ticks.
            bool down=pointer!=null && pointer.press.isPressed;
            bool quickTap=screen!=null && screen.primaryTouch.press.wasReleasedThisFrame &&
                screen.primaryTouch.press.wasPressedThisFrame;
            if(ignorePress)
            {
                ignorePress=down;
                if(down) return;
            }
            if(down || touchDrag || workshopTouch || quickTap || (pointer!=null && pointer.press.wasPressedThisFrame))
            {
                var pixel=pointer!=null?pointer.position.ReadValue():Vector2.zero;
                var p=(pixel-new Vector2(Screen.width,Screen.height)*.5f-(stereo?(pixel.x<w?a.Center:b.Center):Vector2.zero))/scale;
                if(stereo && pixel.x>=w)p=Across(p,right,left);
                if(WorkshopDrag(p,down))return;
                hover=Hit(p);
                if(!touchDrag) { Cancel("touch"); touchDrag=true; Press(hover,p); }
                else if(down) Drag(p);
                if(!down) { touchDrag=false; Release(); }
                suppressUntil=Now+.7f;
                return;
            }
            if(WorkshopHands())return;
            BothHands();
            Command gaze=AimEnabled && Now>=suppressUntil ? MenuHit(aim) : Command.None;
            hover=modality.Hands?PrimaryHover():gaze;
            if(!handDrag)grip.Hover(hover!=Command.None);
            if(AimEnabled && Now>=suppressUntil && gaze==Command.None)gazeReady=true;
            if(dwell.Step(gazeReady?(int)gaze:0,Time.unscaledDeltaTime))
            {
                Debug.Log($"[Lab] input=gaze target={gaze}");
                Activate(gaze);ResetDwell();
            }
        }
        void Press(Command id,Vector2 p)
        {
            last=p;
            if(id!=Command.None) Debug.Log($"[Lab] input={(handDrag?"hand":"touch")} target={id}");
            if(id==Command.Specimen) { selected=true; grab=tool; Pick(p); Chime(true); DescribePart(); BeginPart(p); }
            else if(IsCargo(id))BeginCargo(id);
            else if(id>=Command.TubeA && id<=Command.TubeC){Activate(id);sliding=true;}
            else if(id!=Command.None) Activate(id);
        }
        void Drag(Vector2 p)
        {
            Vector2 dp=Vector2.ClampMagnitude(p-last,90);
            last=p;
            if(sliding){SlideTo(p);return;}
            if(cargoIndex>=0){DragCargo(p);return;}
            if(dragPart)
            {
                var item=model.Organelle(part);
                float depthPart=left.WorldToViewportPoint(item.position).z;
                MovePart(item.position+head.rotation*(Vector3)dp*(2*depthPart/(viewport.y*left.projectionMatrix.m11)));
                return;
            }
            if(grab==Command.Rotate) spin=Quaternion.Euler(-dp.y*.38f,-dp.x*.38f,0)*spin;
            if(grab==Command.Move && !space.Placed)
            {
                float depth=Mathf.Max(.2f,left.WorldToViewportPoint(model.Root.position).z);
                offset+=Quaternion.Inverse(origin.rotation)*head.rotation*(Vector3)dp*(2*depth/(viewport.y*left.projectionMatrix.m11));
            }
            if(grab==Command.Scale) zoom=Mathf.Clamp(zoom+dp.y*.003f,.48f,1.4f);
        }

        bool reducedMotion,hideTeacher;
        void Activate(Command id)
        {
            Debug.Log($"[Lab] activate={id}");
            if(ready){if(!opening && id!=Command.None)KeySound(id);DiscoveryClick(id);return;}TraceEvent("activate",id);KeySound(id);
            if(id==Command.Motion){reducedMotion=!reducedMotion;PlayerPrefs.SetInt("motion39",reducedMotion?1:0);return;}
            if(id==Command.Mentor){hideTeacher=!hideTeacher;PlayerPrefs.SetInt("teacher39",hideTeacher?1:0);return;}
            if(id==Command.Validation){OpenValidation();return;}
            if(id==Command.TestClick){testClicks++;Chime(true);return;}
            if(id==Command.Home && Validation){if(handDrag)Cancel("exit");CloseValidation();}
            if(permissionPending || CourseCommand(id)) return;
            if(id==Command.Phone || id==Command.Headset)
            {
                split=id==Command.Headset;

                Request();
                if(offline && !permissionPending) Navigate(Page.Home);
                return;
            }
            if(id==Command.Swap)
            {
                swapHands=!swapHands;
                PlayerPrefs.SetInt("swapHands15",swapHands?1:0);PlayerPrefs.Save();
                if(hands)hands.Swap=otherHand.Swap=swapHands;
                Cancel("swap"); return;
            }
            if(id==Command.Close) { options=tools=settings=showStats=false; return; }
            if(id==Command.Options) { options=true; return; }
            if(id==Command.Tools) { tools=true; return; }
            if(id==Command.Settings) { settings=true; return; }
            if(id==Command.Stats) { options=settings=tools=false; showStats=true; return; }

            if(id is Command.Place or Command.Drop or Command.ToggleMode or Command.Probe or Command.Learn or
                Command.Move or Command.Scale or Command.Rotate or Command.Center or Command.Fact)
                options=tools=false;
            if(SpatialCommand(id)) return;
            switch(id)
            {
                case Command.Aim: menuReset=true; Cancel("aim"); break;
                case Command.Focus:
                    autofocus=!autofocus;
                    manager.autoFocusRequested=autofocus;
                    Debug.Log($"[Lab] autofocus requested={autofocus} enabled={manager.autoFocusEnabled}");
                    break;
                case Command.ExitLesson:
                    confirmUntil=Now+7; break;
                case Command.Home: Navigate(Page.Home); break;
                case Command.Nearer: SetDistance(-.15f); break;
                case Command.Farther: SetDistance(.15f); break;
                case Command.Guide: Navigate(Page.Guide); break;
                case Command.Allow:
                case Command.Retry:
                    if(split && !Authorized()) { Navigate(Page.Guide); break; }
                    retryAt=0; retries=0; StopSession(); Request(); break;
                case Command.Offline: failed=false; permissionStart=0; offline=true; split=false; Navigate(Page.Home); break;
                case Command.Change: animal=!animal; model.Show(animal); fact=0; ResetModel(); break;
                case Command.Quality: fast=!fast; break;
                case Command.Split: split=!split; break;


                case Command.Pause: Navigate(Page.Pause); break;
                case Command.Resume: Navigate(Page.Explore); break;
                case Command.Center:
                    Cancel("recenter");distance=1.45f;offset=Vector3.zero;spin=Quaternion.identity;zoom=1;
                    selected=false;tool=wantHands?Command.Move:Command.Rotate;needCenter=true;break;
                case Command.MR: case Command.VR: case Command.MRHands: case Command.VRHands:
                    mr=!split && !offline && Authorized() && (id==Command.MR || id==Command.MRHands);
                    wantHands=id==Command.MRHands || id==Command.VRHands;
                    ResetModel();
                    wasSpatial=false; recoveries=0;tool=wantHands?Command.Move:Command.Rotate;
                    Navigate(Page.Explore);
                    break;
                case Command.Specimen: selected=true; Pick(aim); break;
                case Command.Rotate: case Command.Move: case Command.Scale: tool=id; selected=true; break;
                case Command.Smaller: zoom=Mathf.Max(.48f,zoom-.15f); break;
                case Command.Bigger: zoom=Mathf.Min(1.4f,zoom+.15f); break;
                case Command.Fact: fact=(fact+1)%3; break;
                case Command.Turn: spin=Quaternion.Euler(0,30,0)*spin; break;
                case Command.Left: offset=LabPolicy.Limit(offset-Vector3.right*.1f); break;
                case Command.Right: offset=LabPolicy.Limit(offset+Vector3.right*.1f); break;
                case Command.Up: offset=LabPolicy.Limit(offset+Vector3.up*.08f); break;
                case Command.Down: offset=LabPolicy.Limit(offset-Vector3.up*.08f); break;
            }
        }
        void ResetModel()
        {
            ResetBench();space.Clear(); distance=1.45f; zoom=1; spin=Quaternion.identity; offset=Vector3.zero; selected=false; tool=Command.Rotate;
        }
        static void Button(LabHud h,Command cmd,string name,float x,float y,float width,bool active=false) =>
            h.Put(cmd,name,x,y,width,66,25,active?Accent:Tile,active);
    }
}


