using System;
using UnityEngine;

namespace NeoXR.Diagnostics
{
    public sealed partial class LabDirector
    {
        enum Sheet { None, Intro, List, Sources, Demo, Help, Note, Tutorial }
        Sheet sheet,returnSheet;
        bool cleanView;
        int answerPage;
        TouchScreenKeyboard questionKeyboard;
        string response;
        // Match only concepts taught by the local chapter. No network or stored questions.
        internal static string AnswerQuestion(Chapter book,int current,string text)
        {
            string q=text.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
            var plain=new System.Text.StringBuilder();
            foreach(char c in q)
                if(System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.NonSpacingMark)
                    plain.Append(char.IsLetterOrDigit(c)?c:' ');
            q=" "+plain+" ";
            bool Has(string term)=>q.Contains(" "+term);
            if(Has("concentr") || Has("g l"))return book.lessons[0].example;
            if(Has("membran"))return book.lessons[0].basics;
            if(Has("osmose"))return book.lessons[3].basics;
            if(Has("vacuole") || Has("paroi"))return book.lessons[1].basics;
            if(Has("atp"))return "L’ATP est une molécule dont la transformation fournit de l’énergie à la cellule. La pompe sodium-potassium utilise cette énergie pour déplacer des ions.";
            if(Has("adn") && !Has("arn") && !Has("quantit") && !Has("copi"))return book.lessons[9].basics;
            string[] topics={"hematie|globule|sel|gonfl","oignon|plasmolyse","canal|vesicul|phagocyt|pinocyt|exocyt","osmom|glucose","sodium|potassium|gradient|pompe","transcript|arn|matrice","ribosom|anticodon|traduct","codon|code genet","homologue|centrom","histone|chromatine","mitose|chromatide|anaphase","plaque|vegetale|phragmo","quantite|cycle|phase s","controle|anomalie|tissu"};
            int index=-1;
            for(int i=0;i<topics.Length;i++)
            {
                foreach(var term in topics[i].Split('|'))if(Has(term)){index=i;break;}
                if(index>=0)break;
            }
            if(index<0 && (Has("exemple") || Has("pourquoi ici")))index=current;
            if(index<0)return "Je ne reconnais pas encore cette notion. Essaie un mot du chapitre, comme « hématie », « concentration » ou « mitose », ou choisis une question ci-dessous.";
            var lesson=book.lessons[index];
            return Has("exemple")?lesson.example:Has("pourquoi") || Has("comment")?lesson.why:lesson.basics;
        }
        void ReadQuestion()
        {
            if(questionKeyboard==null)return;
            if(page!=Page.Explore || sheet!=Sheet.Help)
            {
                questionKeyboard.active=false;questionKeyboard=null;return;
            }
            var status=questionKeyboard.status;
            if(status==TouchScreenKeyboard.Status.Visible)return;
            if(status==TouchScreenKeyboard.Status.Done)
            {
                response=AnswerQuestion(course.Book,P.index,questionKeyboard.text??"");
                answerPage=3;
            }
            questionKeyboard=null;
        }
        float demoStart,nextDemoFrame;
        void PreviewLesson()
        {
            cleanView=false;
            sheet=Sheet.Demo;
            demoStart=Now;nextDemoFrame=0;
            lastVisual=-1;
            Speak("intro");
            Debug.Log($"[Lab] preview={P.index+1}");
        }
        bool Dialog=>sheet!=Sheet.None;
        internal Course course;
        LessonStore store;
        Progress P=>course.P;
        AudioSource speech,sound;
        AudioClip yes,no;
        ResourceRequest pendingClip;
        string narration;
        int browse,inspect;
        float lastActivity,elapsed,noticeUntil;
        bool frozen,autoHint,comparing;
        string notice;
        int lastVisual=-1;
#if UNITY_EDITOR
        internal void UseTestProfile()
        {
            // The original bench tests exercise the full bench, not Discovery's lightweight spatial origin.
            if(ready){ready=false;model.Dispose();model=new LabSpecimen();split=false;offline=false;}
            store.Dispose();
            var folder=System.IO.Directory.CreateDirectory(System.IO.Path.Combine(Application.temporaryCachePath,Guid.NewGuid().ToString("N")));
            store=new LessonStore(folder.FullName);
            course=new Course(course.Book,new Progress());
        }
        internal void TestDiscovery()
        {
            TestTap(Command.Unsure);
            if(P.index>=2){TestTap(Command.Unsure);return;}
            for(int k=0;k<3;k++){
                TestTap(Command.Unsure);
                TestTap(Command.One+k,3);
                if(E.NextBath!=k+1 || P.answer!=-1 || P.mistakes[P.index]!=0)
                    throw new InvalidOperationException("Une observation ne doit pas compter comme réponse");
                TestTap(Command.ContinueNote);
            }
            TestTap(Command.ContinueNote);
            TestTap(Command.One,3);TestTap(Command.ContinueNote);
            TestTap(Command.Two,3);TestTap(Command.ContinueNote);
            if(!E.practical || E.practicalTries!=2)throw new InvalidOperationException("Défi indépendant");
        }
        internal void TestTap(Command id,float seconds=0)
        {
            Activate(id);
            elapsed+=seconds;
            Tick();
            a.ValidateLayout();
            if(stereo)b.ValidateLayout();
        }
#endif
        float lastTime=-1;
        void SetupCourse()
        {
            var book=Chapter.Load();
            var folder=Application.persistentDataPath;
#if UNITY_ANDROID && !UNITY_EDITOR
            // Fixed subdirectory for instrumented course walks. Normal launches keep the pupil's files.
            using(var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using(var activity=unity.GetStatic<AndroidJavaObject>("currentActivity"))
            using(var intent=activity.Call<AndroidJavaObject>("getIntent"))
            {
                if(intent!=null && intent.Call<bool>("getBooleanExtra","lab_qa_r16",false))
                {
                    folder=System.IO.Directory.CreateDirectory(System.IO.Path.Combine(folder,"qa-r16")).FullName;
                    Debug.Log("[Lab] test profile qa-r16");
                    if(intent.Call<bool>("getBooleanExtra","lab_capture_39",false))StartCoroutine(CaptureOffline());
                }
            }
#endif
            store=new LessonStore(folder);
            course=new Course(book,store.Read(book));
            if(source.TryGetComponent<AudioListener>(out var previous))previous.enabled=false;
            left.gameObject.AddComponent<AudioListener>();
            speech=left.gameObject.AddComponent<AudioSource>();
            sound=left.gameObject.AddComponent<AudioSource>();
            speech.playOnAwake=sound.playOnAwake=false;
            speech.volume=P.volume;
            sound.volume=.23f;
            OpenSounds();yes=finishSound;no=keySound;
            fast=true;
            handCalibration=PlayerPrefs.GetFloat("handDepthFactor",1);
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        // Opt-in test profile only. Sample the app's render buffer on a state change.
        System.Collections.IEnumerator CaptureOffline()
        {
            var wait=new WaitForSecondsRealtime(.38f);
            var end=new WaitForEndOfFrame();
            string prior=null;
            int count=0;
            while(count<24)
            {
                yield return wait;
                yield return end;
                if(sessionOn || wantHands || live || split || (page!=Page.Guide && !offline))yield break;
                string key=$"{(opening?1:0)}-{page}-{sheet}-{P.index}-{notePage}-{trial}-{P.answer}-{inspect}-{settings}-{showStats}";
                if(key==prior || Validation || paused)continue;
                prior=key;
                var pic=ScreenCapture.CaptureScreenshotAsTexture();
                if(!pic)continue;
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.persistentDataPath,"qa-r16",$"captureV1-{count++:00}-{page}.png"),pic.EncodeToPNG());
                Destroy(pic);
            }
        }
#endif
        static AudioClip Tone(float a,float b)
        {
            var samples=new float[4800];
            for(int i=0;i<samples.Length;i++)
            {
                float t=i/24000f;
                samples[i]=Mathf.Sin(2*Mathf.PI*(t<.1f?a:b)*t)*.38f*Mathf.Sin(Mathf.PI*(i%2400)/2400);
            }
            var clip=AudioClip.Create("Geste",samples.Length,1,24000,false);
            clip.SetData(samples,0);
            return clip;
        }
        void Chime(bool ok){if(P.volume>0)sound.PlayOneShot(ok?yes:no,P.volume);}
        void Speak(string tag)
        {
            speech.Stop();
            narration=tag;
            pendingClip=P.volume>0 && tag!=null?Resources.LoadAsync<AudioClip>($"Voix/{P.index:00}_{tag}"):null;
        }
        void CloseCourse()
        {
            CloseSounds();store?.Dispose();
            yes=null;
            no=null;
        }
        void CoursePage(Page next)
        {
            if(ready){if(next==Page.Pause || next==Page.Cooling)speech.Pause();return;} ClearSlide();
            cleanView=false;
            if(next!=Page.Pause && next!=Page.Cooling && !(next==Page.Explore && (page==Page.Pause || page==Page.Cooling)))sheet=Sheet.None;
            if(next==Page.Pause || next==Page.Cooling){speech.Pause();return;}
            if(next!=Page.Explore){Speak(null);return;}
            lastActivity=Now;autoHint=false;
            if(page==Page.Pause || page==Page.Cooling){if(!frozen)speech.UnPause();}
            else
            {
                frozen=false;comparing=false;elapsed=P.answer<0?0:3;
                inspect=0;
                if(P.stage==Stage.Practice && P.step==0 && P.answer<0)Orient();
            }
        }
        Vector2 PanelShift(Camera cam,Vector3 anchor)
        {
            Vector3 uv=cam.WorldToViewportPoint(anchor);
            return uv.z>.05f?Vector2.Scale(new Vector2(uv.x-.5f,uv.y-.5f),viewport):new Vector2(3000,0);
        }
        string Guidance=>P.hints==1?"hint":P.hints==2?"cue":"why";
        void CourseTick()
        {
            ReadQuestion();
            if(pendingClip!=null && pendingClip.isDone && !frozen && page==Page.Explore)
            {
                speech.clip=pendingClip.asset as AudioClip;
                if(speech.clip)speech.Play();
                pendingClip=null;
            }
            if(page!=Page.Explore)
            {
                if(page!=Page.Optics)return;
                model.Simulate(0,0,-1,0,1);lastVisual=-1;return;
            }
            if(Validation){lastActivity=Now;}
            if(sheet==Sheet.Demo || (sheet==Sheet.Help && returnSheet==Sheet.Demo))
            {
                if(Now<nextDemoFrame)return;
                nextDemoFrame=Now+1f/30;
                float phase=Mathf.Repeat(Now-demoStart,12f);
                int option=Mathf.Min(2,(int)(phase/4));
                float progress=Mathf.SmoothStep(0,1,Mathf.Clamp01((phase%4)/3));
                model.Simulate(P.index,0,option,progress,0);
                lastVisual=-1;
                lastActivity=Now;
                return;
            }
            bool trackingLoss=wantHands && sessionOn && tier!=LabTier.Spatial;
            if(!Modal && !frozen)
            {
                elapsed+=Time.unscaledDeltaTime;
                if(trackingLoss)lastActivity=Now;
                if(!Collecting && !trackingLoss && !autoHint && inspect==0 && Now-lastActivity>28 && P.stage<Stage.Final && !course.CanAdvance &&
                    !handDrag && (!modality.Hands || streamA.CanPoint || streamB.CanPoint))
                {
                    autoHint=true;course.Help();Speak(Guidance);store.Save(P,"indice-inactivité");
                }
            }
            else lastActivity=Now;
            int choice=P.stage==Stage.Practice?(comparing?P.previous:P.answer):P.stage==Stage.Check?course.L.steps[P.step].correct:-1;
            if(P.stage==Stage.Practice && P.index<2 && trial>=0)
                choice=comparing?previousTrial:trial;
            float t=P.stage==Stage.Check?1:Mathf.Min(1,elapsed/2.6f);
            int hash=(((P.index*5+P.step)*5+choice+1)*4+inspect);
            if(lastVisual!=hash || (inspect==0 && lastTime!=t))
            {
                model.Simulate(P.index,trial>=0 && P.index<2?0:P.step,choice,t,inspect,Reference);
                lastTime=t;lastVisual=hash;
            }
        }
        void Tell(string message)
        {
            notice=message;noticeUntil=Now+4;
        }
        void DescribePart()
        {
            if(inspect>0)Tell(fact==1?"Noyau • Il contient l’essentiel de l’ADN.":fact==2?"Mitochondrie • Elle participe à la production d’ATP.":"La membrane délimite la cellule.");
        }
        void RefreshStep()
        {
            ResetBench();
            ClearSlide();
            inspect=0;elapsed=0;autoHint=frozen=comparing=false;
            lastActivity=Now;noticeUntil=0;
            if(P.stage==Stage.Practice && P.step==0)Orient();
            else Speak(null);
            store.Save(P,"étape",P.stage.ToString());
        }
        bool CourseCommand(Command id)
        {
            if(id==Command.None)return true;
            if(page==Page.Explore && sheet==Sheet.Note && id!=Command.Home && id!=Command.Pause){
                NoteAction(id);return true;
            }
            if(id==Command.Recall && P.stage==Stage.Report){
                if(E.due>0 && DateTime.UtcNow.Ticks>=E.due)OpenNote(PageNote.Recall);
                else Tell("Le rappel sera disponible à la date indiquée.");
                return true;
            }
            if(page==Page.Explore && !Modal && Collecting){
                if(id>=Command.One && id<=Command.Three){
                    RecordBath(id-Command.One,false);return true;
                }
                if(id==Command.ContinueNote && trial>=0 && elapsed>=2.6f){
                    if(handDrag)Cancel("rinçage");
                    if(NewCase){
                        E.practical=GoalMet(trial);ClearSlide();ResetBench();lastVisual=-1;
                        store.Save(P,"fin du défi",E.practical?"réussi":"reprise");
                        if(E.practical)PreviewLesson();
                        return true;
                    }
                    ClearSlide();ResetBench();lastVisual=-1;
                    OpenNote(E.NextBath==3?PageNote.Compare:PageNote.Forecast);return true;
                }
            }
            lastActivity=Now;
            switch(id)
            {
                case Command.TubeA:case Command.TubeB:case Command.TubeC:
                    SelectTube((int)id-(int)Command.TubeA);return true;
                case Command.Microscope:Examine();return true;
                case Command.Diagnostics:diagnostic=!diagnostic;tools=false;return true;
                case Command.ResetTrial:
                    if(P.stage==Stage.Practice && P.index<=2)
                    {
                        int prior=trial;
                        ResetBench();ClearSlide();previousTrial=prior;
                        P.previous=P.answer;P.answer=-1;P.hints=0;
                        comparing=frozen=false;elapsed=0;lastVisual=-1;
                        Speak(null);store.Save(P,"réinitialisation");
                        Tell(P.index<2?"Cuve rincée. Compare les observations au-dessus des tubes.":"Saisis une sonde à droite.");
                    }
                    return true;
                case Command.ToggleHud:cleanView=!cleanView;return true;
                case Command.Demo:
                    if(frozen){frozen=false;speech.UnPause();}
                    PreviewLesson();return true;
                case Command.Proceed:
                    if(sheet==Sheet.Demo){sheet=Sheet.None;lastVisual=-1;Speak(null);}
                    return true;
                case Command.Ask:
                    returnSheet=sheet;sheet=Sheet.Help;answerPage=0;Speak(null);return true;
                case Command.Write:
                    if(!stereo && TouchScreenKeyboard.isSupported && questionKeyboard==null)
                        questionKeyboard=TouchScreenKeyboard.Open("",TouchScreenKeyboardType.Default,true,false,false,false,"Ta question sur le chapitre",160);
                    return true;
                case Command.Explain:answerPage=0;Speak(null);return true;
                case Command.Example:answerPage=1;Speak(null);return true;
                case Command.Reason:answerPage=2;Speak("why");return true;
                case Command.Instructions:sheet=Sheet.Tutorial;return true;
                case Command.Begin:sheet=Sheet.Intro;return true;
                case Command.Source:sheet=Sheet.Sources;return true;
                case Command.Back:
                    if(sheet==Sheet.Help){sheet=returnSheet;Speak(null);}
                    else sheet=Sheet.None;
                    return true;
                case Command.Contents:
                    options=tools=settings=false;
                    browse=P.index;sheet=Sheet.List;return true;
                case Command.Prev:browse=(browse+13)%14;return true;
                case Command.Next:browse=(browse+1)%14;return true;
                case Command.Jump:
                    course.Start(browse);sheet=Sheet.None;store.Save(P,"séquence");
                    if(page==Page.Explore){RefreshStep();ResetModel();tool=wantHands?Command.Move:Command.Rotate;}
                    else sheet=Sheet.Intro;
                    return true;
                case Command.Review:
                    if(P.passed==16383){course.BeginFinal();RefreshStep();sheet=Sheet.None;}
                    return true;
                case Command.Freeze:
                    frozen=!frozen;
                    if(frozen)speech.Pause();else speech.UnPause();
                    return true;
                case Command.Replay:
                    if(P.stage>=Stage.Final)return true;
                    if(P.index<2){
                        Array.Clear(E.observed,0,3);Array.Clear(E.forecast,0,3);E.prediction=0;E.practical=false;
                        Array.Clear(observations,0,3);
                    }
                    else {E.probe=0;E.prediction=0;}
                    course.Start(P.index);RefreshStep();return true;
                case Command.Repeat:
                    if(sheet==Sheet.Demo)demoStart=Now;
                    Speak(narration??"intro");return true;
                case Command.Inspect:
                    model.Organelle(1).localRotation=model.Organelle(2).localRotation=Quaternion.identity;
                    ClearSlide();noticeUntil=0;inspect=(inspect+1)%3;tools=false;Chime(true);return true;
                case Command.Volume:
                    P.volume=P.volume>.9f?0:P.volume<.1f?.45f:1;
                    speech.volume=P.volume;
                    if(P.volume==0){pendingClip=null;speech.Stop();}
                    store.Save(P,null);return true;
                case Command.Log:
                    P.logging=!P.logging;store.Save(P,null);return true;
                case Command.Compare:comparing=!comparing;elapsed=0;return true;
                case Command.Hint:
                    if(P.stage<Stage.Final && !course.CanAdvance)
                    {
                        course.Help();Speak(Guidance);store.Save(P,"indice");
                    }
                    return true;
                case Command.One:case Command.Two:case Command.Three:
                    if(frozen || !course.Answer((int)id-(int)Command.One))return true;
                    ClearSlide();
                    if(P.index<2 && trial>=0){previousTrial=trial;trial=-1;}
                    elapsed=0;comparing=false;inspect=0;autoHint=false;noticeUntil=0;
                    Chime(course.Correct);
                    store.Save(P,P.stage.ToString(),course.Task.choices[P.answer],course.Correct);
                    if(P.stage==Stage.Final)Speak(null);
                    else Speak(course.Correct?P.stage==Stage.Check?"why":null:Guidance);
                    return true;
                case Command.Advance:
                    if(course.CanAdvance && !frozen)
                    {
                        if(P.stage==Stage.Practice && P.step==0 && P.index>=2 && E.probe>0 && E.prediction==0)
                            OpenNote(PageNote.Findings);
                        else if(P.stage==Stage.Check)OpenNote(PageNote.Transfer);
                        else AdvanceStudy();
                    }
                    return true;
                case Command.CalHand:
                    if(hands && hands.GestureReady && hands.EstimatedZ>.2f && hands.EstimatedZ<.8f)
                    {
                        handCalibration=Mathf.Clamp(.40f/hands.EstimatedZ,.7f,1.35f);
                        PlayerPrefs.SetFloat("handDepthFactor",handCalibration);
                        Tell($"Étalonnage relatif  × {handCalibration:F2}");
                    }
                    else Tell("Présente la paume ouverte à 40 cm.");
                    tools=false;
                    return true;
                case Command.MR:case Command.MRHands:case Command.ToggleMode:
                    if(id!=Command.ToggleMode)Activate(Command.VR);
                    return true;
                case Command.Hands:
                    if(offline || !sessionOn){Tell("Réactive la caméra à l’accueil.");tools=false;return true;}
                    tool=wantHands?Command.Rotate:Command.Move;tools=false;return false;
                case Command.Quality:budget.Reset(!fast);return false;
                case Command.Center:tools=false;ClearSlide();return false;
                case Command.Specimen:
                    Pick(aim);DescribePart();
                    return false;
                default:return false;
            }
        }
    }
}


