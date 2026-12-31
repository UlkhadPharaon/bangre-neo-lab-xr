using UnityEngine;
using static NeoXR.Diagnostics.LabHud;
using static UnityEngine.Mathf;
namespace NeoXR.Diagnostics {
 public sealed partial class LabDirector {
  ChemistryTank vat;
  bool Chem=>lesson==3 && view==Screen3.Course;
  bool Exploring=>view==Screen3.ExploreModel;
  bool DirectLab=>page==Page.Explore && (Exploring || (Chem && step>0 && step<4)) && !mappingRoom;
  bool workshopTouch,assistedPour,showAfter,secondExample;
  int labGrip;
  float labZoom=1,tubeLift,tubeAngle,flowStart,initialSpread,initialZoom,baseAngle,holdLost;
  Vector2 labStart;
  Quaternion labRotation=Quaternion.identity,startRot,wristStart;
  float workspaceTime;
  void ClearObjectGrip(){
   labGrip=0;workshopTouch=false;holdLost=0;
  }
  void ResetObject(){
   ClearObjectGrip();labRotation=Quaternion.identity;labZoom=1;tubeAngle=tubeLift=0;assistedPour=false;
  }
  void OpenModel(){
   ResetObject();showAfter=step>=3;secondExample=step>=5;Go(Screen3.ExploreModel);
  }
  void ChemistryStep(int index){
   step=index;ResetObject();vat??=new ChemistryTank();vat.Clear(index);
   PlayerPrefs.SetInt("last",30+step);
   if(step==4)PlayerPrefs.SetInt("ok3",1);
   PlayerPrefs.Save();Go(Screen3.Course,34+step);workspaceTime=0;
  }
  void WorkshopTick(){
   if(!Chem || page!=Page.Explore){vat?.Hide();return;}
   float dt=mappingRoom?0:Min(.065f,Time.unscaledDeltaTime);
   workspaceTime+=dt;
   if(mappingRoom){ClearObjectGrip();return;}
   if(step==0 || assistedPour){
    float t=step==0?workspaceTime-5.7f:workspaceTime-flowStart;
    tubeLift=SmoothStep(0,1,t/.8f);
    tubeAngle=SmoothStep(0,112,(t-.72f)/.66f);
   }else if(labGrip==0 && !workshopTouch){
    tubeAngle=MoveTowards(tubeAngle,0,dt*320);
    if(tubeAngle<30)tubeLift=MoveTowards(tubeLift,0,dt*2.9f);
   }
   bool prior=vat.Pouring;
   vat.Frame(origin,tubeLift,tubeAngle,dt,Now<protectUntil);
   if(!prior && vat.Pouring){sound.PlayOneShot(glassSound,.7f);Debug.Log($"[Lab] workshop=pour phase={step} assisted={assistedPour}");}
   if(step>0 && step<4 && vat.Dose>=1){
    int priorStep=step;ChemistryStep(step+1);if(priorStep==3)sound.PlayOneShot(glassSound);
   }
  }
  void WorkshopUI(LabHud h){
   void Tag(string label,float y,float height,int font)=>h.Put(Command.None,label,0,y,900,height,font,Night);
   void Key(Command c,string label,float x,float y,float w,bool gold=false)=>Button(h,c,label,x,y,w,gold);
   Key(Command.Home,L("Accueil","Home"),-372,258,174);
   Key(Command.Aim,L("Recentrer","Recenter"),368,258,183);
   h.Put(Command.None,ActualInput,0,259,520,57,24,Night);
   if(mappingRoom){Tag(L("Baisse les mains pour retrouver la pièce.","Lower your hands to recover position."),175,65,24);return;}
   if(Exploring){
    Tag(HandFeed?L("Pince et tourne le poignet. Écarte les deux mains pincées pour agrandir.","Pinch and turn your wrist. Spread two pinches to enlarge."):
      L("Glisse sur le modèle pour le tourner. Utilise + ou − pour zoomer.","Drag to rotate the model. Use + or − to zoom."),-139,64,22);
    Key(Command.Left,"↶",-387,154,100);Key(Command.Right,"↷",387,154,100);
    Key(Command.Plus,"+",387,48,100);Key(Command.Minus,"−",387,-43,100);
    Key(Command.ResetTrial,"1×",-387,48,100);
    Key(Command.Back,L("Cours","Lesson"),-344,-241,174);
    Key(Command.Change,secondExample?L("Exemple 2","Example 2"):L("Exemple 1","Example 1"),-99,-241,275);
    Key(Command.ToggleMode,showAfter?L("Voir avant","Show before"):L("Voir après","Show after"),227,-241,325,true);
    return;
   }
   string reagent=step<2?L("Eau","Water"):step==2?L("Vinaigre","Vinegar"):L("Bicarbonate","Baking soda");
   h.Put(Command.None,step==4?L("04   •   Pourquoi des bulles ?","04   •   Why bubbles?"):step==0?L("04   •   Observe le geste","04   •   Watch the pour"):reagent+"    ·    "+RoundToInt(100*vat.Dose)+" %",-293,175,304,72,22,Teal);
   string words=Line(34+step);
   if(step>0 && step<4 && workspaceTime>10 && !assistedPour)words=HandFeed?L("Pince le tube. Lève la main vers la droite, puis tourne le poignet. Relâche pour arrêter.","Pinch the tube. Lift your hand to the right and turn your wrist. Release to stop."):L("Glisse le tube vers le haut et la droite, ou choisis « Verser ».","Drag the tube up and right, or choose Pour.");
   Tag(words,-140,110,22);
   Key(Command.Repeat,L("Réécouter","Replay"),-329,-247,216);
   Key(Command.ResetTrial,L("Recommencer","Restart"),-56,-247,286);
   if(step==0){if(vat.Dose>=1)Key(Command.Next,L("À mon tour","My turn"),277,-247,294,true);}
   else if(step<4)Key(Command.Begin,assistedPour?L("Arrêter","Stop"):L("Verser","Pour"),277,-247,294,true);
   else Key(Command.Next,L("Terminer","Finish"),277,-247,294,true);
  }
  void WorkshopClick(Command id){
   if(Chem){
    if(id==Command.ResetTrial)ChemistryStep(0);
    else if(id==Command.Next && step==0 && vat.Dose>=1)ChemistryStep(1);
    else if(id==Command.Next && step==4)Library();
    else if(id==Command.Begin && DirectLab){assistedPour=!assistedPour;flowStart=workspaceTime;}
    return;
   }
   if(id==Command.Back)Section(step);
   if(id==Command.ResetTrial)ResetObject();
   if(id==Command.Plus || id==Command.Minus)labZoom=Clamp(labZoom*(id==Command.Plus?1.2f:1/1.2f),.48f,2.3f);
   if(id==Command.Left || id==Command.Right)labRotation=Quaternion.AngleAxis(id==Command.Left?-25:25,Vector3.up)*labRotation;
   if(id==Command.Change)secondExample=!secondExample;
   if(id==Command.ToggleMode)showAfter=!showAfter;
  }
  void MoveLabObject(Vector2 delta,Quaternion twist,bool touch){
   if(Exploring){
    labRotation=Quaternion.Euler(-delta.y*.38f,delta.x*-.38f,0)*twist*startRot;
   }else{
    assistedPour=false;
    tubeLift=Clamp01((delta.x*.65f+delta.y*.9f)/(touch?160f:111f));
    float turn=Abs(Mathf.DeltaAngle(0,twist.eulerAngles.z));
    tubeAngle=tubeLift*Clamp((touch?delta.x*.51f:turn*1.95f+Max(0,delta.x-76)*.43f),0,116);
   }
  }
  bool CanTake(Vector2 cursor){
   if(!DirectLab || !float.IsFinite(cursor.x) || MenuHit(cursor)!=Command.None)return false;
   var center=EyePoint(left,Chem?vat.Position:origin.position+origin.rotation*new Vector3(0,.112f,1.19f));
   return Abs(cursor.x-center.x)<(Chem?102:285) && Abs(cursor.y-center.y)<(Chem?138:183);
  }
  bool WorkshopDrag(Vector2 p,bool down){
   if(workshopTouch){
    if(!down){workshopTouch=false;ResetDwell();return true;}
    MoveLabObject(p-labStart,Quaternion.identity,true);return true;
   }
   if(!down || touchDrag || !CanTake(p))return false;
   ClearObjectGrip();labStart=p;startRot=labRotation;workshopTouch=true;ResetDwell();return true;
  }
  bool WorkshopHands(){
   if(!DirectLab){labGrip=0;return false;}
   bool aClosed=streamA.CanPoint && streamA.Closed;
   bool bClosed=streamB.CanPoint && streamB.Closed;
   int mask=(aClosed?1:0)|(bClosed?2:0);
   if(labGrip==0){
    if(Now<suppressUntil || intentA.Pending || intentB.Pending)return false;
    if(!((aClosed && CanTake(finger)) || (bClosed && CanTake(otherFinger))))return false;
   }else if(mask==0){
    bool missing=(labGrip==1 && !streamA.Ready)||(labGrip==2 && !streamB.Ready);
    if(missing && Now-holdLost<.14f){tubeAngle=0;return true;}
    labGrip=0;intentA.Reset();intentB.Reset();ResetDwell();return true;
   }
   holdLost=Now;
   if(!Exploring && mask==3)mask=labGrip==2 || (labGrip==0 && !CanTake(finger))?2:1;
   HandStream driver=mask==2?streamB:streamA;
   Vector2 p=mask==2?otherFinger:finger;
   var pair=Quaternion.Inverse(origin.rotation)*(streamB.Pose.position-streamA.Pose.position);
   float angle=Atan2(pair.y,pair.x)*Rad2Deg;
   if(mask!=labGrip){
    Debug.Log($"[Lab] workshop={(Chem?"tube":"biology")} grip={mask}");
    labGrip=mask;labStart=p;startRot=labRotation;wristStart=driver.Wrist;
    initialSpread=Max(.06f,pair.magnitude);initialZoom=labZoom;baseAngle=angle;
    modality.Step(true,Now);intentA.Reset();intentB.Reset();ResetDwell();
   }
   if(mask==3){
    labZoom=Clamp(initialZoom*pair.magnitude/initialSpread,.48f,2.3f);
    labRotation=Quaternion.AngleAxis(DeltaAngle(baseAngle,angle),Vector3.forward)*startRot;
   }else if(float.IsFinite(p.x)){
    var q=Quaternion.Inverse(origin.rotation)*driver.Wrist*Quaternion.Inverse(wristStart)*origin.rotation;
    MoveLabObject(p-labStart,q,false);
   }
   return true;
  }
 }
}
