using UnityEngine;

namespace NeoXR.Diagnostics
{
    // One dose is 10 simulated mL. Clinical scale is independent of XR magnification.
    internal struct BathLedger
    {
        internal const float Dose=10;
        internal float Ml,Milligrams;
        internal float Concentration=>Ml>0?Milligrams/Ml:0;
        internal void Add(float doseFraction,float gramsPerLitre)
        {
            if(doseFraction<=0)return;
            float delta=doseFraction*Dose;
            Ml+=delta;Milligrams+=delta*gramsPerLitre;
        }
    }

    internal static class BenchRules
    {
        public const float Top=-.4825f,Half=.185f,Radius=.056f;
        public static readonly Vector3 Rim=new(.445f,-.322f,1.39f);
        public static Vector3 Rack(int i)=>new(.665f+i*.165f,Top+Half,1.47f);
        public static bool Pour(Vector3 mouth,Vector3 axis)
        {
            return VesselProfile.Tube.CanPour(mouth,axis,Rim,Vector3.up,.139f,0,false,out _,out _,out _);
        }
        public static bool Allows(int kind,float channelY)=>kind==0 || (kind==1 && Mathf.Abs(channelY)<.055f);
        // The membrane is a section in the specimen's own XY plane. Constrain
        // probes to this section and test the swept path, including fast drags.
        public static Vector3 Transport(int kind,Vector3 from,Vector3 to,out int result)
        {
            result=0;
            to=new Vector3(Mathf.Clamp(to.x,-.35f,.35f),Mathf.Clamp(to.y,-.222f,.222f),-.078f);
            float side=from.x<0?-1:1;
            float contact=kind==2?.087f:.054f;
            if(to.x*side<contact)
            {
                float t=Mathf.InverseLerp(from.x,to.x,0);
                if(!Allows(kind,Mathf.Lerp(from.y,to.y,t)))
                {
                    to.x=contact*side;
                    result=-1;
                }
                else if(to.x*side<0)result=1;
            }
            return to;
        }
    }

    public sealed partial class LabSpecimen
    {
        internal readonly Transform[] Tubes=new Transform[3],Cargo=new Transform[3],Liquid=new Transform[3];
        internal Transform Basin,Stream,Bath,Film;
        internal bool InteractiveMembrane;
        Material aqueous;
        Transform Fluid(string name,Transform parent)
        {
            var go=Finish(name,parent);
            go.GetComponent<MeshRenderer>().sharedMaterial=aqueous;
            return go.transform;
        }
        void BuildBench()
        {
            aqueous=new Material(Resources.Load<Shader>("Solution"));
            for(int i=0;i<3;i++)
            {
                var color=i==0?Blue:i==1?Jade:Violet;
                var tube=Tubes[i]=Module("Tube",Room.transform);
                Module("Paroi",tube,default,true);
                var glass=tube.gameObject.AddComponent<CapsuleCollider>();
                glass.radius=BenchRules.Radius;glass.height=2*BenchRules.Half;glass.isTrigger=true;
                var lip=new GameObject("Anchor_Lip").transform;
                lip.SetParent(tube,false);lip.localPosition=V(0,.174f);
                var grip=new GameObject("Anchor_Grip").transform;grip.SetParent(tube,false);
                tube.localPosition=BenchRules.Rack(i);
                Rod(Vector3.zero,V(0,.257f),.048f,color,24);
                Liquid[i]=Fluid("Solution",tube);
                Liquid[i].localPosition=Vector3.down*.16f;
                levels[i]=new FluidSurface(Liquid[i],color);
                Ball(Vector3.zero,Vector3.one*(i==2?.051f:.033f),i==0?Blue:i==1?Violet:Gold);
                Cargo[i]=Finish("Sonde "+i,Root).transform;
                Cargo[i].gameObject.SetActive(false);
            }
            Basin=Module("Cuve",Room.transform);
            Module("ParoiCuve",Basin,default,true);
            Anchor(Basin,"Anchor_Transfer",Vector3.zero);
            var capture=Basin.gameObject.AddComponent<BoxCollider>();
            capture.size=V(.274f,.144f,.274f);capture.center=Vector3.down*.072f;capture.isTrigger=true;
            Basin.localPosition=BenchRules.Rim;
            Rod(V(0,-.144f),V(0,-.05f),.137f,Blue,24);
            Bath=Fluid("Bain",Basin);
            Bath.gameObject.SetActive(false);
            Rod(Vector3.zero,Vector3.down,.012f,Blue,14,.59f);
            Stream=Fluid("Versement",Room.transform);
            // Assisted channel on the lower inner wall bridges the liquid to the lip.
            Rod(Vector3.zero,Vector3.up,.006f,Blue,8);
            Film=Fluid("Canal de transfert",Room.transform);
            Film.gameObject.SetActive(false);
            Stream.gameObject.SetActive(false);
        }
    }

