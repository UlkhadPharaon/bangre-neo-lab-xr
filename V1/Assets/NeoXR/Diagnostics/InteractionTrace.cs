using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using UnityEngine;
using UnityEngine.Profiling;
using static NeoXR.Diagnostics.LabHud;

namespace NeoXR.Diagnostics
{
    // Development only. Bounded queue, one tip and wrist orientation per sample, no images or pupil identifiers.
    internal sealed class InteractionTrace:IDisposable
    {
        readonly BlockingCollection<string> lines=new(256);
        readonly string file;
        public volatile bool Failed;
        public InteractionTrace(string folder)
        {
            file=Path.Combine(folder,"interaction-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff")+".tsv");
            new Thread(Write){IsBackground=true,Name="Interaction trace"}.Start();
        }
        public void Add(FormattableString line)
        {
            if(!Failed && !lines.TryAdd(FormattableString.Invariant(line)))Failed=true;
        }
        void Write()
        {
            try
            {
                using var output=new StreamWriter(new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.Read));
                output.WriteLine("seconds\ttype\tfields");
                foreach(var line in lines.GetConsumingEnumerable())
                {
                    output.WriteLine(line);
                    if(lines.Count==0)output.Flush();
                }
            }
            catch(Exception){Failed=true;}
        }
        public void Dispose()=>lines.CompleteAdding();
    }

    public sealed partial class LabDirector
    {
        InteractionTrace trace;
        Course savedCourse;
        LessonStore savedStore;
        bool Validation=>savedCourse!=null;
        int testClicks;
        float tickStart,poseMs;
        readonly FrameTiming[] timings=new FrameTiming[1];
        void OpenValidation()
        {
            if(Validation || page!=Page.Home)return;
            var folder=Directory.CreateDirectory(Path.Combine(Application.persistentDataPath,"interaction-r19")).FullName;
            savedStore=store;savedCourse=course;
            store=new LessonStore(folder);
            course=new Course(savedCourse.Book,new Progress{logging=false,volume=0});
            trace=new InteractionTrace(folder);
            diagnostic=true;testClicks=0;
            Activate(!offline && Authorized()?Command.VRHands:Command.VR);
            sheet=Sheet.None;Speak(null);speech.volume=0;lastVisual=-1;
            TraceEvent("start",Command.Validation);
        }
        void CloseValidation()
        {
            if(!Validation)return;
            TraceEvent("stop",Command.Validation);
            if(hands)hands.Trace=otherHand.Trace=null;
            trace.Dispose();trace=null;diagnostic=false;
            store.Dispose();course=savedCourse;store=savedStore;savedCourse=null;savedStore=null;
            speech.volume=P.volume;
            ResetBench();ClearSlide();lastLesson=-1;lastVisual=-1;
        }
        void ValidationControls(LabHud h)
        {
            if(handDrag)return;
            h.Put(Command.TestClick,"Cible   "+testClicks,-246,208,202,76,25,Accent,true);
            h.Put(Command.Center,"Recentrer",0,208,230,76,25,Tile);
            h.Put(Command.Home,"Terminer",246,208,202,76,25,Tile);
            h.Put(Command.ResetTrial,"Rincer / RAZ",-302,-258,276,74,24,Tile);
            h.Put(Command.Diagnostics,diagnostic?"Masquer mesures":"Voir mesures",0,-258,300,74,24,Tile);
        }
        double poseA=-1,poseB=-1;
        void TracePose(string slot,HandBench h,HandStream stream,ref double previous)
        {
            if(!h || h.Sample==0 || h.CapturedAt<=previous)return;
            previous=h.CapturedAt;
            var f=h.Fingers;
            bool current=stream.Stamp==previous && stream.Quality>0;
            var q=current?stream.Wrist:default;
            var tip=current && !stream.Estimated?stream.Tip:default;
            trace.Add($"{Now:F4}\tpose\t{slot}\t{previous:F4}\t{stream.Status}\t{(stream.Left?"L":"R")}\t{stream.Quality:F3}\t{q.x:F4}\t{q.y:F4}\t{q.z:F4}\t{q.w:F4}\t{tip.x:F4}\t{tip.y:F4}\t{tip.z:F4}\t{f.Gap:F3}\t{f.Shape:F3}\t{f.Image:F3}\t{f.Plausible}\t{stream.Closed}\t{stream.Releasing}\t{stream.Evidence.State}\t{grip.Owner}");
        }
        void TraceEvent(string kind,Command target,double gap=0,int owner=-1)
        {
            trace?.Add($"{Now:F4}\tevent\t{kind}\t{target}\t{(owner<0?grip.Owner:owner)}\t{gap*1000:F1}");
        }
        void DiagnosticTick()
        {
            if(trace==null)return;
            if(hands)hands.Trace=otherHand.Trace=trace;
            FrameTimingManager.CaptureFrameTimings();
            bool valid=FrameTimingManager.GetLatestTimings(1,timings)>0;
            var t=timings[0];
            double cpu=valid?t.cpuMainThreadFrameTime:-1,gpu=valid?t.gpuFrameTime:-1;
            string mode=touchDrag?"touch":modality.Hands?"hands":AimEnabled?"gaze":"touch";
            trace.Add($"{Now:F4}\tframe\t{Time.unscaledDeltaTime*1000:F2}\t{mode}\t{tier}\t{hover}\t{grip.Phase}\t{grip.Owner}\t{grip.LostSeconds(Now)*1000:F0}\t{(handDrag && grip.Phase!=GripPhase.Interrupted?appliedAge:-1):F1}\t{poseMs:F3}\t{(Now-tickStart)*1000:F3}\t{cpu:F2}\t{gpu:F2}\t{metrics.Thermal}\t{GC.CollectionCount(0)}\t{Profiler.GetMonoUsedSizeLong()}\t{streamA.Quality:F2}\t{streamB.Quality:F2}\t{intentA.Pending}\t{intentB.Pending}");
        }
    }
}
