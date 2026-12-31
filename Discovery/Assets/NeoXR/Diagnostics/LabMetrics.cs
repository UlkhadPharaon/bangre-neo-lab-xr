using System;
using System.IO;
using System.Collections.Concurrent;
using System.Threading;
using UnityEngine;
using UnityEngine.Profiling;

namespace NeoXR.Diagnostics
{
    internal sealed class LabMetrics : IDisposable
    {
        public string Detail="";
        int count;
        long previous;
        float start,worst;
        string path;
        BlockingCollection<string> rows;
        volatile bool failed;
        void Writer()
        {
            try
            {
                using var stream=new StreamWriter(new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.Read));
                foreach(var row in rows.GetConsumingEnumerable())
                {
                    stream.WriteLine(row);
                    stream.Flush();
                }
            }
            catch(Exception) { failed=true; }
        }
        AndroidJavaObject power;
        public int Thermal { get; private set; } = -1;
        float nextForecast;
        bool forecastSupported;
        public float Headroom { get; private set; }=float.NaN;
        public float WorstMs {get;private set;}
        public float Fps { get; private set; }
        public string Panel { get; private set; }="Sampling…";

        public void Start()
        {
            start=Time.realtimeSinceStartup;
            path=Path.Combine(Application.persistentDataPath,"lab-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".txt");
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var version=new AndroidJavaClass("android.os.Build$VERSION");
                if(version.GetStatic<int>("SDK_INT")<29) return;
                forecastSupported=version.GetStatic<int>("SDK_INT")>=30;
                using var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity=player.GetStatic<AndroidJavaObject>("currentActivity");
                power=activity.Call<AndroidJavaObject>("getSystemService","power");
            }
            catch(Exception e) { Debug.LogWarning(e.Message); }
#endif
        }
        public bool Tick(Pose pose,LabTier tier,long frames,HandBench hands,bool save,int recoveries,bool active)
        {
            count++;
            worst=Mathf.Max(worst,Time.unscaledDeltaTime);
            float now=Time.realtimeSinceStartup, elapsed=now-start;
            if(elapsed<1) return false;
            if(power!=null)
            {
                try { Thermal=power.Call<int>("getCurrentThermalStatus"); }
                catch(Exception e) { Debug.LogWarning(e.Message); power.Dispose(); power=null; }
            }
            if(power!=null && forecastSupported && now>=nextForecast)
            {
                nextForecast=now+12;
                try { Headroom=power.Call<float>("getThermalHeadroom",10); }
                catch(Exception) { forecastSupported=false; Headroom=float.NaN; }
            }
            WorstMs=worst*1000;
            Fps=count/elapsed;
            string hand=hands && hands.Available ?
                $"Hand {(hands.IsLeft?"L":"R")}? {hands.Confidence:P0}   {hands.Milliseconds:F0} ms   pinch {hands.Pinched}" :
                hands && hands.enabled ? $"{hands.Stage}   tries {hands.Attempts}   palms {hands.Detected}   late {hands.Stale}   rejected {hands.Rejected}" : "No hand";
            Panel=$"{tier}    {Fps:F1} fps   {1000/Fps:F1} ms   max {worst*1000:F0} ms\n"+
                  $"Camera {(frames-previous)/elapsed:F1} Hz   recoveries {recoveries}   target {Application.targetFrameRate}\n"+
                  $"m {pose.position:F2}   ° {pose.rotation.eulerAngles:F0}\n"+
                  $"{hand}\nUnity {Profiler.GetTotalAllocatedMemoryLong()/1048576} MB   thermal {Thermal} forecast {Headroom:F2}   {SystemInfo.graphicsDeviceType}";
            Panel+="\n"+Detail;
            if(save) Debug.Log("[LabSample] "+Panel.Replace("\n"," | "));
            if(save && !failed)
            {
                if(rows==null)
                {
                    rows=new BlockingCollection<string>(32);
                    new Thread(Writer){IsBackground=true,Name="Lab summaries"}.Start();
                }
                string detail=hands && hands.enabled ? $" accepted={hands.Accepted} tries={hands.Attempts} palms={hands.Detected} rejects={hands.Rejected} late={hands.Stale} direct={hands.Direct} luma={hands.Light:F0} af={hands.Focus}" : "";
                if(!rows.TryAdd($"{DateTime.UtcNow:O} session={active} "+Panel.Replace("\n"," | ")+detail)) failed=true;
            }
            if(failed) Panel+="\nLogging interrupted";
            previous=frames; start=now; count=0; worst=0;
            return true;
        }
        public void Dispose() { rows?.CompleteAdding(); power?.Dispose(); power=null; }
    }
}
