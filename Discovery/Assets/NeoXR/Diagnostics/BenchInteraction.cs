using UnityEngine;
namespace NeoXR.Diagnostics
{
    public sealed partial class LabSpecimen
    {
        Transform slide;
        public Transform Organelle(int id)=>id==1?nucleus:mitochondria;
        public Vector3 PartCenter(int id)=>Organelle(id).TransformPoint(id==1?V(-.052f,.027f,-.095f):Mito(0));
        public void ShowSlide(int sample,Vector3 position)
        {
            if(sample<0){if(slide)slide.gameObject.SetActive(false);return;}
            if(!slide)
            {
                Box(Vector3.zero,V(.23f,.012f,.095f),Cyan);
                Ball(V(0,.012f,0),V(.043f,.014f,.043f),Red);
                slide=Finish("Préparation",Room.transform).transform;
            }
            slide.gameObject.SetActive(true);slide.localPosition=position;
        }
        public int PartAt(Ray ray)
        {
            float closest=.094f;
            int result=0;
            for(int i=-1;i<5;i++)
            {
                Vector3 center=i<0?nucleus.TransformPoint(V(-.052f,.027f,-.095f)):mitochondria.TransformPoint(Mito(i));
                Vector3 rel=center-ray.origin;
                float delta=Vector3.Cross(rel,ray.direction).magnitude/Root.lossyScale.x;
                if(Vector3.Dot(rel,ray.direction)>0 && delta<closest){result=i<0?1:2;closest=delta;}
            }
            return result;
        }
    }
    public sealed partial class LabDirector
    {
        int prepared=-1,part;
        bool sliding,dragPart;
        Vector3 slidePosition;
        readonly Vector3 stagePoint=new(-.726f,-.1645f,1.61f);
        Vector3 TubePoint(int i)=>model.Tubes[i].localPosition+Vector3.up*.09f;
        bool WetLab=>(!Collecting || trial<0) && P.index<2 && P.stage==Stage.Practice && !frozen && inspect==0;
        bool Over(Vector2 p,Vector3 local,float radius)
        {
            Vector3 screen=left.WorldToViewportPoint(model.Room.transform.TransformPoint(local));
            if(screen.z<.1f)return false;
            var point=Vector2.Scale(viewport,new Vector2(screen.x-.5f,screen.y-.5f));
            return Vector2.Distance(point,p)<viewport.y*left.projectionMatrix.m11*.5f*radius/screen.z;
        }
        Command BenchHit(Vector2 point)
        {
            var ray=left.ViewportPointToRay(point/viewport+Vector2.one*.5f);
            if(Transport)
            {
                int near=-1;
                float best=float.PositiveInfinity;
                for(int i=0;i<3;i++)
                {
                    var rel=model.Cargo[i].position-ray.origin;
                    float d=Vector3.Cross(rel,ray.direction).magnitude;
                    if(Vector3.Dot(rel,ray.direction)>0 && d<.071f*zoom && d<best){best=d;near=i;}
                }
                if(near>=0)return Command.Oxygen+near;
            }
            if(!WetLab)return Command.None;
            int tubeHit=-1;
            float distance=float.PositiveInfinity;
            for(int i=0;i<3;i++)
            {
                var tube=model.Tubes[i];
                var local=new Ray(tube.InverseTransformPoint(ray.origin),tube.InverseTransformDirection(ray.direction));
                if(new Bounds(Vector3.zero,new Vector3(.154f,.43f,.154f)).IntersectRay(local,out float entry) && entry<distance)
                {tubeHit=i;distance=entry;}
            }
            if(tubeHit>=0)return Command.TubeA+tubeHit;
            if(Over(point,new Vector3(-.82f,.01f,1.61f),.207f))return Command.Microscope;
            return Command.None;
        }
        void ClearSlide()
        {
            prepared=-1;sliding=false;model.ShowSlide(-1,default);
        }
        void SelectTube(int sample)
        {
            if(!WetLab)return;
            prepared=sample;
            slidePosition=TubePoint(sample)+Vector3.up*.16f;
            model.ShowSlide(sample,slidePosition);
            string concentration=course.Task.choices[sample];
            Tell(concentration+"   •   Dépose la lame ou sélectionne le microscope à gauche.");
            Chime(true);
        }
        void Examine()
        {
            if(!WetLab || prepared<0){Tell("Choisis d’abord un tube à droite.");return;}
            int sample=prepared;
            prepared=-1;sliding=false;
            model.ShowSlide(sample,stagePoint);
            ObserveBath(sample);
            model.ShowSlide(sample,stagePoint);
        }
        void SlideTo(Vector2 p)
        {
            var ray=left.ViewportPointToRay(p/viewport+Vector2.one*.5f);
            var plane=new Plane(model.Room.transform.forward,model.Room.transform.TransformPoint(stagePoint));
            if(!plane.Raycast(ray,out var t))return;
            slidePosition=model.Room.transform.InverseTransformPoint(ray.GetPoint(t));
            model.ShowSlide(prepared,slidePosition);
        }
        void FinishSlide()
        {
            if(!sliding)return;
            sliding=false;handDrag=false;
            if(Vector3.Distance(slidePosition,stagePoint)<.215f)Examine();
            else if(prepared>=0)SelectTube(prepared);
        }
        void BeginPart(Vector2 point)
        {
            dragPart=false;
            if(inspect!=2)return;
            var ray=left.ViewportPointToRay(point/viewport+Vector2.one*.5f);
            part=model.PartAt(ray);
            if(part==0)return;
            fact=part;
            dragPart=true;

            Tell(part==1?"Noyau   /   Glisse-le vers le centre de la cellule.":"Mitochondries   /   Replace le groupe dans le cytoplasme.");
        }
        void MovePart(Vector3 world)
        {
            var item=model.Organelle(part);
            item.localPosition=Vector3.ClampMagnitude(model.Root.InverseTransformPoint(world),.55f);
        }
        void DropPart()
        {
            if(!dragPart)return;
            dragPart=false;
            var item=model.Organelle(part);
            if(item.localPosition.magnitude<.106f)
            {
                item.localPosition=Vector3.zero;
                Tell(part==1?"Noyau replacé   •   Il contient l’essentiel de l’ADN.":"Mitochondries replacées   •   Production d’ATP.");
                Chime(true);
            }
        }
#if UNITY_EDITOR
        internal void TestBench()
        {
            SelectTube(0);
            SlideTo(Vector2.Scale(viewport,(Vector2)left.WorldToViewportPoint(model.Room.transform.TransformPoint(stagePoint))-Vector2.one*.5f));
            sliding=true;FinishSlide();
            if(!course.Correct)throw new System.Exception("Échec de dépôt sur la platine");
            TestTap(Command.Inspect);TestTap(Command.Inspect);
            var center=left.WorldToViewportPoint(model.PartCenter(1));
            BeginPart(Vector2.Scale(viewport,(Vector2)center-Vector2.one*.5f));
            if(!dragPart || part!=1)throw new System.Exception("Échec de sélection du noyau");
            MovePart(model.Root.position+Vector3.right*.025f);
            DropPart();
            if(model.Organelle(1).localPosition!=Vector3.zero)throw new System.Exception("Échec de remise en place");
            TestTap(Command.Inspect);UseTestProfile();
        }
#endif
    }
}
