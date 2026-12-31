using UnityEngine;
using static NeoXR.Diagnostics.LabHud;
namespace NeoXR.Diagnostics
{
    public sealed partial class LabDirector
    {
        static readonly Color Copper=new Color32(128,71,32,252),Night=new Color32(7,19,36,249),Teal=new Color32(11,74,85,252);
        static readonly string[] Labels={
            "NaCl en g/L   •   8 proche de l’équilibre ici, 9 usuel chez l’humain",
            "Épiderme d’oignon   /   Saccharose en g/L, valeurs indicatives",
            "Cytoplasme à gauche   /   Milieu extérieur à droite",
            "Glucose en or   •   Niveau bleu relatif   /   Temps simulé",
            "Intérieur à gauche   /   Na+ doré   •   K+ violet",
            "Matrice  3' TAC GGA ATT 5'    /    Codant  5' ATG CCT TAA 3'",
            "ARNm   5' AUG CCU UAA 3'    /    Ribosome   E   P   A",
            "Code standard   •   CCU, CCC, CCA, CCG = Pro   /   UAA = stop",
            "Modèle 2n = 4   /   Humain typique 2n = 46",
            "Zoom schématique   •   Les échelles changent",
            "Prophase   /   Métaphase   /   Anaphase   /   Télophase",
            "Animal et méristème d’oignon   •   Observe la séparation",
            "Q en bas   •   2Q en haut    /    G1      S      G2      M      G1",
            "Tissu simulé   •   Orange = cellule à contrôler"
        };
        static void Pair(LabHud h,float y,Command a,string x,Command b,string z,bool first=false,bool second=false)
        {
            Button(h,a,x,-222,y,426,first);Button(h,b,z,222,y,426,second);
        }
        static void Txt(LabHud h,string s,float y,float height=54,int size=23,bool bright=false)
            =>h.Put(Command.None,s,0,y,868,height,size,Color.clear,bright);
        static void Card(LabHud h,string title,string caption)
        {
            h.Put(Command.None,"",0,0,946,615,14,Night);
            Txt(h,title,230,68,40);
            h.Put(Command.None,"",0,191,81,3,14,new Color(.94f,.69f,.41f));
            Txt(h,caption,152,62,24,true);
        }
        void Draw(LabHud h)
        {
            if(Calibrating){Optics(h);return;}
            if(page==Page.Guide)
            {
                const float x=-253;
                h.Put(Command.None,"",x,0,482,606,14,Night);
                h.Brand(x-162,222);
                h.Put(Command.None,"BANGRE   NÉO   LAB",x+38,224,308,57,27,Color.clear,true);
                h.Put(Command.None,"La vie cellulaire",x,126,432,82,51,Color.clear);
                h.Put(Command.None,"Biologie     /     Terminale D",x,70,409,46,23,Color.clear,true);
                h.Put(Command.None,"",x,37,361,2,14,new Color(.88f,.67f,.42f,.74f));
                Button(h,Command.Headset,"Entrer en VR",x,-23,394,true);
                Button(h,Command.Phone,"Téléphone",x-103,-107,188);
                Button(h,Command.Offline,"Sans caméra",x+103,-107,188);
                h.Put(Command.None,permissionPending?"Autorise la caméra avant de mettre le casque.":"La caméra suit tes mains et tes déplacements. Les images restent sur ton téléphone.",x,-191,417,82,20,Color.clear);
                h.Put(Command.None,"BURKINA FASO      •      V1",x,-256,380,40,17,Color.clear,true);
                return;
            }
            if(sheet==Sheet.Tutorial)
            {
                Card(h,"Les gestes du laboratoire","Touche une commande ou vise-la pendant 2,4 secondes en VR.");
                Txt(h,"Avec la main droite, pince un tube, déplace-le au-dessus de la cuve puis incline-le. Redresse-le pour arrêter le débit.",50,103,24);
                Txt(h,"Sans caméra, touche une concentration ou déplace une lame vers le microscope. Tu peux écouter à nouveau la consigne.",-67,104,24,true);
                Pair(h,-205,Command.Back,"Retour",Command.Begin,"Entrer au laboratoire",false,true);return;
            }
            if(page==Page.Pause || page==Page.Cooling)
            {
                bool hot=page==Page.Cooling && metrics.Thermal>=1;
                Card(h,hot?"Téléphone trop chaud":"Pause","La caméra et le suivi des mains sont à l’arrêt.");
                Txt(h,hot?"Retire le casque et laisse refroidir le téléphone.":"Reprends dans une zone dégagée. La scène sera recentrée.",12,124,26);
                if(!hot)Pair(h,-155,Command.Resume,"Reprendre",Command.Home,"Accueil",true);
                return;
            }
            if(page==Page.Explore && sheet==Sheet.Note){DrawNote(h);return;}
            if(page==Page.Explore && sheet==Sheet.Demo)
            {
                h.Put(Command.None,course.L.title,0,262,856,58,30,Ink,true);
                h.Put(Command.None,course.L.intro,0,175,856,110,23,Ink);
                h.Put(Command.None,course.L.basics,0,-125,856,108,23,Ink,true);
                Button(h,Command.Repeat,"Revoir",-290,-235,260);
                Button(h,Command.Ask,"Une question ?",0,-235,298);
                Button(h,Command.Proceed,"À moi !",290,-235,260,true);
                return;
            }
            if(page==Page.Explore && sheet==Sheet.Help)
            {
                Card(h,"Awa   /   Biologie",stereo?course.L.title:"");
                if(!stereo)Button(h,Command.Write,"Écrire une question",0,155,520);
                Txt(h,answerPage==0?course.L.basics:answerPage==1?course.L.example:answerPage==3?response:course.L.why,34,166,25,true);
                Button(h,Command.Explain,"Quels mots ?",-292,-111,276,answerPage==0);
                Button(h,Command.Example,"Un exemple ?",0,-111,286,answerPage==1);
                Button(h,Command.Reason,"Pourquoi ?",292,-111,276,answerPage==2);
                Pair(h,-215,Command.Demo,"Revoir la démo",Command.Back,"Retour",false,true);
                return;
            }
            if(sheet==Sheet.Sources)
            {
                Card(h,"Références","Écoles au Burkina   /   Terminale D   •   Vie cellulaire, S01 à S14");
                Txt(h,"OpenStax Biology 2e   •   chapitres 5, 10 et 15",72);
                Txt(h,"Schémas hors échelle et valeurs illustratives. Validation pédagogique à compléter avec un professeur de SVT.",-20,108);
                Txt(h,"Voix française générée avec Sound de ChatGPT",-130);
                Button(h,Command.Back,"Retour",0,-227,410,true);return;
            }
            if(sheet==Sheet.List)
            {
                var l=course.Book.lessons[browse];
                Card(h,$"S{browse+1:00}    {l.title}",Chapter.Station(browse)+"    /    Étape "+Chapter.Checkpoint(browse)+" sur 7");
                Txt(h,l.goal,66,74);Txt(h,P.Complete(browse)?"Vérification terminée":"À explorer",0,53,23,true);
                Pair(h,-85,Command.Prev,"Précédente",Command.Next,"Suivante");
                Pair(h,-208,Command.Back,"Retour",Command.Jump,"Faire cette activité",false,true);return;
            }
            if(sheet==Sheet.Intro)
            {
                Card(h,"Prise en main",stereo?"Vise un bouton pendant 2,4 s ou utilise le toucher.":"Touche une commande ou fais glisser le modèle pour le tourner.");
                Txt(h,"Montre la main ouverte. Vise avec l’index. Pince brièvement puis relâche pour choisir. Maintiens la pince pour saisir.",62,112,23);
                Txt(h,"Droite pour déplacer, gauche pour tourner, deux mains pour agrandir.\nReste sur place. Arrête au moindre inconfort.",-56,92,22,true);
                Pair(h,-159,Command.Back,"Retour",Command.VR,"Entrer sans les mains",false,true);
                if(!offline && Authorized()){
                    if(stereo)Button(h,Command.VRHands,"Entrer avec les mains",0,-238,814,true);
                    else Pair(h,-238,Command.MR,"Sur ma caméra",Command.VRHands,"Avec les mains",false,true);
                }
                return;
            }
            if(showStats)
            {
                Card(h,"Mesures locales",stereo?"Casque":"Téléphone");Txt(h,metrics.Panel,-22,294,20);
                if(page==Page.Home)Pair(h,-238,Command.Validation,"Banc de test • TSV",Command.Close,"Retour",false,true);
                else Button(h,Command.Close,"Retour",0,-238,426,true);
                return;
            }
            if(settings)
            {
                Card(h,"Confort et confidentialité","Profil local   /   Aucune connexion requise");
                Pair(h,73,Command.Quality,fast?"Adaptatif • cible 60":"Économie • 30",Command.Stats,"Mesures");
                Pair(h,-9,stereo?Command.Calibrate:Command.Log,stereo?"Régler les lentilles":P.logging?"Journal activé":"Journal désactivé",Command.Aim,"Recentrer la visée • 2,4 s");
                Pair(h,-91,Command.Volume,$"Son   {P.volume*100:0} %",Command.Swap,swapHands?"Mains inversées":"Inverser les mains");
                Pair(h,-166,Command.Mentor,hideTeacher?"Afficher Awa":"Masquer Awa",Command.Motion,reducedMotion?"Mouvement réduit":"Mouvement normal");
                Pair(h,-245,Command.Guide,"Changer de mode",Command.Close,"Retour",false,true);return;
            }
            if(page==Page.Home)
            {
                float x=stereo?0:-228;
                h.Put(Command.None,"",x,0,535,610,14,Night);
                h.Brand(x-189,225);
                h.Put(Command.None,"BANGRE   NÉO   LAB",x+31,225,349,52,26,Color.clear,true);
                h.Put(Command.None,"La vie cellulaire",x,142,476,72,46,Color.clear);
                h.Put(Command.None,P.stage==Stage.Report?$"Bilan   •   {course.Score} / 14":P.stage==Stage.Final?"Évaluation finale":$"S{P.index+1:00}    {course.L.title}",x,83,481,52,25,Color.clear,true);
                for(int step=0;step<7;step++)
                    h.Put(Command.None,"",x+(step-3)*62,43,54,6,14,P.Checkpoints>step?Mint:Tile);
                h.Put(Command.None,$"{P.Checkpoints} / 7 étapes validées     •     "+(stereo?"Casque VR":offline?"Sans caméra":"Téléphone"),x,12,465,40,20,Color.clear);
                Button(h,Command.Begin,P.stage==Stage.Report?"Voir mon bilan":P.passed!=0 || P.answer>=0 || P.step>0?"Reprendre la séance":"Commencer",x,-51,459,true);
                Button(h,Command.Contents,"14 expériences",x-119,-131,222);
                Button(h,Command.Instructions,"Mode d’emploi",x+119,-131,222);
                Button(h,Command.Settings,"Réglages",x-119,-210,222);
                Button(h,Command.Source,"Sources",x+119,-210,222);
                h.Put(Command.None,failed?"Caméra indisponible. Mode tactile actif.":"Schémas hors échelle    •    Sauvegarde locale",x,-267,482,41,18,Color.clear,true);
                return;
            }
            if(Validation){ValidationControls(h);return;}
            if(tools || options)
            {
                Card(h,"Manipulation",wantHands?"Droite • déplacer et orienter    Gauche • tourner    Deux • taille":"Glisse sur l’échantillon pour appliquer l’outil sélectionné.");

                Pair(h,76,Command.Rotate,"Tourner",Command.Move,"Déplacer",tool==Command.Rotate,tool==Command.Move);
                Pair(h,-4,Command.Nearer,"Rapprocher",Command.Farther,"Éloigner");
                Pair(h,-84,Command.Hands,wantHands?"Couper les mains":"Activer les mains",Command.CalHand,"Calibrer à 40 cm");
                Pair(h,-164,Command.Volume,$"Son   {P.volume*100:0} %",Command.Contents,"Changer de séquence");
                Button(h,Command.Home,"Accueil",-292,-244,276);
                Button(h,Command.Diagnostics,diagnostic?"Mesures • oui":"Mesures • non",0,-244,280);
                Button(h,Command.Close,"Retour",292,-244,276,true);return;
            }
            if(P.stage==Stage.Report)
            {
                var l=course.Book.lessons[browse];
                Card(h,$"Bilan    {course.Score} / 14","Première réponse au test   •   L’explication orale reste à vérifier");
                Txt(h,$"S{browse+1:00}    {l.title}    /    "+E.Status((P.examMask & 1<<browse)!=0,System.DateTime.UtcNow.Ticks),87,59,25,true);
                Txt(h,l.exam.results[0],8,86,23);
                Pair(h,-76,Command.Prev,"Précédent",Command.Next,"Suivant");
                Pair(h,-158,Command.Jump,"Refaire la séquence",Command.Review,"Repasser le test");
                if(E.due>0 && System.DateTime.UtcNow.Ticks>=E.due)
                    Pair(h,-242,Command.Home,"Accueil",Command.Recall,"Rappel sans aide");
                else {
                    Button(h,Command.Home,"Accueil",-222,-242,426,true);
                    h.Put(Command.None,E.due==0?"Transfert à faire":"Rappel le "+new System.DateTime(E.due).ToString("dd/MM"),222,-242,426,66,23,Tile);
                }
                return;
            }
            if((cleanView || (handDrag && !Modal)) && !Collecting)
            {
                Button(h,Command.ToggleHud,"Afficher",0,-272,220,true);
                if(flowing || Now<noticeUntil)
                    h.Put(Command.None,flowing?"Versement en cours. Redresse le tube pour arrêter.":notice,0,263,868,60,23,Ink);
                return;
            }
            if(Collecting){DrawBath(h);return;}
            DrawTask(h);
        }
        int cachedTitle=-1;
        string taskTitle;
        void DrawTask(LabHud h)
        {
            var task=course.Task;
            bool exam=P.stage==Stage.Final;
            bool action=P.stage==Stage.Practice;
            int key=100*P.index+10*(int)P.stage+P.step;
            if(cachedTitle!=key)
            {
                cachedTitle=key;
                taskTitle=exam?$"Test final    {P.index+1} / 14":$"S{P.index+1:00}    {course.L.title}    •    "+(action?$"{P.step+1}/{course.L.steps.Length}":"Vérification");
            }
            h.Put(Command.Pause,"Pause",-392,274,118,65,22,Tile);
            h.Put(Command.ToggleHud,"Masquer",-259,274,130,65,22,Tile);
            if(!exam)h.Put(Command.Ask,"Aide",259,274,130,65,22,Tile);
            h.Put(Command.None,taskTitle,0,274,371,65,22,Ink,true);
            h.Put(Command.Tools,"Outils",392,274,118,65,22,Tile);
            h.Put(Command.None,task.prompt,0,199,902,65,27,Ink);
            string label=action?Labels[P.index]:exam?"Choisis ta réponse. Le corrigé apparaît ensuite.":course.L.goal;
            if(action && P.step==0 && P.index>=2 && P.answer<0 && E.prior!=course.L.quiz.correct+1)label=course.L.cue;
            if(Transport)label="Fais passer les sondes de droite à gauche. Essaie aussi le canal central.";
            if(WetLab && P.step==0 && P.answer<0 && elapsed<6)label=wantHands?"Main droite • pince un tube, soulève-le et incline-le au-dessus de la cuve.":"Glisse un tube sur le microscope ou choisis sa concentration en bas.";
            if(mr && !live && P.answer<0)label="Recherche du suivi spatial. La salle virtuelle reste disponible.";
            if(WetLab && prepared>=0)label="Sélectionne le microscope pour observer ta préparation.";
            if(!exam && P.hints>0 && !course.CanAdvance)
                label=action && P.answer>=0 && elapsed<2.6f ? course.Feedback : course.Hint;
            if(P.answer>=0 && (course.CanAdvance || P.hints==0))label=comparing?"Comparaison   /   Avant le dernier choix":course.Feedback;
            if(frozen)label="Temps arrêté. Choisis Relancer pour poursuivre.";
            else if(inspect>0)label=inspect==1?"Cellule animale   /   Noyau violet, mitochondries corail":"Glisse le noyau et les mitochondries vers leur emplacement.";
            if(offscreen)label="Modèle hors champ   /   Utilise Recentrer";
            if(wantHands && tier!=LabTier.Spatial && !timedOut && P.answer<0)label="Suivi perdu. Vise une commande 2,4 s ou utilise le toucher.";
            if(wantHands && (timedOut || handFailed) && P.answer<0)label="Mains indisponibles. Vise une commande ou utilise le toucher.";
            if(Now<noticeUntil)label=notice;
            if(store.Failure || store.Overflow)label=store.Failure?"Échec de sauvegarde locale":"Journal saturé. Progression conservée.";
            if(trial>=0 && !comparing && inspect==0 && !frozen && Now>=noticeUntil)
                label=course.Task.choices[trial]+"   •   "+course.Task.results[trial];
            // Leave a clear projected lane through the receiver and tube rack.
            bool wet=PracticeBench && P.index<2;
            float row=wet?-143:0;
            float keyPitch=wet?104:147;
            h.Put(Command.None,label,row,-126,wet?612:PracticeBench?572:880,70,22,Ink,true);
            if(course.CanAdvance)
            {
                h.Put(Command.Advance,frozen?"Relance le temps":exam && P.index==13?"Mon bilan":!action && !exam?"Cas nouveau":"Continuer",wet?16:240,-205,wet?294:383,65,26,Teal,true);
                string msg=course.Correct?(action?"Observation validée":"Bonne réponse"):task.choices[task.correct];
                h.Put(Command.None,msg,wet?-296:-196,-205,wet?306:470,65,24,course.Correct?Tile:Copper);
            }
            else for(int i=0;i<3;i++)
                h.Put((Command)((int)Command.One+i),task.choices[i],row+(i-1)*(wet?208:296),-205,wet?196:284,65,24,P.answer==i?Copper:Teal,P.hints>=3 && i==task.correct);
            void Key(int n,Command c,string text,bool on=false)=>h.Put(c,text,row+(n-2.5f)*keyPitch,-281,keyPitch-10,66,wet?20:22,on?Accent:Tile,on);
            Key(0,Command.Center,"Recentrer",offscreen);
            Key(1,Command.Freeze,frozen?"Relancer":"Figer",frozen);
            if(!exam)
            {
                if(PracticeBench)Key(2,Command.ResetTrial,"Rincer");
                else Key(2,Command.Repeat,"Réécouter");
                if(!course.CanAdvance)Key(3,Command.Hint,"Indice");
                else if(action)Key(3,Command.Compare,comparing?"Après":"Avant",comparing);
                Key(4,Command.Replay,"Refaire");
                Key(5,Command.Inspect,inspect==0?"Cellule":inspect==1?"Isoler":"Remonter",inspect>0);
            }
        }
    }
}
