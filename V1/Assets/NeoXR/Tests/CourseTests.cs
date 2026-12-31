using System;
using System.Collections;
using System.IO;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;
using NeoXR.Diagnostics;
using Object=UnityEngine.Object;
using Stage=NeoXR.Diagnostics.Stage;

public class CourseTests
{
    [TestCase(0,1)][TestCase(1,1)][TestCase(2,2)][TestCase(3,2)][TestCase(4,2)]
    [TestCase(5,3)][TestCase(6,4)][TestCase(7,4)][TestCase(8,5)][TestCase(9,5)]
    [TestCase(10,6)][TestCase(11,6)][TestCase(12,7)][TestCase(13,7)]
    public void Sequence(int index,int checkpoint)
    {
        var book=Chapter.Load();
        var c=new Course(book,new Progress());
        c.Start(index);
        Assert.AreEqual(checkpoint,Chapter.Checkpoint(index));
        foreach(string tag in new[]{"intro","hint","cue","why"})
        {
            var asset=Resources.Load<AudioClip>($"Voix/{index:00}_{tag}");
            Assert.IsNotNull(asset);Assert.Greater(asset.length,1);
        }
        var lesson=c.L;
        for(int k=0;k<=lesson.steps.Length;k++)
        {
            Assert.AreEqual(index,c.P.index);
            Assert.AreEqual(3,c.Task.choices.Length);
            Assert.IsFalse(c.CanAdvance);
            Assert.IsTrue(c.Answer((c.Task.correct+1)%3));
            Assert.IsFalse(c.CanAdvance);Assert.IsNotEmpty(c.Hint);
            c.Help();Assert.AreEqual(2,c.P.hints);c.Help();Assert.AreEqual(c.L.why,c.Hint);
            Assert.IsTrue(c.Answer(c.Task.correct));
            Assert.IsTrue(c.CanAdvance);Assert.IsNotEmpty(c.Feedback);
            Assert.IsFalse(c.Answer((c.Task.correct+1)%3));
            var p=JsonUtility.FromJson<Progress>(JsonUtility.ToJson(c.P));
            Assert.IsTrue(p.Valid(book));
            c=new Course(book,p);c.Advance();
        }
        Assert.IsTrue(c.P.Complete(index));
    }
    [Test] public void FinalAndRevision()
    {
        var c=new Course(Chapter.Load(),new Progress());
        for(int i=0;i<100 && c.P.stage!=Stage.Report;i++)
        {
            int a=c.Task.correct;
            bool final=c.P.stage==Stage.Final;
            c.Answer(final && c.P.index==4?(a+1)%3:a);
            Assert.IsTrue(c.CanAdvance);
            c.Advance();
        }
        Assert.AreEqual(7,c.P.Checkpoints);
        Assert.AreEqual(Stage.Report,c.P.stage);
        Assert.AreEqual(13,c.Score);
        c.Start(4);Assert.AreEqual(7,c.P.Checkpoints);Assert.AreEqual(13,c.Score);
    }
    [Test] public void ReviewKeepsPartialExam()
    {
        var book=Chapter.Load();
        var c=new Course(book,new Progress{passed=16383});
        c.BeginFinal();
        for(int i=0;i<4;i++){c.Answer((c.Task.correct+(i==1?1:0))%3);c.Advance();}
        c.Start(8);
        while(c.P.stage!=Stage.Final){c.Answer(c.Task.correct);c.Advance();}
        Assert.AreEqual(4,c.P.index);
        Assert.AreEqual(15,c.P.examDone);
        Assert.AreEqual(3,c.Score);
        Assert.Greater(c.P.responses[1],0);
        c.BeginFinal();
        Assert.AreEqual(0,c.P.examDone);
    }
    [Test] public void RejectInvalidMasks()
    {
        var book=Chapter.Load();
        Assert.IsFalse(new Progress{examDone=-1}.Valid(book));
        Assert.IsFalse(new Progress{examMask=2}.Valid(book));
        Assert.IsFalse(new Progress{passed=16383,stage=Stage.Report}.Valid(book));
    }
    [Test] public void BiologyReference()
    {
        Assert.AreEqual("AUGCCUUAA",Biology.Transcribe("TACGGAATT"));
        int stops=0;
        foreach(char a in "UCAG")foreach(char b in "UCAG")foreach(char c in "UCAG")
            if(Biology.Translate($"{a}{b}{c}")=='*')stops++;
        Assert.AreEqual(3,stops);
        Assert.AreEqual('M',Biology.Translate("AUG"));
        Assert.AreEqual('P',Biology.Translate("CCC"));
        Assert.AreEqual('P',Biology.Translate("CCU"));
        Assert.AreEqual('*',Biology.Translate("UAA"));
        Assert.Greater(Biology.Volume(0,1),1);Assert.Less(Biology.Volume(2,1),1);
        Assert.Greater(Biology.Height(0,.5f),Biology.Height(0,1));
        Assert.Greater(Biology.Height(1,1),.95f);
        Assert.AreEqual(2,Biology.DNA(1,1));Assert.AreEqual(1,Biology.DNA(2,1));
    }
    [Test] public void WorldGrabAndLoss()
    {
        var pose=new Pose(new Vector3(2,1,0),Quaternion.Euler(0,90,0));
        var sample=WorldGrip.Unproject(new Vector2(.5f,.5f),.45f,Matrix4x4.Perspective(60,1,.1f,8),pose);
        Assert.Less(Vector3.Distance(sample,new Vector3(2.45f,1,0)),.0001f);
        var grip=new WorldGrip();var center=new Vector3(2.5f,1,1.4f);
        grip.Begin(sample,center,1);
        Assert.IsTrue(grip.Update(sample+new Vector3(.09f,.07f,-.16f),1.1,out var moved));
        Assert.Greater(moved.x,center.x);Assert.Greater(moved.y,center.y);Assert.Less(moved.z,center.z-.14f);
        Assert.IsFalse(grip.Update(sample,1.6,out _));
        Assert.IsFalse(grip.Update(sample+Vector3.up*2,1.2,out _));
    }
    [TestCase(true)][TestCase(false)]
    public void AtomicRestore(bool logging)
    {
        var folder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))).FullName;
        var book=Chapter.Load();var p=new Progress{logging=logging};
        var watch=Stopwatch.StartNew();
        using(var store=new LessonStore(folder))
        {
            for(int i=0;i<100;i++){p.attempt=i;store.Save(p,"test");}
            TestContext.WriteLine($"logging={logging} 100 enqueues={watch.Elapsed.TotalMilliseconds:F2} ms");
        }
        using(var store=new LessonStore(folder))
        {
            Assert.AreEqual(99,store.Read(book).attempt);
            Assert.AreEqual(logging,File.Exists(store.ExportPath));
            if(logging)Assert.AreEqual(100,File.ReadAllLines(store.ExportPath).Length);
            p.attempt=101;store.Save(p,null);
        }
        File.WriteAllText(Path.Combine(folder,"chapitre-038.json"),"{");
        using(var store=new LessonStore(folder))Assert.AreEqual(99,store.Read(book).attempt);
        Directory.Delete(folder,true);
    }

    [UnityTest,Timeout(1200000)]
    public IEnumerator FullSession()
    {
        EditorSceneManager.OpenScene("Assets/NeoXR/Scenes/StereoBench.unity");
        yield return new EnterPlayMode();
        if(!Application.isPlaying)yield return new EnterPlayMode();
        yield return null;
        var lab=Object.FindAnyObjectByType<LabDirector>();
        lab.UseTestProfile();
        lab.TestTap(Command.Offline);lab.TestTap(Command.Begin);lab.TestTap(Command.VR);
        lab.TestDiscovery();
        lab.TestTap(Command.Ask);lab.TestTap(Command.Example);lab.TestTap(Command.Reason);
        lab.TestTap(Command.Back);lab.TestTap(Command.Proceed);
        lab.TestTap(Command.ToggleHud);lab.TestTap(Command.ToggleHud);
        lab.TestBench();
        var c=lab.course;
        lab.TestTap(Command.Replay);
        for(int i=0;i<100 && c.P.stage!=Stage.Report;i++)
        {
            if(c.P.stage==Stage.Practice && c.P.step==0)
            {
                Assert.IsNotEmpty(c.L.basics);Assert.IsNotEmpty(c.L.example);
                lab.TestDiscovery();
                lab.TestTap(Command.Proceed);
            }
            if(c.P.stage==Stage.Practice)
                lab.TestTap((Command)((int)Command.One+(c.Task.correct+1)%3));
            lab.TestTap((Command)((int)Command.One+c.Task.correct));
            Assert.IsTrue(c.CanAdvance);
            yield return null;
            bool finding=c.P.stage==Stage.Practice && c.P.index>=2 && c.P.step==0;
            bool transfer=c.P.stage==Stage.Check;
            lab.TestTap(Command.Advance);
            if(finding)lab.TestTap(Command.ContinueNote);
            if(transfer){
                lab.TestTap(Command.PredictA+(c.L.inquiry.key+1)%3);
                lab.TestTap(Command.ContinueNote);
                lab.TestTap(Command.PredictA+c.L.inquiry.key);
                lab.TestTap(Command.ContinueNote);
                lab.TestTap(Command.ContinueNote);
                lab.TestTap(Command.ContinueNote);
            }
        }
        Assert.AreEqual(Stage.Report,c.P.stage);
        Assert.AreEqual(14,c.Score);
        Assert.AreEqual(7,c.P.Checkpoints);
        c.P.Note(0).due=1;
        lab.TestTap(Command.Recall);lab.TestTap(Command.PredictB);lab.TestTap(Command.ContinueNote);
        Assert.AreEqual(1,c.P.Note(0).reviews);
        lab.TestTap(Command.Next);lab.TestTap(Command.Jump);
        lab.TestTap(Command.Inspect);lab.TestTap(Command.Inspect);lab.TestTap(Command.Inspect);
        lab.TestTap(Command.Pause);lab.TestTap(Command.Resume);
        yield return new ExitPlayMode();
    }
}
