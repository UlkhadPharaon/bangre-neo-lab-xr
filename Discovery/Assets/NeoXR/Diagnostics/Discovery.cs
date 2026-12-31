using UnityEngine;
using UnityEngine.XR.ARFoundation;
using static NeoXR.Diagnostics.LabHud;
namespace NeoXR.Diagnostics {
 public sealed partial class LabDirector {
 [System.Serializable] class ScriptBook {public string[] fr,en;}
 ScriptBook script;
 float slowStart=-1; int lang,quality,lesson,step,clipId=-1,chapterIntro,armed,trained=-1;
 float entered,acted=-100,protectUntil;
 bool playingAction,done,incorrect,spatialIntro,ready,showLesson;
 enum Screen3 {Language, Welcome, Library, Settings, Training, Course, ExploreModel}
 Screen3 view,previous;
 MicroWorld micro;
 string L(string fr,string en)=>lang==1?en:fr;
 string Line(int i)=>(lang==1?script.en:script.fr)[i];
 bool LowSpec=>SystemInfo.systemMemorySize<3800 || SystemInfo.processorCount<6;
 enum InputChoice { Auto, Minimal, Spatial, Hands }
 InputChoice selectedInput,applied;
 bool controlTrial;
 static InputChoice ResolveInput(InputChoice choice,bool low)=>choice==InputChoice.Auto?(low?InputChoice.Minimal:InputChoice.Hands):choice;
 bool HandFeed=>sessionOn && roomLock.Open && wantHands && ((hands && hands.enabled && hands.FreshImage)||(otherHand && otherHand.enabled && otherHand.FreshImage));
 bool PointingNow=>streamA.CanPoint || streamB.CanPoint;
 int Control=>HandFeed?5:tier==LabTier.Touch?3:4;
 string ActualInput=> (tier==LabTier.Spatial?"6DOF":tier==LabTier.Touch?L("Tactile","Touch"):"3DOF")+
   (HandFeed && modality.Hands?(PointingNow?(streamA.CanPoint && streamB.CanPoint?L(" • Deux mains"," • Both hands"):L(" • Main"," • Hand")):L(" • Recherche"," • Searching")):tier==LabTier.Touch?"":L(" • Visée"," • Gaze"));
 string InputHelp(){
  if(applied==InputChoice.Minimal)return selectedInput==InputChoice.Auto?L("Auto • profil léger. Choisis un autre mode pour tester la caméra.","Auto • light profile. Select another mode to try the camera."):L("Mode minimal • caméra éteinte","Minimal mode • camera off");
  if(permissionPending)return L("Autorise la caméra pour démarrer.","Allow camera access to start.");
  if(!Authorized())return L("Autorise la caméra dans les paramètres Android, puis réessaie.","Allow the camera in Android settings, then retry.");
  if(ARSession.state==ARSessionState.Unsupported)return L("ARCore indisponible sur cet appareil. Visée ou tactile uniquement.","ARCore unavailable on this device. Use gaze or touch.");
  if(retryAt>0)return L("Nouvelle tentative en cours…","Reconnecting…");
  if(timedOut)return L("Pas de suivi. Vérifie les services Google Play pour la RA, puis réessaie.","Tracking unavailable. Check Google Play Services for AR and retry.");
  if(ARSession.state==ARSessionState.NeedsInstall || ARSession.state==ARSessionState.Installing)return L("Installe les services Google Play pour la RA.","Install Google Play Services for AR.");
  if(wantHands && hands && !hands.enabled && otherHand && !otherHand.enabled)return L("Détection des mains indisponible. Réessaie.","Hand detector unavailable. Retry.");
  if(HandFeed && !PointingNow){
   if(hands && hands.Light>=0 && hands.Light<42)return L("Éclaire ta paume. Évite le contre-jour.","Light your palm from the front. Avoid backlighting.");
   return L("Main ouverte à 30–45 cm de la caméra arrière. Laisse le décor visible autour.","Open your hand 30–45 cm from the rear camera. Keep the room visible around it.");
  }
  if(HandFeed && PointingNow)return L("Main repérée. Pointe la cible, pince puis relâche.","Hand found. Point at the target, pinch, then release.");
  if(tier!=LabTier.Spatial)return L("Recherche 6DOF • déplace lentement le téléphone face à une surface éclairée et texturée.","Finding 6DOF • move slowly across a well-lit, textured surface.");
  if(wantHands && !HandFeed)return L("En attente des images pour les mains…","Waiting for hand camera frames…");
  return L("Suivi de position actif • déplace-toi légèrement sur le côté.","Position tracking active • move slightly sideways.");
 }
 void InitDiscovery(){
  script=JsonUtility.FromJson<ScriptBook>(Resources.Load<TextAsset>("Discovery/Words").text);
  lang=PlayerPrefs.GetInt("lang",-1);
  view=lang<0?Screen3.Language:Screen3.Library;
  quality=PlayerPrefs.GetInt("preset",LowSpec?0:SystemInfo.systemMemorySize>=7600?2:1);
  fast=quality>0;offline=true;
  var legacy=PlayerPrefs.GetInt("camera",1)==0?InputChoice.Minimal:PlayerPrefs.GetInt("hands",1)==0?InputChoice.Spatial:InputChoice.Auto;
  selectedInput=(InputChoice)Mathf.Clamp(PlayerPrefs.GetInt("input13",(int)legacy),0,3);
  split=PlayerPrefs.GetInt("headset13",0)==1;
  micro=new MicroWorld(); ready=true;
 }
 void Voice(int i){
  clipId=i;speech.Stop();
  if(i<0)return;
  speech.clip=Resources.Load<AudioClip>("Discovery/"+lang+"_"+i);
  if(speech.clip)speech.Play();
 }
 void Go(Screen3 s,int voice=-1){
  view=s;entered=Now;Voice(voice);ResetDwell();suppressUntil=Now+.55f;if(page!=Page.Explore)menuReset=true;
 }
 void Library(){
  controlTrial=false;offline=true;Navigate(Page.Home);Go(Screen3.Library);
 }
 void StartClass(int i,int at=0){
  lesson=i;step=at;trained=-1;spatialIntro=false;
  StopSession();failed=timedOut=false;permissionStart=0;
  applied=ResolveInput(selectedInput,LowSpec);
  offline=applied==InputChoice.Minimal;
  wantHands=applied==InputChoice.Hands;
  Debug.Log($"[Lab] requested={selectedInput} resolved={applied} quality={quality} camera={Authorized()}");
  if(!offline && !Authorized())Request();
  Navigate(Page.Explore);Go(Screen3.Training);
 }
 void Section(int i){
  ClearObjectGrip();if(lesson==3){ChemistryStep(i);return;}
  step=i;armed=0;incorrect=done=playingAction=false;
  PlayerPrefs.SetInt("last",lesson*10+i);PlayerPrefs.Save();
  Go(Screen3.Course,6+8*lesson+i);
 }
 void Protect(int pressure){
  if(page==Page.Explore && Now>settleUntil && metrics.Fps>0 && metrics.Fps<24){
   if(slowStart<0)slowStart=Now;
   if(Now-slowStart>3)pressure=Mathf.Max(1,pressure);
  }else slowStart=-1;
  if(pressure>0)protectUntil=Now+35;
 }
 bool DemoStep=>step==2||step==5;
 bool Practice=>step==3||step==6;
 float DemoTime=>Mathf.Max(2.6f,speech.clip?speech.clip.length*.58f:3f);
 float Effect=>DemoStep?Mathf.SmoothStep(0,1,(Now-entered-1)/DemoTime):playingAction?Mathf.SmoothStep(0,1,(Now-acted)/3.2f):step==4||step==7?1:0;
 void DiscoveryTick(){
  model.Root.gameObject.SetActive(false);model.Room.SetActive(false);
  if(opening)return;
  if(view==Screen3.Training && !permissionPending && page==Page.Explore){
   if(mappingRoom && !spatialIntro){spatialIntro=true;Voice(33);trained=-1;}
   if(mappingRoom)trained=-1;
   if(!mappingRoom && !speech.isPlaying && trained!=Control && Now-entered>.8f &&
      (!sessionOn || !wantHands || HandFeed || Now-roomReadyAt>3) && (trained!=5 || !sessionOn || !wantHands)){
    trained=Control;Voice(trained);
   }
  }
  if(view==Screen3.Course && !Chem && playingAction && Now-acted>3.35f && page==Page.Explore)Section(step+1);
  WorkshopTick();
  showLesson=(Exploring || (view==Screen3.Course && !Chem)) && page==Page.Explore;
  micro.free=Exploring;micro.rotation=labRotation;micro.scale=labZoom;
  micro.Show(showLesson,lesson,Exploring?(secondExample?6:3):step,Exploring?(showAfter?1:0):Effect,origin,quality,Now<protectUntil,Exploring?3:Now-entered);
 }
 string Title(int i)=>i==0?L("Le globule rouge","The red blood cell"):i==1?L("La peau de l’oignon","Onion skin"):L("Les échanges cellulaires","Cell transport");
 string ActionName(bool second)=>lesson==0?(second?L("Bain très salé","Salty bath"):L("Bain peu salé","Low salt bath")):
  lesson==1?(second?L("Eau douce","Fresh water"):L("Bain sucré","Sugar solution")):
  second?L("Vésicule","Vesicle"):armed==0?L("Grain doré","Golden grain"):L("Membrane","Membrane");
 void DiscoveryUI(LabHud h){
  h.Shift=Vector2.zero;
  if(opening)return;
  void Bar(string s,float y,int size=25,float height=62)=>h.Put(Command.None,s,0,y,902,height,size,Night);
  void B(Command c,string s,float x,float y,float w=232,bool gold=false)=>Button(h,c,s,x,y,w,gold);
  string next=L("Continuer","Continue"),back=L("Retour","Back"),replay=L("Réécouter","Listen again");
  if(page==Page.Cooling || page==Page.Pause){
   Bar(page==Page.Cooling?L("Pause pour laisser refroidir le téléphone.","Cooling down. Let your phone rest."):L("Cours en pause","Lesson paused"),42);
   if(metrics.Thermal<1)B(Command.Resume,L("Reprendre","Resume"),0,-65,280,true);return;
  }
  if(Exploring || Chem){WorkshopUI(h);return;}
  if(view!=Screen3.Course)h.Put(Command.None,"",0,0,944,606,14,Night);
  if(view==Screen3.Language || view==Screen3.Welcome){
   Bar("BANGRÉ   /   NEO LAB",225,36);
   if(view==Screen3.Language){
    Bar("Choisis ta langue   •   Choose your language",66,29);
    B(Command.One,"Français",-180,-58,330,true);B(Command.Two,"English",180,-58,330);return;
   }
   Bar(Line(chapterIntro),35,30,237);
   B(Command.Home,L("Passer","Skip"),-286,-201);B(Command.Repeat,replay,0,-201);B(Command.Next,next,286,-201,233,true);return;
  }
  if(view==Screen3.Library){
   Bar(L("Le laboratoire","The laboratory"),262,36);
   Bar(L("Commence par le premier cours ou explore à ton rythme.","Start with the first lesson or explore at your own pace."),204,21);
   for(int i=0;i<3;i++)B((Command)((int)Command.One+i),"0"+(i+1)+"     /     "+Title(i)+(PlayerPrefs.GetInt("ok"+i)==1?L("     •   Terminé","     •   Complete"):""),0,132-i*79,782,i==0);
   B(Command.Probe,"04     /     "+L("Chimie en couleurs","Colour chemistry")+(PlayerPrefs.GetInt("ok3")==1?L("     •   Terminé","     •   Complete"):""),0,-105,782);
   B(Command.Settings,L("Réglages","Settings"),-283,-208);
   B(Command.Guide,L("Bienvenue","Welcome"),0,-208);
   if(PlayerPrefs.HasKey("last"))B(Command.Resume,L("Reprendre","Resume"),283,-208);return;
  }
  if(view==Screen3.Settings){
   Bar(PhoneMenu?L("Touche un mode de contrôle","Tap a control mode"):L("Mode de contrôle","Control mode"),262,32);
   B(Command.Allow,"Auto",-342,185,177,selectedInput==InputChoice.Auto);
   B(Command.Offline,L("Minimal • 3DOF","Minimal • 3DOF"),-123,185,238,selectedInput==InputChoice.Minimal);
   B(Command.VR,L("6DOF • visée","6DOF • gaze"),110,185,206,selectedInput==InputChoice.Spatial);
   B(Command.Hands,L("6DOF + mains","6DOF + hands"),334,185,218,selectedInput==InputChoice.Hands);
   Bar(page==Page.Explore?L("En cours • ","Active • ")+ActualInput:L("Choisis un mode puis teste-le avec la cible.","Choose a mode, then try it on the target."),112,23);
   string State(bool on)=>on?L("Oui","On"):L("Non","Off");
   B(Command.Swap,lang==0?"English":"Français",-290,42,260);
   B(Command.Quality,new[]{ "Performance",L("Haute qualité","High quality"),"Ultra"}[quality],0,42,290);
   B(Command.Split,L("Casque • ","Headset • ")+State(split),290,42,260);
   B(Command.Volume,L("Voix • ","Voice • ")+State(speech.volume>0),-207,-48,390);
   B(Command.Light,L("Musique • ","Music • ")+(musicLevel==0?L("Non","Off"):musicLevel==1?L("Discrète","Soft"):L("Présente","Full")) ,207,-48,390);
   Bar(selectedInput==InputChoice.Minimal?L("Sans caméra • visée ou tactile","Camera off • gaze or touch"):selectedInput==InputChoice.Auto?L("Le téléphone choisit selon ses capacités.","Your phone selects a mode based on its hardware."):L("Caméra arrière et ARCore requis. La qualité graphique est indépendante.","Rear camera and ARCore required. Graphics quality is independent."),-134,22,80);
   B(Command.Back,previous==Screen3.Library?back:L("Appliquer","Apply"),-207,-229,390);
   B(Command.Retry,L("Appliquer et tester","Apply and test"),207,-229,390,true);return;
  }
  if(view==Screen3.Training){
   if(mappingRoom){
    Bar(wantHands?L("1 sur 2   •   Repérons la pièce","1 of 2   •   Map the room"):L("Repérons la pièce","Map the room"),252,33);
    Bar(L("Garde les mains hors du champ de la caméra arrière. Reste sur place dans un espace dégagé.","Keep your hands out of the rear camera’s view. Stay in one spot with space around you."),152,26,118);
    Bar(L("Vise une table ou un mur avec des détails, bien éclairé. Déplace doucement le téléphone de gauche à droite.","Face a well-lit table or wall with visible details. Move your phone slowly from side to side."),33,25,108);
    float p=roomLock.Progress;
    string status=p>0?L("Position détectée • encore ","Position found • hold for ")+Mathf.Max(1,Mathf.CeilToInt(3*(1-p)))+" s":
      Now-entered>9?L("Recherche… essaie une autre surface, sans reflet.","Still looking… try another surface without glare."):L("Recherche de points de repère…","Looking for landmarks…");
    Bar(status,-76,24);
    h.Put(Command.None,"",0,-129,720,10,12,Tile);
    if(p>0)h.Put(Command.None,"",-360+360*p,-129,720*p,10,12,Accent);
    B(Command.Home,L("Accueil","Home"),-310,-226,200);
    B(Command.Settings,L("Réglages","Settings"),308,-226,212);
    if(Now-entered>7)B(Command.Offline,L("Sans caméra","Skip camera"),0,-226,320);
    return;
   }
   Bar((HandFeed?L("2 sur 2   •   ","2 of 2   •   "):"")+ActualInput,262,32);
   Bar(InputHelp(),183,23,80);
   Bar(clipId<0?L("Préparation…","Getting ready…"):Line(clipId),75,24,126);
   if(trained>=0){
    h.Put(Command.Begin,L("Cible","Target"),130,-66,240,74,28,new Color32(168,92,21,255));
    float z=Mathf.Repeat(Now-entered,2.4f)/2.4f;
    if(z<.84f)h.Put(Command.None,"",Mathf.Lerp(-180,130,Mathf.SmoothStep(0,1,z*2)),Mathf.Lerp(-9,-66,Mathf.SmoothStep(0,1,z*2)),18,18,14,Color.white);
   }
   B(Command.Home,L("Accueil","Home"),-354,-222,161);
   B(Command.Repeat,replay,-146,-222,211);
   B(Command.Aim,L("Recentrer","Recenter"),84,-222,216);
   B(Command.Settings,L("Réglages","Settings"),323,-222,220);return;
  }
  string phase=done?L("Bravo","Well done"):playingAction?L("Observe","Watch"):Practice?L("À toi","Your turn"):DemoStep?L("Démonstration","Demonstration"):step==7?L("Bilan","Review"):L("Découverte","Discovery");
  Bar(Title(lesson)+"    /    "+(step+1)+" · 8    /    "+phase,275,26);
  Bar(Line(clipId),-125,24,122);
  string note=lesson==0?(step==0?L("Disque biconcave","Biconcave disc"):step==1?L("Bleu • eau","Blue • water"):step<5?L("Entrée nette d’eau","Net water gain"):L("Sortie nette d’eau","Net water loss")):
   lesson==1?(step<2?L("Violet • vacuole","Purple • vacuole"):step<5?L("Paroi fixe","Fixed wall"):L("Retour de l’eau","Water returns")):
   step<5?L("Or • particule","Gold • particle"):L("Poche • vésicule","Pocket • vesicle");
  if(!Practice||playingAction)h.Put(Command.None,note,-353,26,217,50,20,Teal);
  if(DemoStep){
   string target=lesson==2 && step==2 && Effect>.15f?L("Membrane","Membrane"):ActionName(step==5);
   h.Put(Command.None,target,347,90,218,58,22,Teal);
   h.Put(Command.None,"",347,55,Mathf.Max(2,200*Effect),4,14,Accent);
  }
  B(Command.Home,L("Accueil","Home"),-385,-248,148);
  B(Command.Repeat,replay,-200,-248,192);
  B(Command.Aim,L("Recentrer","Recenter"),-377,202,168);
  if(!playingAction)B(Command.Inspect,L("Explorer","Explore"),-376,119,169,true);
  if(!playingAction)B(Command.Settings,L("Réglages","Settings"),377,202,168);
  if(Practice && !playingAction){
   if(lesson==2 && step==3)B(Command.Begin,ActionName(false),armed==0?330:-338,armed==0?38:-22,220,true);
   else B(Command.Begin,ActionName(step==6),162,-248,322,true);
   if(Now-entered>10)B(Command.Prev,L("Revoir","Replay"),375,124,164);
  }else if(step==7&&!done){
   B(lesson==1?Command.Two:Command.One,lesson==1?L("Paroi","Wall"):lesson==2?L("Phagocytose","Phagocytosis"):ActionName(false),29,-248,218);
   B(lesson==1?Command.One:Command.Two,lesson==1?L("Vacuole","Vacuole"):lesson==2?L("Exocytose","Exocytosis"):ActionName(true),284,-248,260);
   B(Command.Prev,L("Revoir","Replay"),375,-12,164);
  }else if(!playingAction){
   B(Command.Prev,back,1,-248,158);
   if(!DemoStep || Effect>.98f)B(Command.Next,done?L("Cours suivants","All lessons"):next,272,-248,310,true);
  }
  if(mappingRoom)h.Put(Command.None,L("Retire la main • vise le décor","Lower hand • face the room"),0,201,548,54,22,Night);
  else h.Put(Command.None,ActualInput+(Now<protectUntil?L(" • Éco"," • Eco"):""),0,205,445,40,19,Night);
 }
 void DiscoveryClick(Command id){
  if(opening||id==Command.None)return;
  if(id==Command.Resume&&(page==Page.Cooling||page==Page.Pause)){if(metrics.Thermal<1){if(view==Screen3.Course || Exploring || view==Screen3.Training)StartClass(lesson,step);else Navigate(Page.Explore);}return;}
  if(id==Command.Aim){needCenter=true;return;}
  if(id==Command.Home){Library();return;}
  if(id==Command.Settings){previous=view;Go(Screen3.Settings);return;}
  if(id==Command.Repeat){if(clipId>=0)Voice(clipId);if(DemoStep)entered=Now;return;}
  if(view==Screen3.Language){lang=id==Command.One?0:1;PlayerPrefs.SetInt("lang",lang);PlayerPrefs.Save();Go(Screen3.Welcome,chapterIntro=0);return;}
  if(view==Screen3.Welcome){if(++chapterIntro>2)Library();else Go(view,chapterIntro);return;}
  if(view==Screen3.Library){
   if(id==Command.Probe){StartClass(3);return;}
   if(id==Command.Guide)Go(Screen3.Welcome,chapterIntro=0);
   else if(id==Command.Resume){int s=PlayerPrefs.GetInt("last");StartClass(s/10,s%10);}
   else if(id>=Command.One&&id<=Command.Three)StartClass((int)id-(int)Command.One);return;
  }
  if(view==Screen3.Settings){

   if(id==Command.Swap){lang=1-lang;PlayerPrefs.SetInt("lang",lang);}
   if(id==Command.Quality){quality=(quality+1)%3;fast=quality>0;PlayerPrefs.SetInt("preset",quality);budget.Reset(fast);}
   if(id==Command.Allow)selectedInput=InputChoice.Auto;
   if(id==Command.Offline)selectedInput=InputChoice.Minimal;
   if(id==Command.VR)selectedInput=InputChoice.Spatial;
   if(id==Command.Hands)selectedInput=InputChoice.Hands;
   PlayerPrefs.SetInt("input13",(int)selectedInput);
   if(id==Command.Light){musicLevel=(musicLevel+1)%3;PlayerPrefs.SetInt("musicLevel",musicLevel);}
   if(id==Command.Volume){speech.volume=speech.volume>0?0:1;PlayerPrefs.SetFloat("narrator",speech.volume);}
   if(id==Command.Split){split=!split;menuReset=true;PlayerPrefs.SetInt("headset13",split?1:0);}
   if(id==Command.Retry || id==Command.Back){
    if(previous==Screen3.Library && id==Command.Back)Go(previous);
    else {controlTrial=controlTrial || previous==Screen3.Library;StartClass(lesson,step);}
   }
   PlayerPrefs.Save();return;
  }
  if(view==Screen3.Training){
   if(mappingRoom && id==Command.Offline && Now-entered>7){
    StopSession();offline=true;applied=InputChoice.Minimal;wantHands=false;trained=-1;
    Navigate(Page.Explore);Go(Screen3.Training);return;
   }
   if(!mappingRoom&&id==Command.Begin&&trained>=0){if(controlTrial)Library();else Section(step);}return;}
  if(Chem || Exploring){WorkshopClick(id);return;}
  if(id==Command.Inspect && !playingAction){OpenModel();return;}
  if(id==Command.Prev){Section(step==7?2:Mathf.Max(0,step-1));return;}
  if(id==Command.Begin && Practice&&!playingAction){
   if(lesson==2 && step==3 && armed++==0){sound.PlayOneShot(keySound,.8f);Voice(30);ResetDwell();suppressUntil=Now+.65f;return;}
   speech.Stop();sound.PlayOneShot(glassSound,.85f);playingAction=true;acted=Now;Chime(true);return;
  }
  if(id==Command.Next){if(done)Library();else if(step<7)Section(step+1);return;}
  if(step==7 && (id==Command.One||id==Command.Two)){
   done=id==(lesson==1?Command.Two:Command.One);incorrect=!done;
   if(done){PlayerPrefs.SetInt("ok"+lesson,1);PlayerPrefs.Save();}
   Voice(done?31:32);Chime(done);
  }
 }
 }
}

