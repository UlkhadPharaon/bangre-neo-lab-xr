using UnityEngine;

namespace NeoXR.Diagnostics
{
    public sealed partial class LabSpecimen
    {
        Material atelier,borosilicate;
        Transform stageScreen;
        // A fixed dark field isolates the assay from the window mullions.
        // Built once as a single batched mesh, all markings lie behind the work zone.
        Transform Backplate(Transform room)
        {
            const float z=3.44f;
            var p=V(0,.193f,z);
            Rod(p,p+V(0,0,.067f),1.214f,0x302634,80);
            for(int k=0;k<7;k++)
            {
                var mid=p+V(0,0,-.002f*k-.005f);
                Rod(mid,mid+V(0,0,.001f),1.17f-.154f*k,
                    k==0?0x101936:k==1?0x13203B:k==2?0x142641:k==3?0x172B47:k==4?0x1A304A:k==5?0x1D354E:0x1F3A53,72);
            }
            Hoop(p-V(0,0,.023f),1.185f,.024f,Brass,80,true);
            Hoop(p-V(0,0,.023f),1.081f,.009f,0x4A96A1,80,true);
            for(int i=0;i<72;i++)
            {
                float a=i*Mathf.PI/36;
                var axis=V(Mathf.Cos(a),Mathf.Sin(a),0);
                Box(p+axis*1.124f-V(0,0,.022f),V(i%6==0?.061f:.022f,.011f,.008f),
                    i%6==0?Cyan:Brass,Quaternion.Euler(0,0,i*5));
            }
            return Finish("Champ de lecture",room).transform;
        }
        Transform projection,guide,portrait,gesture,mouth,rack;
        readonly Transform[] trees=new Transform[8];
        readonly Transform[] lamps=new Transform[7];
        Transform Module(string id,Transform parent,Vector3 pos=default,bool transparent=false)
        {
            var go=Object.Instantiate(Resources.Load<GameObject>("Atelier/"+id),parent,false);
            go.name=id;
            go.GetComponent<MeshRenderer>().sharedMaterial=transparent?borosilicate:atelier;
            go.transform.localPosition=pos;
            return go.transform;
        }
        GameObject BuildHall()
        {
            atelier=new Material(Resources.Load<Shader>("Cour")){enableInstancing=true};
            atelier.SetTexture("_Surface",Resources.Load<Texture2D>("Grain"));
            borosilicate=new Material(Resources.Load<Shader>("Borosilicate"));
            var room=new GameObject("Cour des sciences").transform;
            architecture=Anchor(room,"Galerie",Vector3.zero);
            Module("Oculus",architecture);
            stageScreen=Backplate(room);
            int j=0;
            for(int i=0;i<12;i++)
            {
                var bay=Module("Travee",architecture);
                bay.localRotation=Quaternion.Euler(0,30*i,0);
                Bay(bay,i);
                if(i==6){Module("Seuil",bay);continue;}
                if(i%3!=0)trees[j++]=Module("Jardin",bay);
                
                if(i==0 || i==3 || i==9)Module("Flacons",bay,V(i%2==0?-.38f:.24f,-.481f,4.27f));
            }
            Module("Paillasse",room,V(0,-1.49f,1.52f));
            var scope=Decor("Optique",room,V(-.86f,BenchRules.Top,1.61f));
            var stage=new GameObject("Anchor_Slide").transform;
            stage.SetParent(scope,false);stage.localPosition=V(.134f,.318f);
            rack=Decor("Portoir",room,V(.83f,BenchRules.Top,1.47f));
            for(int k=0;k<3;k++)Anchor(rack,"Logement "+(k+1),BenchRules.Rack(k)-rack.localPosition);
            projection=Module("Progression",room,V(0,-.43f,1.45f));
            projection.localScale=V(.86f,.805f,.86f);
            for(int i=0;i<lamps.Length;i++)
            {
                float a=(i-3)*.245f;
                Ball(Vector3.zero,V(.012f,.006f,.012f),Cyan,null,8);
                lamps[i]=Finish("Jalon "+(i+1),room).transform;
                lamps[i].localPosition=V(.26f*Mathf.Sin(a),-.432f,1.45f-.26f*Mathf.Cos(a));
            }
            guide=new GameObject("Awa").transform;guide.SetParent(room,false);
            guide.localPosition=V(1.68f,-.4825f,2.14f);
            guide.localScale=Vector3.one*1.43f;
            guide.localRotation=Quaternion.Euler(0,32,0);
            Module("Socle",guide);
            Module("Awa",guide);
            Module("Dossier",guide,V(.208f,.1f));
            portrait=Module("Visage",guide,V(0,.43f));
            gesture=Module("Geste",guide,V(-.208f,.1f));
            mouth=Module("Sourire",portrait,V(0,.045f,-.095f));
            return room.gameObject;
        }
        internal void Present(bool welcome,bool wet,bool teach,bool speak,int complete,bool economy,bool reduce)
        {
            static void Visible(Transform t,bool show){if(t.gameObject.activeSelf!=show)t.gameObject.SetActive(show);}
            Visible(projection,welcome);
            Visible(stageScreen,!welcome);
            Visible(guide,teach);
            Visible(rack,wet);
            Visible(Basin,wet);
            for(int i=0;i<3;i++)Visible(Tubes[i],wet);
            for(int i=0;i<7;i++)Visible(lamps[i],i<complete);
            foreach(var tree in trees)Visible(tree,!economy);
            if(reduce){
                projection.localRotation=portrait.localRotation=gesture.localRotation=Quaternion.identity;
                mouth.localScale=Vector3.one;return;
            }
            float t=Time.unscaledTime;
            if(welcome)projection.localRotation=Quaternion.Euler(0,t*9,0);
            if(!teach)return;
            portrait.localRotation=Quaternion.Euler(2*Mathf.Sin(1.9f*t),4*Mathf.Sin(1.1f*t),-3);
            gesture.localRotation=Quaternion.Euler(0,0,speak?6+6*Mathf.Sin(3*t):0);
            mouth.localScale=V(1,speak?1.5f+.64f*Mathf.Sin(27*t):1,1);
        }
    }
}

