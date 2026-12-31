using UnityEngine;
namespace NeoXR.Diagnostics
{
    internal static class Biology
    {
        // One impermeant solute per bath. Reference concentration is expressed
        // as the equivalent g/L of that same solute, so molar factors cancel.
        public static readonly float[] Salt={3,8,12},Sugar={50,100,200};
        public static float WaterFlux(float inside,float outside,float water=1,float reflection=1)=>
            Mathf.Clamp01(water)*Mathf.Clamp01(reflection)*(inside-outside);
        public static float Volume(int sample,float t,bool plant=false,float reference=0)
        {
            if(sample<0)return 1;
            var bath=plant?Sugar:Salt;
            float inside=reference>0?reference:bath[1];
            float ratio=WaterFlux(inside,bath[sample])/inside;
            // Bounded early response, not an equilibrium or lysis prediction.
            return 1+Mathf.Clamp(ratio*.55f,plant?-.40f:-.31f,plant?.20f:.36f)*Mathf.Clamp01(t);
        }
        // Find the closest available bath on the requested side of the reference.
        public static bool MeetsBathGoal(int sample,bool plant,float inside,bool influx)
        {
            var bath=plant?Sugar:Salt;
            if(sample<0 || sample>=bath.Length)return false;
            float gap=WaterFlux(inside,bath[sample])*(influx?1:-1);
            if(gap<=0)return false;
            foreach(float concentration in bath){
                float candidate=WaterFlux(inside,concentration)*(influx?1:-1);
                if(candidate>0 && candidate<gap)return false;
            }
            return true;
        }
        public static float Height(int mode,float t)
        {
            t=Mathf.Clamp01(t);
            return mode==0?3*t*(1-t):mode==1?1-Mathf.Exp(-5*t):0;
        }
        public static float DNA(int step,float t)=>step==1?1+Mathf.Clamp01(t):step==2 && t>=1?1:2;
        public static string Transcribe(string template)
        {
            var r=template.ToCharArray();
            for(int i=0;i<r.Length;i++)r[i]=r[i] switch{'A'=>'U','T'=>'A','C'=>'G','G'=>'C',_=>throw new System.ArgumentException()};
            return new string(r);
        }
        public static char Translate(string codon)
        {
            const string bases="UCAG",code="FFLLSSSSYY**CC*WLLLLPPPPHHQQRRRRIIIMTTTTNNKKSSRRVVVVAAAADDEEGGGG";
            if(codon.Length!=3)throw new System.ArgumentException();
            int k=0;
            foreach(char c in codon){int i=bases.IndexOf(c);if(i<0)throw new System.ArgumentException();k=4*k+i;}
            return code[k];
        }
    }
    public sealed partial class LabSpecimen
    {
        // Static pieces share immutable meshes. The pool only changes transforms during a run.
        readonly Transform[] pieces=new Transform[80];
        readonly MeshFilter[] filters=new MeshFilter[80];
        readonly Mesh[] shapes=new Mesh[34];
        int used,shown;
        void BuildExperiments()
        {
            int[] palette={Blue,Red,Gold,Violet,Jade,Ivory,Glass,Cyan,0xA6E35B,Dark};
            void Bake(int slot)
            {
                var go=Finish("Forme "+slot,Root);
                shapes[slot]=go.GetComponent<MeshFilter>().sharedMesh;
                go.SetActive(false);
            }
            for(int i=0;i<palette.Length;i++)
            {
                Ball(Vector3.zero,Vector3.one,palette[i],null,16);Bake(i);
                Box(Vector3.zero,Vector3.one,palette[i]);Bake(10+i);
            }
            Hoop(Vector3.zero,1,.065f,Cyan,36,true);Bake(20);
            Hoop(Vector3.zero,1,.074f,Brass,32,true);Bake(21);
            for(int i=-7;i<=7;i++)
            {
                foreach(int side in new[]{-1,1})
                {
                    if(Mathf.Abs(i)<=3)continue;
                    Ball(V(side*.023f,i*.035f),Vector3.one*.016f,Jade,null,8);
                    for(int tail=-1;tail<=1;tail+=2)
                        Link(V(side*.017f,i*.035f+tail*.006f),V(side*.002f,i*.035f+tail*.007f),.0032f,Gold);
                }
            }
            Bake(22);
            for(int i=0;i<64;i++)
            {
                for(int j=0;j<16;j++)
                {
                    Vector3 Point(int h,int k)
                    {
                        float angle=h*Mathf.PI/32,r=k/16f;
                        return V(Mathf.Cos(angle)*r,Mathf.Sin(angle)*r,(.118f+.55f*r*r)*Mathf.Sqrt(1-r*r));
                    }
                    var p=Point(i,j);var q=Point(i+1,j);var r=Point(i+1,j+1);var t=Point(i,j+1);
                    Face(p,t,r,q,Red);
                    p.z*=-1;q.z*=-1;r.z*=-1;t.z*=-1;
                    Face(p,q,r,t,0xF05264);
                }
            }
            Bake(23);Micrograph(Bake);
            for(int i=0;i<pieces.Length;i++)
            {
                var obj=new GameObject("Élément "+i,typeof(MeshFilter),typeof(MeshRenderer));
                pieces[i]=obj.transform;pieces[i].SetParent(Root,false);
                filters[i]=obj.GetComponent<MeshFilter>();
                var renderer=obj.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows=false;obj.SetActive(false);
            }
        }
        void Part(int shape,Vector3 p,Vector3 size,float angle=0)
        {
            var t=pieces[used];
            if(!t.gameObject.activeSelf)t.gameObject.SetActive(true);
            if(filters[used].sharedMesh!=shapes[shape])filters[used].sharedMesh=shapes[shape];
            t.localPosition=p;t.localScale=size;t.localRotation=Quaternion.Euler(0,0,angle);
            used++;
        }
        void Dot(int type,Vector3 pos,float radius)=>Part(type,pos,Vector3.one*radius);
        void Line(Vector3 a,Vector3 b,int type=5,float w=.009f)
        {
            Part(type+10,(a+b)*.5f,V((a-b).magnitude,w,w));
            pieces[used-1].localRotation=Quaternion.FromToRotation(Vector3.right,b-a);
        }
        void Border(float w,float h,int col=8)
        {
            for(int j=-1;j<=1;j+=2)
            {
                Part(10+col,V(0,j*h),V(2*w,.016f,.035f));
                Part(10+col,V(j*w,0),V(.016f,2*h,.035f));
            }
        }
        void Chrom(Vector3 center,float length,float split,bool paired,int col,float ratio=.5f)
        {
            for(int j=-1;j<=1;j+=2)
            {
                if(!paired && j==1)break;
                Vector3 s=center+V(j*split,0);
                float k=paired?.021f:0;
                var a=s+V(k,j*length*ratio);var b=s-V(k,j*length*(1-ratio));
                Part(col==0?30:31,(a+b)*.5f,V(.03f,(a-b).magnitude,.025f));
                pieces[used-1].localRotation=Quaternion.FromToRotation(Vector3.up,a-b);
                Dot(2,s+V(0,0,-.012f),.013f);
            }
        }
        public void Simulate(int lesson,int step,int choice,float time,int inspect,float reference=0)
        {
            used=0;
            float t=Mathf.SmoothStep(0,1,time);
            int mode=choice;
            bool hold=mode<0;
            cell.SetActive(inspect>0);
            dna.SetActive(inspect==0 && lesson==9 && mode==2);
            if(inspect>0)
            {
                nucleus.localPosition=V(inspect==2?-.18f:0,inspect==2?.065f:0,inspect==2?-.13f:0);
                mitochondria.localPosition=V(inspect==2?.137f:0,inspect==2?-.025f:0,inspect==2?-.115f:0);
            }
            else if(lesson<=1)
            {
                bool plant=lesson==1;
                if(hold && step==1)mode=plant?2:0;
                float volume=Biology.Volume(mode,hold?1:t,plant,reference);
                float initial=step==1?Biology.Volume(plant?2:0,1,plant):1;
                if(!hold && step==1)volume=Mathf.Lerp(initial,Biology.Volume(mode,1,plant),t);
                float scale=Mathf.Pow(volume,1f/3);
                if(plant)
                {
                    Border(.32f,.205f);
                    Part(25,V(0,0,.03f),V(.293f,.188f,.056f)*scale);
                    Part(26,V(.016f,0,-.043f),V(.211f,.135f,.062f)*scale);
                    Dot(3,V(-.191f*scale,.07f,-.087f),.04f);
                }
                else
                {
                    Part(23,Vector3.zero,V(.225f,.195f,.32f)*scale);
                    if(mode==2)
                        for(int i=0;i<14;i++)
                        {
                            float a=i*Mathf.PI/7;
                            Dot(1,V(Mathf.Cos(a)*.22f,Mathf.Sin(a)*.19f)*scale,.027f*t);
                        }
                }
                for(int i=0;i<16;i++)
                {
                    float a=i*Mathf.PI/8;
                    float k=Mathf.Repeat(time*1.6f+i*.37f,1);
                    float change=hold?0:Biology.Volume(mode,1,plant,reference)-initial;
                    // Water crosses both ways. The imbalance represents net transport.
                    if(i%8<(change>0?6:change<0?2:4))k=1-k;
                    Part(24,V(Mathf.Cos(a)*(.16f+.217f*k),Mathf.Sin(a)*(.11f+.154f*k),-.166f),Vector3.one*.0145f,360*k+i*31);
                }
            }
            else if(lesson==2 || lesson==4)
            {
                Part(22,Vector3.zero,Vector3.one);
                Part(27,Vector3.zero,V(1,lesson==4 && mode==0 ? .9f+.23f*Mathf.Sin(t*Mathf.PI*2) : 1,1));
                if(lesson==2)
                {
                    if(mode>=0 || !InteractiveMembrane)
                    {
                        float x=mode==2?-.24f+.48f*t:.24f-(mode==1?.48f:.145f)*t;
                        Dot(2,V(x,0,-.08f),.055f);
                        if(mode>0)Dot(21,V(x,0,-.08f),.08f);
                    }
                }
                else
                {
                    for(int j=0;j<5;j++)
                    {
                        int dir=j<3?-1:1;
                        float travel=mode==0?Mathf.Clamp01(2*t-(j<3?0:1)):mode==2 && j==0?-t:0;
                        float start=mode==2 && j==0?.22f:dir*.22f;
                        Dot(j<3?2:3,V(start-dir*.44f*travel,(j<3?j-1:j-3.5f)*.065f,-.098f),.025f);
                    }
                    if(mode==0 && t<.5f)Dot(8,V(-.11f,-.134f),.033f);
                }
            }
            else if(lesson==3)
            {
                Border(.29f,.21f,6);Part(32,Vector3.zero,Vector3.one);
                if(mode!=2)
                {
                    float h=.11f+.263f*Biology.Height(mode,t);
                    Part(10,V(0,-.19f+h*.5f),V(.154f,h,.065f));
                    for(int j=-1;j<=1;j+=2)Line(V(j*.085f,-.19f),V(j*.085f,.22f));
                    Line(V(-.085f,-.19f),V(.085f,-.19f),4,.018f);
                }
                for(int i=0;i<14;i++)Dot(2,V(Mathf.Sin(i*3.3f)*(.05f+(mode==1?0:.2f*t)),-.13f+Mathf.Cos(i)*.042f,-.07f),.009f);
            }
            else if(lesson<8)
            {
                const string seq="AUGCCUUAA";
                string codon=mode==0?"CAU":mode==1?"UAA":"CCC";
                for(int i=0;i<9;i++)
                {
                    float x=(i-4)*.071f;
                    if(lesson==5)
                    {
                        Dot("AUGC".IndexOf(seq[i]),V(x,.118f),.03f);
                        if(i>=3*(step+(mode==(step==0?1:step==1?0:2)?t:0)))continue;
                    }
                    char b=lesson==7 && !hold && i>=3 && i<6?codon[i-3]:seq[i];
                    Dot("AUGC".IndexOf(b),V(x,-.084f),.028f);
                    Line(V(x-.032f,-.113f),V(x+.032f,-.113f),4);
                }
                if(lesson==5)Dot(21,V(-.28f+.07f*(3*step+2*t),.012f),.072f);
                else
                {
                    int n=lesson==6?step+(mode==(step==0?1:step==1?0:2)?1:0):1;
                    Part(28,V((Mathf.Min(n,2)-1)*.205f,0,.057f),Vector3.one);
                    float y=.043f+(n==3?.125f*t:0);
                    if(n>=1)Dot(2,V(-.054f,y),.052f);
                    if(lesson==6?n>=2:hold || Biology.Translate(codon)!='*')
                    {
                        Dot(lesson==7 && mode==0?1:3,V(.054f,y),.052f);
                        Line(V(-.054f,y),V(.054f,y));
                    }
                    if(lesson==6 && n<3)Line(V((n-1)*.205f,-.06f,-.04f),V((n-1)*.205f,.136f,-.04f),4,.018f);
                }
            }
            else if(lesson==8)
            {
                for(int i=0;i<4;i++)
                {
                    bool small=i%2==1;
                    int j=small?1:0;
                    float k=step>j?1:step==j && mode==1-j?t:0;
                    float x=Mathf.Lerp((i-1.5f)*.16f,(small?.17f:-.17f)+(i<2?-.06f:.06f),k);
                    Chrom(V(x,0),small?.205f:.345f,.008f,true,small?3:0,small?.28f:.5f);
                }
            }
            else if(lesson==9)
            {
                if(mode==0)
                {
                    Vector3 last=default;
                    for(int i=0;i<33;i++)
                    {
                        var p=V((i-16)*.02f,Mathf.Sin(i*.61f)*.075f,Mathf.Cos(i*.61f)*.06f);
                        if(i>0)Line(last,p,4,.013f);
                        if(i%5==2)Part(29,p,Vector3.one,20*i);
                        last=p;
                    }
                }
                else if(mode!=2)Chrom(Vector3.zero,.42f,.016f,mode!=1,3);
            }
            else if(lesson<=11)
            {
                bool plant=lesson==11 && mode!=1;
                float split=lesson==11?1:step==2?1:step==1 && mode==0?t:0;
                float divide=lesson==10?step==2 && mode==1?t:0:mode==2?0:t;
                if(plant)
                {
                    Border(.34f,.22f);
                    if(divide>0)Line(V(0,-.22f*divide),V(0,.22f*divide),8,.023f);
                }
                else if(divide<=.01f)Part(20,Vector3.zero,V(.35f,.223f,.22f));
                else for(int j=-1;j<=1;j+=2)Part(20,V(j*.176f,0),V(.174f,.219f,.22f));
                for(int i=0;i<4;i++)
                {
                    float x=lesson==10 && step==0?(i%2==0?1:-1)*.12f*(mode==2?1-t:1):0;
                    float y=(i-1.5f)*.092f;
                    Chrom(V(x,y),.07f,.153f*split,true,i%2==0?0:3);
                    if(divide<.7f)for(int j=-1;j<=1;j+=2)
                        Line(V(.29f*j,0,.02f),V(x+.153f*split*j,y,.02f),5,.003f);
                }
                if(divide>.5f)for(int j=-1;j<=1;j+=2)Part(21,V(j*.159f,0),V(.093f,.183f,.1f));
            }
            else if(lesson==12)
            {
                float q=hold?(step==0?1:2):Biology.DNA(mode,t);
                Line(V(-.32f,-.137f),V(.32f,-.137f),6);
                Line(V(-.32f,.093f),V(.32f,.093f),6);
                Line(V(-.32f,-.137f),V(-.155f,-.137f),4);
                Line(V(-.155f,-.137f),V(.025f,.093f),4);
                Line(V(.025f,.093f),V(.217f,.093f),4);
                Line(V(.217f,.093f),V(.217f,-.137f),4);
                Line(V(.217f,-.137f),V(.32f,-.137f),4);
                Dot(2,V(hold?(step==0?-.28f:.04f):mode==1?-.155f+.18f*t:mode==0?.14f:.217f,-.137f+.23f*(q-1),-.02f),.024f);
            }
            else
            {
                for(int i=0;i<12;i++)
                {
                    Vector3 p=V((i%4-1.5f)*.142f,(i/4-1)*.146f);
                    bool test=i==5;
                    Dot(20,p,.064f);
                    if(test && (mode==0 || mode==2))
                    {
                        for(int j=-1;j<=1;j+=2)Dot(mode==0?1:4,p+V(j*.031f*t,0),.024f);
                    }
                    else if(test)Dot(2,p,.027f);else Part(33,p,Vector3.one*.061f,41*i);
                }
            }
            while(shown>used)pieces[--shown].gameObject.SetActive(false);
            shown=used;
        }
    }
}
