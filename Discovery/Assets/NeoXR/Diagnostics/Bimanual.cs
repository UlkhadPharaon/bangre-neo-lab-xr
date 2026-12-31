using UnityEngine;

namespace NeoXR.Diagnostics
{
    public sealed partial class LabDirector
    {
        readonly HandStream streamA=new(),streamB=new();
        readonly PinchIntent intentA=new(),intentB=new();
        float feedbackUntil;
        Command feedback;
        readonly Modality modality=new();
        readonly SpatialGrip grip=new();
        PinchGate secondPinch=>streamB.Pinch;
        Vector2 otherFinger;
        bool swapHands;
        float handCalibration=1;
        Transform heldItem;
        Command heldId;
        int tubeIndex=-1,cargoIndex=-1;
        float appliedAge;
        double processedTubeStamp=-1;
        bool diagnostic;
        string diagnosticLine="";
        float diagnosticAt;

        void ResetDwell()
        {
            gazeReady=false;
            dwell.Step(0,0);
            suppressUntil=Mathf.Max(suppressUntil,Now+.32f);
        }
        bool InView(Vector2 p)=>Mathf.Abs(p.x)<viewport.x*.5f && Mathf.Abs(p.y)<viewport.y*.5f;
        Command PrimaryHover()
        {
            if(handDrag)return heldId;
            if(intentA.Pending)return intentA.Target;
            if(intentB.Pending)return intentB.Target;
            var hit=streamA.CanPoint && InView(finger)?Hit(finger):Command.None;
            return hit!=Command.None?hit:streamB.CanPoint && InView(otherFinger)?Hit(otherFinger):Command.None;
        }
        void ReadHands()
        {
            bool active=wantHands && sessionOn && tier==LabTier.Spatial && (!ready || roomLock.Open);
            
            double now=Time.realtimeSinceStartupAsDouble;
            double startPose=Time.realtimeSinceStartupAsDouble;
            streamA.Read(active?hands:null,handCalibration,now,(grip.Owner&1)!=0);
            streamB.Read(active?otherHand:null,handCalibration,now,(grip.Owner&2)!=0);
            poseMs=(float)((Time.realtimeSinceStartupAsDouble-startPose)*1000);
            if(trace!=null)
            {
                TracePose("A",hands,streamA,ref poseA);
                TracePose("B",otherHand,streamB,ref poseB);
            }
        }
        void BothHands()
        {
            double now=Time.realtimeSinceStartupAsDouble;
            bool first=streamA.CanPoint && InView(finger);
            bool second=streamB.CanPoint && InView(otherFinger);
            if(modality.Step(first || second || handDrag,now,ready?.55:.18))
            {
                gazeReady=false;dwell.Step(0,0);
                if(!modality.Hands)ResetDwell();
                Debug.Log(modality.Hands?"[Lab] modality=hands":"[Lab] modality=head");
            }
            var targetA=intentA.Target;var targetB=intentB.Target;
            bool canStart=Now>=suppressUntil || handDrag;
            var eventA=intentA.Step(streamA,first?Hit(finger):Command.None,finger,first && canStart && (grip.Owner&1)==0);
            var eventB=intentB.Step(streamB,second?Hit(otherFinger):Command.None,otherFinger,second && canStart && (grip.Owner&2)==0);
            if(hands)hands.Pressing=intentA.Pending;
            if(otherHand)otherHand.Pressing=intentB.Pending;
            if(trace!=null && eventA!=PinchEvent.None)TraceEvent("A_"+eventA,eventA==PinchEvent.Press?intentA.Target:targetA);
            if(trace!=null && eventB!=PinchEvent.None)TraceEvent("B_"+eventB,eventB==PinchEvent.Press?intentB.Target:targetB);
            if(!handDrag)
            {
                bool grabA=eventA==PinchEvent.Grab,grabB=eventB==PinchEvent.Grab;
                if(grabA || grabB)
                {
                    bool useB=grabB && (!grabA || streamA.Left);
                    StartGrip(useB?targetB:targetA,useB?intentB.Point:intentA.Point,useB?2:1);
                    if(!(grabA && grabB))return;
                }
                else
                {
                    bool clickA=eventA==PinchEvent.Click,clickB=eventB==PinchEvent.Click;
                    if(!clickA && !clickB)return;
                    bool useB=clickB && (!clickA || streamA.Left);
                    var id=useB?targetB:targetA;
                    var point=useB?intentB.Point:intentA.Point;
                    feedback=id;feedbackUntil=Now+.24f;
                    if(id==Command.Specimen){selected=true;Pick(point);DescribePart();Chime(true);}
                    else if(IsCargo(id)){Tell(Names[(int)id-(int)Command.Oxygen]);Chime(true);}
                    else Activate(id);
                    intentA.Reset();intentB.Reset();gazeReady=false;dwell.Step(0,0);
                    return;
                }
            }
            bool join=(grip.Owner==1 && eventB==PinchEvent.Grab && targetB==heldId) ||
                      (grip.Owner==2 && eventA==PinchEvent.Grab && targetA==heldId);
            ApplyGrip(join,now);
        }
        static bool IsTube(Command id)=>id>=Command.TubeA && id<=Command.TubeC;
        static bool IsCargo(Command id)=>id>=Command.Oxygen && id<=Command.Particle;
        void StartGrip(Command hit,Vector2 point,int owner)
        {
            heldId=hit;handDrag=true;

            GripLimits limits;
            if(IsTube(hit))
            {
                processedTubeStamp=-1;
                tubeIndex=(int)hit-(int)Command.TubeA;
                falling[tubeIndex]=false;heldItem=model.Tubes[tubeIndex];
                limits=new GripLimits(.204f);
                Tell("Soulève le tube et incline son ouverture au-dessus de la cuve.");
            }
            else if(IsCargo(hit))
            {
                BeginCargo(hit);
                heldItem=model.Cargo[cargoIndex];
                limits=new GripLimits(.05f);
            }
            else
            {
                selected=true;Pick(point);DescribePart();BeginPart(point);
                heldItem=dragPart?model.Organelle(part):model.Root;
                limits=dragPart?new GripLimits(.11f):new GripLimits(.35f,.48f,1.4f);
            }
            Chime(true);
            grip.Begin(owner,new Pose(heldItem.position,heldItem.rotation),heldItem.localScale.x,limits,streamA,streamB);
            UpdateOwners();
            TraceEvent("grab",hit);
            Debug.Log($"[Lab] grab={heldId} tracks={owner} role={grab}");
        }
        void UpdateOwners()
        {
            streamA.SetOwned((grip.Owner&1)!=0);
            streamB.SetOwned((grip.Owner&2)!=0);
            if(hands)hands.CanJoin=grip.Limits.Scalable;
            if(otherHand)otherHand.CanJoin=grip.Limits.Scalable;
            if(hands)hands.Gripping=(grip.Owner&1)!=0;
            if(otherHand)otherHand.Gripping=(grip.Owner&2)!=0;
            grab=grip.Owner==3?Command.Scale:(grip.Owner==2?streamB:streamA).Left?Command.Rotate:Command.Move;
        }
        internal static Pose RenderGrip(Pose drawn,Pose goal,float elapsed)
        {
            // Converge only toward a measured goal. A late frame cannot
            // extrapolate, and the last rendered pose is the recovery anchor.
            float t=Mathf.Clamp(elapsed,.001f,.05f);
            float distance=Vector3.Distance(drawn.position,goal.position);
            float angle=Quaternion.Angle(drawn.rotation,goal.rotation);
            float gain=1-Mathf.Exp(-t*Mathf.Lerp(13,36,Mathf.InverseLerp(.003f,.055f,distance)));
            float turn=1-Mathf.Exp(-t*Mathf.Lerp(12,34,Mathf.InverseLerp(2,20,angle)));
            return new Pose(Vector3.MoveTowards(drawn.position,goal.position,Mathf.Min(2.1f*t,distance*gain)),
                Quaternion.RotateTowards(drawn.rotation,goal.rotation,Mathf.Min(420*t,angle*turn)));
        }
        void ApplyGrip(bool join,double now)
        {
            var before=grip.Phase;
            int owner=grip.Owner;
            double gap=grip.LostSeconds(now);
            grip.Step(streamA,streamB,join,now);
            if(trace!=null && grip.Phase!=before)TraceEvent(grip.Phase.ToString(),heldId,gap,owner);
            if(grip.Owner==0)
            {
                bool park=grip.Phase==GripPhase.Cancelled;
                FinishGrip(park,park?(gap>grip.GraceSeconds?"timeout":"openAfterGap"):"openConfirmed",owner);
                return;
            }
            if(owner!=grip.Owner && trace!=null)
                trace.Add($"{Now:F4}\tchange\t{owner}\t{grip.Owner}\t{(grip.Owner==3?"join":gap>grip.GraceSeconds?"peerTimeout":"peerOpen")}");
            UpdateOwners();
            if(grip.Phase==GripPhase.Interrupted || grip.Phase==GripPhase.Recovery ||
               ((grip.Owner&1)!=0 && streamA.Releasing) || ((grip.Owner&2)!=0 && streamB.Releasing))
            {SuspendPour();return;}
            var drawn=new Pose(heldItem.position,heldItem.rotation);
            var target=grip.Owner==3?grip.Result:RenderGrip(drawn,grip.Result,Time.unscaledDeltaTime);
            appliedAge=(float)(1000*(now-(grip.Owner==2?streamB.Stamp:grip.Owner==3?System.Math.Min(streamA.Stamp,streamB.Stamp):streamA.Stamp)));
            if(tubeIndex>=0)
            {
                var hand=grip.Owner==2?streamB:streamA;
                if(appliedAge>160 || hand.Estimated)
                {
                    SuspendPour();
                    if(appliedAge>160){grip.Constrain(new Pose(heldItem.position,heldItem.rotation));return;}
                }
                bool fresh=hand.Stamp!=processedTubeStamp;
                processedTubeStamp=hand.Stamp;
                float dt=lastTubeStamp<0 || hand.Estimated?0:(float)(hand.Stamp-lastTubeStamp);
                if(fresh)lastTubeStamp=hand.Stamp;
                PlaceTube(target,dt,fresh);
                if(hand.Estimated)SuspendPour();
            }
            else if(cargoIndex>=0)MoveCargo(target.position);
            else if(dragPart)
            {
                MovePart(target.position);
                heldItem.rotation=target.rotation;
            }
            else
            {
                zoom=grip.Scale;
                spin=Quaternion.Inverse(origin.rotation)*target.rotation;
                if(grab!=Command.Rotate)
                {
                    Vector3 p=ClearHead(target.position,.12f+grip.Limits.Radius*zoom);
                    var local=Quaternion.Inverse(origin.rotation)*(p-origin.position);
                    if(Mathf.Abs(local.x)<1.41f && Mathf.Abs(local.z-1.52f)<.57f)
                        local.y=Mathf.Max(local.y,-.425f+.35f*zoom);
                    offset=local-Vector3.forward*distance-Vector3.up*.092f;
                    target.position=origin.position+origin.rotation*local;
                }
                heldItem.SetPositionAndRotation(target.position,target.rotation);
                heldItem.localScale=Vector3.one*zoom;
            }
            grip.Constrain(new Pose(heldItem.position,heldItem.rotation));
        }
        Vector3 ClearHead(Vector3 point,float min)
        {
            var d=point-head.position;
            if(d.sqrMagnitude>=min*min)return point;
            return head.position+(d.sqrMagnitude<.00001f?head.rotation*Vector3.forward:d.normalized)*min;
        }
        void EndGrip(bool cancel)=>FinishGrip(cancel,cancel?"cancel":"openConfirmed",grip.Owner);
        void FinishGrip(bool cancel,string reason,int owner)
        {
            cargoIndex=-1;
            if(!handDrag)return;
            trace?.Add($"{Now:F4}\tend\t{heldId}\t{owner}\t{reason}\t{streamA.Status}\t{streamB.Status}\t{streamA.Evidence.State}\t{streamB.Evidence.State}");
            if(tubeIndex>=0)ReleaseTube(cancel);
            if(!cancel)DropPart();
            TraceEvent(cancel?"park":"drop",heldId,0,owner);
            streamA.SetOwned(false);streamB.SetOwned(false);
            intentA.Reset();intentB.Reset();
            grip.Clear(cancel);
            streamA.SetOwned((grip.Owner&1)!=0);
            streamB.SetOwned((grip.Owner&2)!=0);
            if(hands)hands.Gripping=false;
            if(otherHand)otherHand.Gripping=false;
            heldItem=null;heldId=grab=Command.None;
            dragPart=handDrag=false;
            gazeReady=false;dwell.Step(0,0);
        }
    }
}
