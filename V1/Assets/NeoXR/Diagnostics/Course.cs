using System;
using UnityEngine;

namespace NeoXR.Diagnostics
{
    [Serializable] internal class Activity
    {
        public string prompt;
        public string[] choices, results;
        public int correct;
    }
    [Serializable] internal class Lesson
    {
        public string title,goal,intro,hint,cue,why,basics,example;
        public Activity[] steps;
        public Activity quiz,exam;
        public InquiryItem inquiry;
    }
    [Serializable] internal class Chapter
    {
        public Lesson[] lessons;
        public static Chapter Load() => JsonUtility.FromJson<Chapter>(Resources.Load<TextAsset>("VieCellulaire").text);
        public static readonly int[] Ends={2,5,6,8,10,12,14};
        public static int Checkpoint(int i)=>Array.FindIndex(Ends,x=>x>i)+1;
        public static string Station(int i)=>i<5?"A   Échanges":i<8?"B   Expression":"C   Division";
    }
    internal enum Stage { Practice, Check, Final, Report }
    [Serializable] internal class Progress
    {
        public const string Version="0.3.8-fr-1";
        public string version=Version;
        public Stage stage;
        public int index,step,answer=-1,previous=-1,attempt,hints,passed,examMask,examDone;
        public int[] responses=new int[14],support=new int[14],mistakes=new int[14];
        public Notebook notebook=new Notebook();
        public Evidence Note(int i)=>(notebook??=new Notebook()).At(i);
        public bool logging=true;
        public float volume=.8f;
        public bool Complete(int i)=>(passed & 1<<i)!=0;
        public int Checkpoints
        {
            get
            {
                int count=0;
                foreach(var n in Chapter.Ends) if((passed & ((1<<n)-1))==((1<<n)-1))count++;
                return count;
            }
        }
        public bool Valid(Chapter c)=>version==Version && index>=0 && index<14 && (int)stage>=0 && stage<=Stage.Report
            && step>=0 && step<c.lessons[index].steps.Length && answer>=-1 && answer<3 && hints>=0 && hints<=3
            && passed>=0 && passed<=16383 && examDone>=0 && examDone<=16383
            && (examMask & ~examDone)==0 && previous>=-1 && previous<=2
            && (stage!=Stage.Report || examDone==16383)
            && responses?.Length==14 && support?.Length==14 && mistakes?.Length==14 && (stage<Stage.Final || passed==16383);
    }
    internal sealed class Course
    {
        public readonly Chapter Book;
        public readonly Progress P;
        public Course(Chapter c,Progress p){Book=c;P=p;}
        public Lesson L=>Book.lessons[P.index];
        public Activity Task=>P.stage==Stage.Practice?L.steps[P.step]:P.stage==Stage.Check?L.quiz:L.exam;
        public bool Correct=>P.answer==Task.correct;
        public bool CanAdvance=>Correct || (P.stage==Stage.Final && P.answer>=0);
        public int Score
        {
            get {int score=0;for(int i=0;i<14;i++)if((P.examMask & 1<<i)!=0)score++;return score;}
        }
        public string Feedback=>P.stage switch{
            Stage.Practice=>Task.results[P.answer],
            Stage.Final=>Task.results[0],
            _=>Correct?L.why:"Réessaie après avoir observé le modèle."
        };
        public bool Answer(int choice)
        {
            if(choice<0 || choice>2 || CanAdvance || P.stage==Stage.Report)return false;
            P.attempt++;
            P.previous=P.answer;
            P.answer=choice;
            var note=P.Note(P.index);
            if(P.stage==Stage.Practice)note.conditions|=1<<(3*P.step+choice);
            if(P.stage==Stage.Check && note.checkFirst==0)note.checkFirst=choice+1;
            if(!Correct && P.stage<Stage.Final)note.wrongChoices|=1<<((P.stage==Stage.Check?3:P.step)*3+choice);
            if(!Correct) P.mistakes[P.index]++;
            if(P.stage==Stage.Final)
            {
                P.responses[P.index]=choice+1;
                P.examDone|=1<<P.index;
                if(Correct)P.examMask|=1<<P.index;
            }
            else if(!Correct) Help();
            else if(P.stage==Stage.Check) P.passed|=1<<P.index;
            return true;
        }
        public void Help()
        {
            if(P.stage>=Stage.Final || CanAdvance)return;
            P.Note(P.index).guided=true;
            P.hints=Math.Min(3,P.hints+1);
            P.support[P.index]=Math.Max(P.hints,P.support[P.index]);
        }
        public string Hint=>P.hints switch {1=>L.hint,2=>L.cue,3=>L.why,_=>""};
        void Clear()
        {
            P.answer=P.previous=-1;
            P.attempt=P.hints=0;
        }
        public void Start(int i)
        {
            P.index=i;P.step=0;P.stage=Stage.Practice;Clear();
        }
        public void BeginFinal()
        {
            if(P.passed!=16383)return;
            Start(0);P.stage=Stage.Final;P.examMask=P.examDone=0;Array.Clear(P.responses,0,14);
        }
        public void Advance()
        {
            if(!CanAdvance || P.stage==Stage.Report)return;
            Clear();
            if(P.stage==Stage.Practice)
            {
                if(P.step+1<L.steps.Length)P.step++;
                else P.stage=Stage.Check;
            }
            else if(P.stage==Stage.Check)
            {
                if(P.passed==16383)
                {
                    if(P.examDone==16383)P.stage=Stage.Report;
                    else
                    {
                        int next=0;
                        while((P.examDone & (1<<next))!=0)next++;
                        Start(next);
                        P.stage=Stage.Final;
                    }
                }
                else {int i=P.index; do{i=(i+1)%14;}while(P.Complete(i));Start(i);}
            }
            else if(P.index==13)P.stage=Stage.Report;
            else P.index++;
        }
    }
}