    public sealed partial class LabDirector
    {
        readonly Vector3[] landing=new Vector3[3];
        readonly bool[] falling=new bool[3];
        readonly float[] fallSpeed=new float[3];
        readonly bool[] emptied=new bool[3];
        readonly string[] observations=new string[3];
        int lastLesson=-1,trial=-1,previousTrial=-1,lastContact;
        BathLedger bath;
        int sourceTube=-1;
        float Fill=>Mathf.Clamp01(bath.Ml/(BathLedger.Dose*(Validation?3:1)));
        readonly float[] poured=new float[3];
        readonly VesselProfile vessel=VesselProfile.Tube;
        double lastTubeStamp=-1;
        bool flowing;
        bool Transport=>P.index==2 && P.stage==Stage.Practice && inspect==0 && !frozen && P.answer<0;
        bool PracticeBench=>page==Page.Explore && !Modal && P.stage==Stage.Practice && inspect==0 && P.index<=2;
        static readonly string[] Names={"O2","Na+","Particule"};
        static readonly string[] Passage={"O₂ traverse la bicouche.","Na+ traverse le canal ouvert.",""};
        void DrawAnchors(LabHud hud,Camera eye)
        {
            if(page!=Page.Explore || Modal || model==null)return;
            if(diagnostic)hud.Label(new Vector2(0,viewport.y*.398f),diagnosticLine,Mathf.Min(viewport.x*.94f,860),54,true);
            if(!PracticeBench)return;
            if(flowing && tubeIndex>=0)
            {
                var point=PanelShift(eye,model.Basin.position);
                hud.Label(point+new Vector2(99,15),$"{bath.Ml:0.0} mL  •  {bath.Concentration:0.#} g/L",173);
                return;
            }
            for(int i=0;i<3;i++)
            {
                if(P.index==2 && P.answer>=0)break;
                var obj=P.index<2?model.Tubes[i]:model.Cargo[i];
                Vector3 world=P.index<2?obj.position+obj.up*.184f+model.Room.transform.up*.055f:obj.position;
                var uv=eye.WorldToViewportPoint(world);
                if(uv.z<.08f)continue;
                var pos=Vector2.Scale(viewport,(Vector2)uv-Vector2.one*.5f);
                if(P.index==2)
                    hud.Label(pos+Vector2.right*(obj.localPosition.x>0?68:-68),Names[i],83);
                else
                {
                    float width=Mathf.Clamp(viewport.y*eye.projectionMatrix.m11*.075f/uv.z,54,94);
                    hud.Label(pos,course.Task.choices[i],width);
                    if(!Collecting && tubeIndex<0 && observations[i]!=null)hud.Label(pos+Vector2.up*29,observations[i],width,26);
                }
            }
            if(P.index<2)
            {
                var pos=PanelShift(eye,model.Basin.position);
                if(tubeIndex>=0 && !emptied[tubeIndex] && grab==Command.Move)
                {
                    float tilt=Vector3.Angle(model.Tubes[tubeIndex].up,model.Room.transform.up);
                    hud.Label(pos+Vector2.up*26,flowing?$"{bath.Ml:0.0} mL":tilt<vessel.Start(poured[tubeIndex])?"Incline vers 45°":"Vise la cuve",176);
                }
                else hud.Label(pos+Vector2.up*26,bath.Ml>.001f?$"{bath.Ml:0.0} mL   •   {bath.Concentration:0.#} g/L":"Cuve",bath.Ml>.001f?183:60);
            }
        }
        void ResetBench()
        {
            SuspendPour();
            sourceTube=-1;bath=default;trial=previousTrial=-1;cargoIndex=tubeIndex=-1;
            model.Bath.gameObject.SetActive(false);
            for(int i=0;i<3;i++)
            {
                model.Tubes[i].SetLocalPositionAndRotation(BenchRules.Rack(i),Quaternion.identity);
                falling[i]=emptied[i]=false;poured[i]=0;
                model.Liquid[i].localScale=Vector3.one;
                model.Liquid[i].gameObject.SetActive(true);
                model.Cargo[i].localPosition=new Vector3(.244f,(1-i)*.155f,-.078f);
            }
        }
        void BenchTick()
        {
            if(lastLesson!=P.index)
            {
                lastLesson=P.index;ResetBench();
                System.Array.Clear(observations,0,3);
            }
            bool probes=PracticeBench && P.index==2 && P.answer<0;
            if(model.InteractiveMembrane!=probes)
            {
                model.InteractiveMembrane=probes;
                for(int i=0;i<3;i++)model.Cargo[i].gameObject.SetActive(probes);
                lastVisual=-1;
            }
            if(page!=Page.Explore)return;
            float dt=Mathf.Min(.05f,Time.unscaledDeltaTime);
            for(int i=0;i<3;i++)
            {
                if(!falling[i] || tubeIndex==i)continue;
                var item=model.Tubes[i];
                fallSpeed[i]=Mathf.Min(1.7f,fallSpeed[i]+9.81f*dt);
                var p=item.localPosition;
                p=Vector3.MoveTowards(p,new Vector3(landing[i].x,p.y,landing[i].z),dt*1.7f);
                p.y=Mathf.MoveTowards(p.y,landing[i].y,fallSpeed[i]*dt);
                item.localPosition=p;
                item.localRotation=Quaternion.RotateTowards(item.localRotation,Quaternion.identity,dt*430);
                if(p==landing[i] && Quaternion.Angle(item.localRotation,Quaternion.identity)<.05f)falling[i]=false;
            }
            if(diagnostic && Now>=diagnosticAt)
            {
                diagnosticAt=Now+.2f;
                string Info(HandBench h,HandStream stream,PinchIntent intent)=>!h?"–":$"{(h.IsLeft?"G":"D")} {stream.Quality:P0}  pince {h.Contact.Strength:P0} {(intent.Pending?"appui":"")}  {h.LastInferenceMs:F0} ms";
                diagnosticLine=$"{metrics.Fps:F0} fps • max {metrics.WorstMs:F0} ms • {(modality.Hands?"Mains":AimEnabled?"Visée":"Toucher")} • {grip.Phase} {grip.Owner} {grab} • perte {grip.LostSeconds(Now)*1000:F0} ms • âge {(handDrag?appliedAge:0):F0} ms\nA {Info(hands,streamA,intentA)}     B {Info(otherHand,streamB,intentB)}";
            }
        }
        void MoveTube(Pose target,float dt)=>PlaceTube(target,dt,true);
        void PlaceTube(Pose target,float dt,bool fresh)
        {
            var room=model.Room.transform;
            var p=room.InverseTransformPoint(ClearHead(target.position,.28f));
            var axis=room.InverseTransformDirection(target.rotation*Vector3.up);
            var reach=axis*.18f;
            var height=.185f*Mathf.Abs(axis.y)+.057f*Mathf.Sqrt(Mathf.Max(0,1-axis.y*axis.y));
            p.y=Mathf.Max(p.y,BenchRules.Top+height);
            // Conservative capsule support above the base, rim and adjacent glassware.
            for(int j=-2;j<=2;j++)
            {
                var point=p+reach*(j*.5f);
                float floor=BenchRules.Top;
                if(NearXZ(point,BenchRules.Rim,.20f))floor=BenchRules.Rim.y;
                if(NearXZ(point,new Vector3(0,0,1.45f),.45f))floor=Mathf.Max(floor,-.425f);
                if(NearXZ(point,new Vector3(-.86f,0,1.61f),.33f))floor=.45f;
                if(floor>BenchRules.Top)p.y+=Mathf.Max(0,floor+.06f-point.y);
                for(int k=0;k<3;k++)
                {
                    if(k==tubeIndex)continue;
                    var d=point-model.Tubes[k].localPosition;
                    if(Mathf.Abs(d.y)>.235f)continue;
                    d.y=0;
                    if(d.sqrMagnitude<.112f*.112f)
                        p+=(d.sqrMagnitude<.00001f?Vector3.back:d.normalized)*(.112f-d.magnitude);
                }
            }
            heldItem.SetPositionAndRotation(room.TransformPoint(p),target.rotation);
            var receiver=model.Basin;
            bool aligned=vessel.CanPour(p+axis*.174f,axis,receiver.localPosition,receiver.localRotation*Vector3.up,
                .139f,poured[tubeIndex],flowing,out var lip,out var tilt,out var threshold);
            if(!fresh)
            {
                // Intermediate rendering cannot start or advance a transfer.
                if(flowing && !aligned)SuspendPour();
                else if(flowing)
                {
                    model.Stream.localPosition=lip;
                    var scale=model.Stream.localScale;
                    scale.y=lip.y-receiver.localPosition.y+.144f-.094f*Fill;
                    model.Stream.localScale=scale;TransferFilm(lip,scale.x);
                }
                return;
            }
            bool wrongBath=Collecting && !NewCase && trial<0 && tubeIndex!=E.NextBath;
            if(wrongBath && aligned)Tell("Vérifie l’étiquette. Utilise le bain prévu.");
            // In a graded observation one solute concentration must stay fixed.
            // The independent diagnostic bench accepts mixtures of the three stocks.
            if(!Validation && sourceTube>=0 && sourceTube!=tubeIndex)
            {
                wrongBath=true;
                if(aligned)Tell("Termine le premier bain ou rince la cuve.");
            }
            float rate=!wrongBath && aligned && !emptied[tubeIndex] && grab==Command.Move?vessel.Rate(tilt,threshold):0;
            if(rate<=0)lastTubeStamp=-1;
            float before=poured[tubeIndex];
            float amount=VesselProfile.Transfer(before,rate,dt);
            poured[tubeIndex]=amount;
            flowing=amount>before && amount<1;
            model.Stream.gameObject.SetActive(flowing);model.Film.gameObject.SetActive(flowing);
            trace?.Add($"{Now:F4}\tliquid\t{tubeIndex}\t{tilt:F1}\t{threshold:F1}\t{aligned}\t{flowing}\t{amount-before:F5}\t{amount:F5}");
            if(amount<=before)return;
            sourceTube=tubeIndex;
            bath.Add(amount-before,(P.index==1?Biology.Sugar:Biology.Salt)[tubeIndex]);
            float width=Mathf.Sqrt(rate/vessel.MaxRate);
            model.Stream.localPosition=lip;
            if(flowing)TransferFilm(lip,width);
            model.Stream.localScale=new Vector3(width,lip.y-receiver.localPosition.y+.144f-.094f*Fill,width);
            model.Liquid[tubeIndex].localScale=new Vector3(1,1-amount,1);
            // One independent bath per experiment. Keep its bottom fixed.
            model.Bath.localPosition=Vector3.down*(.144f*(1-Fill));
            model.Bath.localScale=new Vector3(1,Fill,1);
            model.Bath.gameObject.SetActive(true);
            if(amount<1)return;
            model.Liquid[tubeIndex].gameObject.SetActive(false);
            emptied[tubeIndex]=true;
            TraceEvent("pour",heldId);
            if(!Validation)ObserveBath(tubeIndex);
        }
        void TransferFilm(Vector3 lip,float width)
        {
            var tube=model.Tubes[tubeIndex];
            var inward=tube.localPosition+tube.localRotation*Vector3.up*.174f-lip;
            var basePoint=lip+inward*.19f-tube.localRotation*Vector3.up*.327f;
            var delta=lip-basePoint;
            var film=model.Film;
            film.localPosition=basePoint;
            film.localRotation=Quaternion.FromToRotation(Vector3.up,delta.normalized);
            film.localScale=new Vector3(width,delta.magnitude,width);
        }
        void SuspendPour()
        {
            flowing=false;lastTubeStamp=-1;
            model.Stream.gameObject.SetActive(false);model.Film.gameObject.SetActive(false);
        }
        static bool NearXZ(Vector3 p,Vector3 center,float radius)
        {
            p.y=center.y;
            return (p-center).sqrMagnitude<radius*radius;
        }
        void ReleaseTube(bool cancel)
        {
            if(cancel)
            {
                SuspendPour();
                falling[tubeIndex]=false;
                tubeIndex=-1;
                return;
            }
            SuspendPour();
            int i=tubeIndex;
            var p=model.Tubes[i].localPosition;
            bool safe= Mathf.Abs(p.x)<1.31f && Mathf.Abs(p.z-1.52f)<.48f &&
                !NearXZ(p,BenchRules.Rim,.22f) && !NearXZ(p,new Vector3(0,0,1.45f),.46f) &&
                !NearXZ(p,new Vector3(-.86f,0,1.61f),.34f);
            for(int j=0;j<3;j++)
                if(j!=i && (NearXZ(p,BenchRules.Rack(j),.13f) ||
                    NearXZ(p,falling[j]?landing[j]:model.Tubes[j].localPosition,.13f)))safe=false;
            p.y=BenchRules.Top+BenchRules.Half;
            if(!safe){falling[i]=false;tubeIndex=-1;TraceEvent("unsupported",heldId);return;}
            landing[i]=p;
            fallSpeed[i]=0;falling[i]=true;tubeIndex=-1;
        }
        void ObserveBath(int sample)
        {
            if(!WetLab)return;
            if(Collecting){RecordBath(sample,tubeIndex>=0);return;}
            int before=trial>=0?trial:P.answer>=0?P.answer:previousTrial;
            if(!Validation && !course.CanAdvance)Activate(Command.One+sample);
            previousTrial=before;trial=sample;
            comparing=false;elapsed=0;lastVisual=-1;
            observations[sample]=sample==0?"entrée":sample==1?"équilibre":"sortie";
            Tell(course.Task.choices[sample]+"   •   "+course.Task.results[sample]);
            Debug.Log($"[Lab] solution={sample} lesson={P.index}");
        }
        void BeginCargo(Command id)
        {
            cargoIndex=(int)id-(int)Command.Oxygen;
            lastContact=0;
            Tell(Names[cargoIndex]+"   •   Essaie de franchir la membrane.");
        }
        void DragCargo(Vector2 p)
        {
            var ray=left.ViewportPointToRay(p/viewport+Vector2.one*.5f);
            var plane=new Plane(model.Root.forward,model.Cargo[cargoIndex].position);
            if(plane.Raycast(ray,out float d))MoveCargo(ray.GetPoint(d));
        }
        void MoveCargo(Vector3 world)
        {
            var obj=model.Cargo[cargoIndex];
            obj.localPosition=BenchRules.Transport(cargoIndex,obj.localPosition,model.Root.InverseTransformPoint(world),out int result);
            if(result==0 || result==lastContact)return;
            if(!Validation){
                int bit=1<<(cargoIndex*2+(result>0?1:0));
                if((E.crossings & bit)==0){
                    E.crossings|=bit;
                    store.Save(P,"sonde",Names[cargoIndex]+(result>0?" traverse":" bloquée"));
                }
            }
            lastContact=result;
            Tell(result>0?Passage[cargoIndex]:cargoIndex==1?"Na+ bloqué. Essaie le canal central.":"Particule trop grande. Quelle autre voie permettrait son entrée ?");
            Chime(result>0);
            Debug.Log($"[Lab] probe={cargoIndex} passage={result}");
        }
    }
}
