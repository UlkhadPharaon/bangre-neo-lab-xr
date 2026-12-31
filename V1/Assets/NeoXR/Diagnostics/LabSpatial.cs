using UnityEngine;
using UnityEngine.XR.ARFoundation;
using static NeoXR.Diagnostics.LabHud;

namespace NeoXR.Diagnostics
{
    public sealed partial class LabDirector
    {
        LabSpace space;
        Viewer viewer;
        Quaternion aligned=Quaternion.identity;
        float invalidUntil,retryAt,diagnoseAt,scanAt;
        int retries;
        bool scanning;
        bool Calibrating=>page==Page.Optics;
        static readonly Vector3 CenterUV=new(.5f,.5f,0);

        void SpatialUpdate(bool spatial)
        {
            if(Calibrating)
            {
                model.Root.SetPositionAndRotation(origin.position+origin.rotation*Vector3.forward*1.8f,origin.rotation);
                model.Root.localScale=Vector3.one*.56f;
            }
            var rot=space.Basis*aligned*spin;
            float height=space.Placed?model.SupportHeight(Quaternion.Inverse(rot)*space.Normal,animal)*zoom:0;
            bool limited=lagging || metrics.Thermal>=1 || metrics.Headroom>=.70f;
            if(LabTorch.Blocked(metrics.Thermal,metrics.Headroom) && space.Layers.Learning) space.Layers.Forget();
            space.Render(live,spatial,model.Root,rot,height,limited,wantHands?hands:null,head,LiveOcclusion.Suspend(metrics.Thermal,metrics.Headroom));
            if(live && grab==Command.Move && space.Placed && !space.Falling &&
               space.Surface(MotionRay(last),out _,out var preview))
            {
                var pose=SurfaceOrientation(preview.rotation*Vector3.up)*spin;
                var extent=model.SupportHeight(Quaternion.Inverse(pose)*(preview.rotation*Vector3.up),animal)*zoom;
                model.Root.SetPositionAndRotation(preview.position+(preview.rotation*Vector3.up)*extent,pose);
            }
            if(Now>=scanAt)
            {
                scanAt=Now+.15f;
                scanning=live && space.Surface(source.ViewportPointToRay(CenterUV),out _,out _);
            }
            Shader.SetGlobalVector("_LabGlow",Now<invalidUntil?new Vector4(1,0,0,0):grab!=Command.None?new Vector4(1,.6f,0,0):
                hover==Command.Specimen?new Vector4(.1f,1,.8f,0):selected?new Vector4(.2f,.4f,.7f,0):Vector4.zero);
            if(Now<diagnoseAt) return;
            diagnoseAt=Now+1;
            string phase=spatial?"tracking":retryAt>0?"restarting":sessionOn?(wasSpatial?"relocalizing":"initializing"):timedOut?"unavailable":"offline";
            metrics.Detail=space.Report+(otherHand && otherHand.enabled?$"\nTrack B {otherHand.Accepted} {otherHand.Milliseconds:F0}ms":"")+"\n"+phase+" "+ARSession.notTrackingReason+" "+(live?"MR":"VR")+(stereo?" stereo":" mono")+" "+grab+" "+(limited?"low":"normal")+" range="+distance.ToString("F2")+" page="+page+" torch="+torch.Label+"\n"+viewer.Profile;
        }
        void Pick(Vector2 p)
        {
            var cam=live && !stereo?source:left;
            var ray=cam.ViewportPointToRay(p/viewport+Vector2.one*.5f);
            fact=inspect>0 || animal?model.Identify(ray):(fact+1)%3;
        }
        void SetDistance(float delta)
        {
            if(space.Placed)
            {
                if(!space.Ready || tier!=LabTier.Spatial) return;
                Vector3 relative=model.Root.position-head.position;
                origin=new Pose(head.position,Quaternion.LookRotation(relative.normalized,head.rotation*Vector3.up));
                spin=Quaternion.Inverse(origin.rotation)*model.Root.rotation;
                distance=relative.magnitude;
                offset=Vector3.zero;
                space.Clear();
            }
            distance=LabPolicy.Distance(distance+delta);
            Debug.Log($"[Lab] model distance={distance:F2}");
        }
        Ray MotionRay(Vector2 p) => (stereo?left:source).ViewportPointToRay(p/viewport+Vector2.one*.5f);
        Quaternion SurfaceOrientation(Vector3 normal)
        {
            var forward=Vector3.ProjectOnPlane(head.rotation*Vector3.forward,normal);
            if(forward.sqrMagnitude<.02f) forward=Vector3.ProjectOnPlane(head.rotation*Vector3.up,normal);
            return Quaternion.LookRotation(forward,normal);
        }
        bool PlaceAt(Ray ray)
        {
            if(!live || space.Falling || !space.Surface(ray,out _,out var pose) || !space.Place(ray)) return false;
            aligned=Quaternion.Inverse(pose.rotation)*SurfaceOrientation(pose.rotation*Vector3.up);
            return true;
        }
        void Release()
        {
            FinishSlide();DropPart();cargoIndex=-1;
            if(grab==Command.Move && space.Placed)
            {
                if(!PlaceAt(MotionRay(last))) invalidUntil=Now+2;
            }
            grab=Command.None;
        }
        bool SpatialCommand(Command id)
        {
            switch(id)
            {
                case Command.Light:
                    space.Layers.Forget();
                    torch.Toggle();
                    break;
                case Command.Learn:
                    if(live && space.Mask && !LabTorch.Blocked(metrics.Thermal,metrics.Headroom)) space.Layers.ToggleView();
                    break;
                case Command.Calibrate: Navigate(Page.Optics); break;
                case Command.Parameter: viewer.Next(); break;
                case Command.Minus: viewer.Adjust(-1); break;
                case Command.Plus: viewer.Adjust(1); break;
                case Command.ToggleMode:
                    mr=false; Cancel(); menuReset=true; suppressUntil=Now+.65f; break;
                case Command.Hands:
                    wantHands=!wantHands; Cancel(); SyncHands(); suppressUntil=Now+.65f; break;
                case Command.Mask: space.ToggleMask(); break;
                case Command.Probe: space.DebugDepth=!space.DebugDepth; showStats=false; break;
                case Command.Shadow: space.Ground=!space.Ground; break;
                case Command.Drop:
                    if(!live || space.Falling || (space.Placed && (!space.Ready || space.Normal.y<.98f))) { invalidUntil=Now+2; break; }
                    bool wasPlaced=space.Placed;
                    var orientation=model.Root.rotation;
                    float height=model.SupportHeight(Quaternion.Inverse(orientation)*Vector3.up,animal)*zoom;
                    if(!space.Drop(model.Root.position-Vector3.up*height,Quaternion.identity)) invalidUntil=Now+2;
                    else if(!wasPlaced) aligned=orientation*Quaternion.Inverse(spin);
                    break;
                case Command.Place:
                    bool spaceWasPlaced=space.Placed;
                    if(PlaceAt(source.ViewportPointToRay(CenterUV)))
                    {
                        if(!spaceWasPlaced) zoom=.55f;
                        selected=true; invalidUntil=0;
                    }
                    else invalidUntil=Now+2;
                    break;
                default: return false;
            }
            return true;
        }
        void Optics(LabHud h)
        {
            for(int i=-4;i<=4;i++)
            {
                h.Put(Command.None,"",i*74,0,2,350,15,Tile);
                h.Put(Command.None,"",0,i*40,630,2,15,Tile);
            }
            h.Put(Command.None,h==a?"GAUCHE    +    Lire 123":"DROITE    +    Lire 123",0,160,365,43,22,Ink,true);
            h.Put(Command.None,"+",0,0,40,40,32,Tile,true);
            Button(h,Command.Parameter,viewer.Label+"    ›",0,252,523);
            Button(h,Command.Minus,"−",-350,252,126);
            Button(h,Command.Plus,"+",350,252,126);
            Button(h,Command.Center,"Recentrer",-200,-247,350);
            Button(h,Command.Home,"Enregistrer",200,-247,350,true);
            h.Put(Command.None,"Change de réglage. Arrête si tu vois double ou si tes yeux fatiguent.",0,-167,660,45,20,Ink);
        }
    }
}
