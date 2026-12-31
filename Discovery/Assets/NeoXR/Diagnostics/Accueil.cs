using UnityEngine;
using UnityEngine.UI;
namespace NeoXR.Diagnostics
{
    public sealed partial class LabDirector
    {
        CanvasGroup opening;
        float brandStart; RawImage logo;
        AudioSource roomTone, underscore;
        int musicLevel;
        static AudioClip Studio(string title)=>Resources.Load<AudioClip>("Listening/"+title);
        void FadeLayer(AudioSource layer,float target){
            if(target>0 && !layer.isPlaying)layer.Play();
            float dt=Mathf.Min(.08f,Time.unscaledDeltaTime);
            float tau=target<layer.volume?.13f:.72f;
            layer.volume=Mathf.Lerp(layer.volume,target,1-Mathf.Exp(-dt/tau));
            if(target==0 && layer.volume<.001f && layer.isPlaying)layer.Pause();
        }
        AudioClip signature,air;
        void OpenBrand(Transform canvas)
        {
            var panel=new GameObject("Signature",typeof(RectTransform),typeof(CanvasGroup),typeof(Image));
            panel.transform.SetParent(canvas,false);
            var rect=(RectTransform)panel.transform;
            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.sizeDelta=Vector2.zero;
            opening=panel.GetComponent<CanvasGroup>();opening.blocksRaycasts=false;
            panel.GetComponent<Image>().color=Color.white;
            var mark=new GameObject("Bangré NeoLab",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            logo=mark;mark.transform.SetParent(rect,false);
            mark.texture=Resources.Load<Texture2D>("Marque");
            mark.uvRect=new Rect(.06f,.21f,.88f,.63f);
            float w=Mathf.Min(Screen.width*.65f,Screen.height*.72f);
            mark.rectTransform.sizeDelta=new Vector2(w,w*.63f/.88f);
            brandStart=-1;
            signature=Studio("logo");air=Studio("score");
            musicLevel=PlayerPrefs.GetInt("musicLevel",1);
            underscore=left.gameObject.AddComponent<AudioSource>();
            underscore.playOnAwake=false;underscore.loop=true;underscore.volume=0;underscore.clip=Studio("bed");
            roomTone=left.gameObject.AddComponent<AudioSource>();roomTone.playOnAwake=false;
            roomTone.volume=0;roomTone.loop=true;roomTone.clip=air;
        }
        static AudioClip Soundscape(bool launch)
        {
            const int rate=24000;
            int length=launch?32400:96000;
            var data=new float[length];
            var rand=new System.Random(827);
            float filter=0;
            for(int i=0;i<length;i++)
            {
                float t=i/(float)rate;
                if(launch)
                {
                    float Bell(float delay,float pitch){
                        float q=t-delay;
                        if(q<=0)return 0;
                        float a=6.283185f*pitch*q;
                        return Mathf.Sin(a)*Mathf.Min(1,q*52)*Mathf.Exp(-6*q)+.13f*Mathf.Sin(2.61f*a)*Mathf.Exp(-14*q);
                    }
                    data[i]=.41f*(Bell(0,329.63f)+Bell(.132f,493.88f)+Bell(.246f,739.99f));
                }
                else
                {
                    filter=.955f*filter+.045f*((float)rand.NextDouble()-.5f);
                    float envelope=Mathf.Min(1,Mathf.Min(t,4-t)*16);
                    data[i]=(.056f*Mathf.Sin(6.283185f*73.5f*t)+filter*.65f)*envelope;
                }
            }
            var clip=AudioClip.Create(launch?"Ouverture":"Ventilation",length,1,rate,false);
            clip.SetData(data,0);return clip;
        }
        void Ambience()
        {
            if(opening){
                if(brandStart<0){brandStart=Now;if(P.volume>0)sound.PlayOneShot(signature,P.volume);}
                float t=Now-brandStart;
                if(page!=Page.Guide || permissionPending || t>=4.5f){
                    opening.gameObject.SetActive(false);Destroy(opening.gameObject);opening=null;
                }else {float reveal=Mathf.SmoothStep(0,1,t/.8f);logo.color=new Color(1,1,1,reveal);logo.transform.localScale=Vector3.one*(reducedMotion?1:.9f+.1f*Mathf.SmoothStep(0,1,t/1.5f));opening.alpha=1-Mathf.SmoothStep(0,1,(t-3.75f)/.75f);}
            }
            bool quiet=opening || paused || page==Page.Cooling || page==Page.Pause || musicLevel==0;
            float level=quiet?0:(musicLevel==1?.25f:.45f);
            if(speech.isPlaying && speech.volume>0)level*=.38f;
            bool study=page==Page.Explore;
            FadeLayer(roomTone,study?0:level);
            FadeLayer(underscore,study?level*.76f:0);
        }
    }
}


