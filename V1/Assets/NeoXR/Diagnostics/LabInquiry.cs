using System;
using UnityEngine;
using static NeoXR.Diagnostics.LabHud;

namespace NeoXR.Diagnostics
{
    public sealed partial class LabDirector
    {
        enum PageNote { Prior, Hypothesis, Findings, Forecast, Compare, Transfer, Correction, Explain, Rubric, Recall, RecallResult }
        PageNote notePage;
        bool noteRight;
        int noteIndex=>P.stage==Stage.Report?browse:P.index;
        Evidence E=>P.Note(noteIndex);
        bool ExploringBath=>!Validation && P.stage==Stage.Practice && P.index<2 && P.step==0 && P.answer<0 && E.NextBath<3;
        bool NewCase=>!Validation && P.stage==Stage.Practice && P.index<2 && P.step==0 && P.answer<0 && E.prediction!=0 && !E.practical;
        float Reference=>NewCase?(P.index==0?6:150):0;
        bool GoalMet(int sample)=>Biology.MeetsBathGoal(sample,P.index==1,Reference,P.index==1);
        bool Collecting=>NewCase || !Validation && P.stage==Stage.Practice && P.index<2 && P.step==0 && P.answer<0 && E.prediction==0 && (trial>=0 || (ExploringBath && E.forecast[E.NextBath]>0));
        static readonly string[] Flows={"Entrée nette","Aucun flux net","Sortie nette","Je ne sais pas"};
        void OpenNote(PageNote state)
        {
            notePage=state;sheet=Sheet.Note;cleanView=false;
            Speak(null);lastActivity=Now;
        }
        void Orient()
        {
            if(Validation)return;
            ResetBench();Array.Clear(observations,0,3);
            if(E.prior==0)OpenNote(PageNote.Prior);
            else if(ExploringBath){
                if(!Collecting)OpenNote(PageNote.Forecast);
                else sheet=Sheet.None;
            }
            else if(P.index<2 && E.prediction==0)OpenNote(PageNote.Compare);
            else if(NewCase)sheet=Sheet.None;
            else if(P.index>=2 && E.probe==0)OpenNote(PageNote.Hypothesis);
            else if(P.index<2 && E.prior!=course.L.quiz.correct+1)PreviewLesson();
            else sheet=Sheet.None;
        }
        void AdvanceStudy()
        {
            course.Advance();sheet=Sheet.None;RefreshStep();
            if(P.stage==Stage.Report)browse=0;
        }
        void NoteAction(Command id)
        {
            var n=E;
            int index=noteIndex;
            var lesson=course.Book.lessons[index];
            var item=lesson.inquiry;
            int pick=(int)id-(int)Command.PredictA;
            if(pick>=0 && pick<=3){
                switch(notePage){
                    case PageNote.Prior:
                        n.prior=pick+1;
                        store.Save(P,"diagnostic",pick==3?Flows[3]:lesson.quiz.choices[pick],pick==lesson.quiz.correct);
                        Orient();return;
                    case PageNote.Hypothesis:
                        n.probe=pick+1;
                        store.Save(P,"hypothèse",pick==3?Flows[3]:lesson.steps[0].choices[pick],pick==lesson.steps[0].correct);
                        sheet=Sheet.None;lastVisual=-1;elapsed=0;
                        return;
                    case PageNote.Forecast:
                        int target=n.NextBath;
                        n.forecast[target]=pick+1;
                        store.Save(P,"prévision",lesson.steps[0].choices[target]+" / "+Flows[pick]);
                        lastActivity=Now;elapsed=0;sheet=Sheet.None;return;
                    case PageNote.Transfer:case PageNote.Recall:
                        if(pick==3)return;
                        bool delayed=notePage==PageNote.Recall;
                        noteRight=n.Submit(pick,item.key,DateTime.UtcNow.Ticks,delayed);
                        store.Save(P,delayed?"rappel":"transfert",item.options[pick],noteRight,index);
                        OpenNote(delayed?PageNote.RecallResult:PageNote.Correction);return;
                }
            }
            if(id!=Command.ContinueNote && id!=Command.Reflect)return;
            switch(notePage){
                case PageNote.Findings:
                    n.prediction=1;
                    AdvanceStudy();break;
                case PageNote.Compare:
                    n.prediction=1;store.Save(P,"comparaison");ResetBench();sheet=Sheet.None;elapsed=0;lastVisual=-1;break;
                case PageNote.Correction:OpenNote(noteRight?PageNote.Explain:PageNote.Transfer);break;
                case PageNote.Explain:OpenNote(PageNote.Rubric);break;
                case PageNote.Rubric:
                    n.reflections=id==Command.Reflect?1:2;
                    store.Save(P,"autoévaluation",n.reflections==1?"à retravailler":"expliqué");
                    if(id==Command.Reflect)OpenNote(PageNote.Explain);
                    else AdvanceStudy();
                    break;
                case PageNote.RecallResult:sheet=Sheet.None;break;
            }
        }
        void DrawNote(LabHud h)
        {
            var l=course.Book.lessons[noteIndex];var q=l.inquiry;var n=E;
            void Choices(string[] choices,bool unsure){
                for(int j=0;j<3;j++)Button(h,Command.PredictA+j,choices[j],0,15-76*j,828);
                if(unsure)Button(h,Command.Unsure,Flows[3],0,-213,828);
            }
            void Next(string caption)=>Button(h,Command.ContinueNote,caption,0,-205,724,true);
            switch(notePage){
                case PageNote.Prior:
                    Card(h,"Avant de commencer",q.foundation);
                    Txt(h,l.quiz.prompt,91,64);Choices(l.quiz.choices,true);break;
                case PageNote.Hypothesis:
                    Card(h,"Quelle est ton hypothèse ?",l.goal);
                    Txt(h,l.steps[0].prompt,90,70,23);Choices(l.steps[0].choices,true);break;
                case PageNote.Findings:
                    var task=l.steps[0];
                    Card(h,"Confronte ton idée aux faits",n.probe==4?"Tu avais laissé la question ouverte.":"Ton hypothèse : "+task.choices[n.probe-1]);
                    Txt(h,task.choices[task.correct]+" • "+task.results[task.correct],67,94,25,true);
                    Txt(h,n.probe==4 || n.probe==task.correct+1?l.why:task.results[n.probe-1]+" "+l.hint,-57,124,23);
                    Next("Tester une autre condition");break;
                case PageNote.Forecast:
                    int i=n.NextBath;
                    Card(h,"Prévision sans note",q.foundation);
                    Txt(h,$"Intérieur équivalent à {l.steps[0].choices[1]} • Bain à {l.steps[0].choices[i]}. Où ira l’eau en bilan ?",87,65);
                    Choices(Flows,true);break;
                case PageNote.Compare:
                    Card(h,"Trois bains, même état initial","Bain     /     Ta prévision     /     Bilan de l’eau     /     Volume final simulé");
                    for(int k=0;k<3;k++)
                        Txt(h,$"{l.steps[0].choices[k]}    •    {Flows[n.forecast[k]-1]}    •    {Flows[n.observed[k]-1]}    •    {Biology.Volume(k,1,P.index==1):P0}",92-54*k,49,22,true);
                    Txt(h,"Bain hypotonique → entrée. Isotonique → échanges équilibrés. Hypertonique → sortie. Seules les particules retenues comptent ici.",-100,94);
                    Next("Pourquoi ces différences ?");break;
                case PageNote.Transfer:case PageNote.Recall:
                    Card(h,notePage==PageNote.Transfer?"Situation nouvelle":"Rappel différé",l.title);
                    Txt(h,q.question,88,74,22);Choices(q.options,false);break;
                case PageNote.Correction:case PageNote.RecallResult:
                    Card(h,noteRight?"Raisonnement à vérifier":"Reprends le mécanisme",l.title);
                    Txt(h,q.reason,44,132,26,true);
                    Txt(h,notePage==PageNote.RecallResult?(noteRight?"Prochain rappel dans sept jours.":"Reviens demain pour un nouvel essai."):l.cue,-92,86);
                    Next(notePage==PageNote.RecallResult?"Retour au bilan":noteRight?"Expliquer à un camarade":"Nouvel essai");break;
                case PageNote.Explain:
                    Card(h,"Avec tes mots","Parle à voix haute. Aucun enregistrement.");
                    Txt(h,q.explain,45,110,28,true);
                    Txt(h,"Décris un fait observé, sa cause et ce qui changerait dans un autre cas.",-77,98);
                    Next("Comparer avec les critères");break;
                case PageNote.Rubric:
                    Card(h,"Autoévaluation sans note","Ai-je relié une observation à sa cause et donné un exemple ?");
                    Txt(h,l.why,54,132,24,true);Txt(h,q.reason,-87,112);
                    Pair(h,-220,Command.Reflect,"Je reformule",Command.ContinueNote,"J’ai expliqué",false,true);break;
            }
            h.Put(Command.Home,"Accueil",372,-286,156,48,19,Tile);
        }
        void RecordBath(int sample,bool spatial)
        {
            if(NewCase){
                if(trial>=0)return;
                trial=sample;elapsed=0;lastVisual=-1;
                E.practicalSpatial=spatial;
                if(E.practicalTries++==0)E.firstPractical=sample+1;
                store.Save(P,spatial?"défi spatial":"défi tactile",course.Task.choices[sample],GoalMet(sample));
                return;
            }
            int target=E.NextBath;
            if(trial>=0 || target>=3)return;
            if(sample!=target){Tell("Choisis le bain prévu, puis recommence.");ClearSlide();return;}
            float[] bath=P.index==0?Biology.Salt:Biology.Sugar;
            int flow=1-Math.Sign(Biology.WaterFlux(bath[1],bath[sample]));
            if(!E.Record(sample,flow))return;
            trial=sample;lastVisual=-1;elapsed=0;noticeUntil=0;
            observations[sample]=Flows[flow];
            store.Save(P,spatial?"versement":"bain guidé",course.Task.choices[sample]+" / "+Flows[flow],E.forecast[sample]==flow+1);
        }
        void DrawNewCase(LabHud h)
        {
            string goal=P.index==0?"Intérieur 6 g/L. Choisis le bain le moins concentré qui fasse sortir de l’eau.":"Intérieur 150 g/L. Choisis le bain le plus concentré qui fasse entrer de l’eau.";
            h.Put(Command.None,goal,0,222,863,88,25,Ink,true);
            h.Put(Command.Center,"Recentrer",-339,298,181,48,20,Tile);
            h.Put(Command.Pause,"Pause",339,298,166,48,20,Tile);
            if(trial<0){
                h.Put(Command.None,"Nouvelle cellule modèle. Verse un bain ou sélectionne sa concentration.",-130,-138,608,84,22,Ink);
                for(int j=0;j<3;j++)Button(h,Command.One+j,course.Task.choices[j],-346+j*206,-235,192);
                return;
            }
            float v=Biology.Volume(trial,Mathf.SmoothStep(0,1,elapsed/2.6f),P.index==1,Reference);
            string hint=GoalMet(trial)?"Objectif atteint.":(P.index==0)==(trial==0)?"Sens inverse. Compare le bain à l’intérieur.":"Bon sens. Peux-tu réduire l’écart ?";
            h.Put(Command.None,$"Volume simulé : {v:P0}   "+(elapsed>=2.6f?hint:""),-130,-140,622,84,22,Ink);
            if(elapsed>=2.6f)Button(h,Command.ContinueNote,GoalMet(trial)?"Voir le mécanisme":"Changer de bain",-134,-234,555,true);
        }
        void DrawBath(LabHud h)
        {
            if(NewCase){DrawNewCase(h);return;}
            int sample=trial<0?E.NextBath:trial;
            var name=course.Task.choices[sample];
            h.Put(Command.Pause,"Pause",-366,276,145,62,22,Tile);
            h.Put(Command.Center,"Recentrer",350,276,172,62,22,Tile);
            h.Put(Command.None,"Osmose   •   Bain "+name,0,276,466,62,26,Ink,true);
            h.Put(Command.None,"Volume initial 100 %   •   Eau en bleu   •   Temps et tailles modifiés",0,202,872,55,22,Ink);
            string line=Now<noticeUntil?notice:wantHands?"Pince le tube "+name+", soulève-le et incline-le au-dessus de la cuve.":"Glisse le tube "+name+" sur le microscope ou choisis le bain.";
            if(trial>=0){
                float volume=Biology.Volume(trial,Mathf.SmoothStep(0,1,elapsed/2.6f),P.index==1);
                line=$"Prévu : {Flows[E.forecast[trial]-1]}  •  Volume : {volume:P0}"+(elapsed>=2.6f?"  •  "+Flows[E.observed[trial]-1]:"");
                if(elapsed>=2.6f)Button(h,Command.ContinueNote,trial==2?"Comparer les trois bains":"Rincer et changer de bain",-130,-231,562,true);
            }else{
                for(int j=0;j<3;j++)Button(h,Command.One+j,course.Task.choices[j],-346+j*206,-235,192,j==sample);
                if(Now>=noticeUntil && Now-lastActivity>18)line="Difficulté de geste ? Sélectionne "+name+" en bas. La prévision reste sans note.";
            }
            h.Put(Command.None,line,-130,-139,622,86,22,Ink);
        }
    }
}
