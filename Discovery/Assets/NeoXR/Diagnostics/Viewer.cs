using UnityEngine;

namespace NeoXR.Diagnostics
{
    public sealed class Viewer
    {
        static readonly string[] Names={"Écart pupillaire · mm","Écart des lentilles · mm","Hauteur · mm","Zone visible · %","Champ vertical · °","Largeur écran · mm"};
        static readonly float[] Low={52,52,-7,65,38,115}, High={76,80,7,100,90,190};
        readonly float[] v={63,64,0,92,62,157};
        int parameter;
        public float Eye=>v[0]*.0005f;
        public float Fov=>v[4];
        public string Label=>Names[parameter]+"    "+v[parameter].ToString("F0");
        public string Profile=>$"Manuel {v[0]} / {v[1]} mm  Y {v[2]}  {v[3]}%  {Fov}°  W {v[5]}";
        public Viewer()
        {
            float dpi=Screen.dpi;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity=player.GetStatic<AndroidJavaObject>("currentActivity");
                using var resources=activity.Call<AndroidJavaObject>("getResources");
                using var metrics=resources.Call<AndroidJavaObject>("getDisplayMetrics");
                dpi=metrics.Get<float>("xdpi");
            }
            catch(System.Exception e){Debug.LogWarning(e.Message);}
#endif
            float width=Screen.width*25.4f/dpi;
            if(width>=115 && width<=190) v[5]=Mathf.Round(width);
            for(int i=0;i<v.Length;i++) v[i]=Mathf.Clamp(PlayerPrefs.GetFloat("viewer."+i,v[i]),Low[i],High[i]);
        }
        public void Next()=>parameter=(parameter+1)%v.Length;
        public void Adjust(int delta)
        {
            v[parameter]=Mathf.Clamp(v[parameter]+delta,Low[parameter],High[parameter]);
            PlayerPrefs.SetFloat("viewer."+parameter,v[parameter]);
        }
        public static Rect Window(int side,Vector2 screen,Rect safe,float width,float lens,float height,float percent)
        {
            float px=screen.x/width;
            float half=screen.x*.5f;
            float inset=Mathf.Max(safe.xMin,screen.x-safe.xMax);
            float distance=Mathf.Min(lens*.5f*px,half-inset-1);
            float y=Mathf.Clamp(screen.y*.5f+height*px,safe.yMin+1,safe.yMax-1);
            float w=Mathf.Min(distance,half-inset-distance)*percent*.01f;
            float h=Mathf.Min(y-safe.yMin,safe.yMax-y)*percent*.01f;
            return new Rect(half+side*distance-w,y-h,2*w,2*h);
        }
        internal void Apply(Camera cam,LabHud hud,int side)
        {
            Vector2 screen=new Vector2(Screen.width,Screen.height);
            Rect r=Window(side,screen,Screen.safeArea,v[5],v[1],v[2],v[3]);
            hud.Center=r.center-screen*.5f; hud.Size=r.size;
            cam.rect=new Rect(r.position/screen,r.size/screen);
            cam.aspect=r.width/r.height;
            cam.projectionMatrix=Matrix4x4.Perspective(Fov,cam.aspect,cam.nearClipPlane,cam.farClipPlane);
        }
    }
}
