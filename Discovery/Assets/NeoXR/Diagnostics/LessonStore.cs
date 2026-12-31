using System;
using System.IO;
using System.Threading;
using System.Collections.Generic;
using UnityEngine;

namespace NeoXR.Diagnostics
{
    // All Unity serialization stays on the main thread. The worker receives immutable strings only.
    [Serializable] internal sealed class LearningEvent
    {
        public string session_id,course_version,event_id,utc,objective,action,result,station;
        public int checkpoint,attempt,hint,step;
        public bool success;
    }
    internal interface IDeferredExport { string ExportPath {get;} }
    internal sealed class LessonStore: IDisposable, IDeferredExport
    {
        readonly string file;
        readonly string session=Guid.NewGuid().ToString("N");
        readonly Thread worker;
        readonly object gate=new();
        readonly Queue<string> events=new();
        string pending;
        bool stop;
        public volatile bool Failure,Overflow;
        public string ExportPath {get;}
        public LessonStore(string folder)
        {
            file=Path.Combine(folder,"chapitre-038.json");
            ExportPath=Path.Combine(folder,"evenements-038.jsonl");
            worker=new Thread(Write){IsBackground=true,Name="Journal SVT"};
            worker.Start();
        }
        public Progress Read(Chapter book)
        {
            foreach(var path in new[]{file,file+".tmp",file+".bak"})
            {
                if(!File.Exists(path))continue;
                try
                {
                    string json=File.ReadAllText(path);
                    var p=JsonUtility.FromJson<Progress>(json);
                    if(p!=null && p.Valid(book))return p;
                }
                catch(Exception){Failure=true;}
            }
            return new Progress();
        }
        public void Save(Progress p,string action,string result="",bool success=false,int objectiveIndex=-1)
        {
            int index=objectiveIndex<0?p.index:objectiveIndex;
            string snapshot=JsonUtility.ToJson(p);
            string line=!p.logging || action==null?null:JsonUtility.ToJson(new LearningEvent {
                session_id=session,course_version=p.version,event_id=Guid.NewGuid().ToString("N"),
                utc=DateTime.UtcNow.ToString("o"),objective=$"S{index+1:00}",action=action,result=result,
                attempt=p.attempt,hint=p.hints,step=p.step+1,station=Chapter.Station(index),
                checkpoint=Chapter.Checkpoint(index),success=success
            });
            lock(gate)
            {
                pending=snapshot;
                if(line!=null)
                {
                    if(events.Count>=128){events.Dequeue();Overflow=true;}
                    events.Enqueue(line);
                }
                Monitor.Pulse(gate);
            }
        }
        void Write()
        {
            while(true)
            {
                string json;
                string[] batch;
                lock(gate)
                {
                    while(!stop && pending==null)Monitor.Wait(gate);
                    if(stop && pending==null)return;
                    json=pending;pending=null;
                    batch=events.ToArray();events.Clear();
                }
                try
                {
                    string temp=file+".tmp";
                    using(var fs=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
                    using(var w=new StreamWriter(fs)){w.Write(json);w.Flush();fs.Flush(true);}
                    if(File.Exists(file))File.Replace(temp,file,file+".bak");
                    else File.Move(temp,file);
                    if(batch.Length>0)File.AppendAllLines(ExportPath,batch);
                    Failure=false;
                }
                catch(Exception){Failure=true;}
            }
        }
        public void Dispose()
        {
            lock(gate){stop=true;Monitor.Pulse(gate);}
            // In the editor a second store can reopen this directory immediately.
            // A durable flush on a busy drive can take longer than the mobile budget.
#if UNITY_EDITOR
            if(!worker.Join(30000))throw new TimeoutException("Journal SVT: écriture encore active après 30 s.");
#else
            if(!worker.Join(1500))Failure=true;
#endif
        }
    }
}
