using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace NeoXR.Diagnostics
{
    // ARCore retains ownership of the rear camera. The torch is never restored automatically.
    internal sealed class LabTorch
    {
        readonly ARCameraManager camera;
        bool requested,actual,supported,ready,warm;
        float next,started,failedUntil;
        public LabTorch(ARCameraManager camera) => this.camera=camera;
        public bool Active=>actual || requested;
        public string Label=>actual?(requested?"Light −":"Stopping…"):requested?"Starting…":
            warm?"Cooling":Time.realtimeSinceStartup<failedUntil?"Light failed":
            !ready?"Camera…":supported?"Light +":"No torch";
        public static bool Blocked(int thermal,float forecast)=>thermal>=1 || forecast>=.7f;
        public void Update(float now,bool session,int thermal,float forecast)
        {
            warm=Blocked(thermal,forecast);
            if(!session || !camera || camera.subsystem==null || !camera.subsystem.running)
            {
                if(Active) Stop();
                ready=supported=false;
                return;
            }
            if(warm && requested) Stop();
            if(now<next || (ready && !Active)) return;
            next=now+.4f;
            try
            {
                supported=camera.DoesCurrentCameraSupportTorch();
                actual=camera.currentCameraTorchMode==XRCameraTorchMode.On;
                ready=true;
                if(actual && !requested) Stop();
                if(requested && !actual && now-started>3)
                {
                    failedUntil=now+4;
                    Stop();
                }
            }
            catch(System.Exception e) { Fail(e); }
        }
        public void Toggle()
        {
            if(Active) { Stop(); return; }
            if(!ready || !supported || warm) return;
            try
            {
                camera.requestedCameraTorchMode=XRCameraTorchMode.On;
                requested=true; started=Time.realtimeSinceStartup; next=0;
                Debug.Log("[Lab] torch requested on");
            }
            catch(System.Exception e){ Fail(e); }
        }
        public void Stop()
        {
            if(!Active)return;
            requested=false;
            try
            {
                if(camera && camera.subsystem!=null) camera.requestedCameraTorchMode=XRCameraTorchMode.Off;
            }
            catch(System.Exception e){ Debug.LogWarning("[Lab] torch off "+e.Message); }
            actual=false; next=0;
        }
        void Fail(System.Exception e)
        {
            Stop();
            supported=ready=false;
            failedUntil=next=Time.realtimeSinceStartup+4;
            Debug.LogWarning("[Lab] torch "+e.Message);
        }
    }
}
