using UnityEngine;
using BangreNeoLab.Hands;

namespace NeoXR.Diagnostics
{
    // Correlated outputs of the same network. Image separation is measured
    // at a common depth so a change in inferred z alone cannot mean "open".
    internal readonly struct FingerEvidence
    {
        internal readonly float Gap,Shape,Image;
        internal readonly bool Plausible;
        internal FingerEvidence(Vector3[] j,float shape)
        {
            float scale=Mathf.Clamp(HandGeometry.PalmSize(j),.041f,.073f);
            var a=j[4];var b=j[8];
            Gap=Vector3.Distance(a,b)/scale;
            Shape=shape;
            Image=Vector2.Distance((Vector2)a/a.z,(Vector2)b/b.z)*(.5f*(a.z+b.z))/scale;
            float thumb=Vector3.Distance(a,j[3])/scale,index=Vector3.Distance(b,j[7])/scale;
            Plausible=a.z>.045f && b.z>.045f && thumb>.055f && thumb<.95f && index>.045f && index<.82f
                && Gap<3.6f && Shape<3.6f && Image<4 && Mathf.Abs(Gap-Shape)<.68f;
        }
        internal FingerEvidence(float gap,float shape,float image,bool valid=true)
        {Gap=gap;Shape=shape;Image=image;Plausible=valid;}
    }

    internal enum ContactState { Held, Uncertain, Opening, Released }

    // Owner-only. Never feeds the click recognizer. An observation gap
    // discards evidence of opening without revoking ownership.
    internal sealed class OwnerContact
    {
        internal float MinQuality=.76f,MinGap=.82f,MinShape=.76f,MinImage=.40f;
        internal double ConfirmSeconds=.14,ObliqueExtra=.065,BridgeSeconds=.34;
        double first,last=-1;
        int votes;
        internal ContactState State {get;private set;}
        internal bool Park {get;private set;}
        bool recovering;
        public void Begin(){last=-1;votes=0;State=ContactState.Held;Park=recovering=false;}
        public void Break()
        {
            if(State==ContactState.Released)return;
            votes=0;last=-1;recovering=true;State=ContactState.Uncertain;
        }
        public ContactState Sample(FingerEvidence f,float confidence,bool oblique,double time)
        {
            if(time<=last || State==ContactState.Released)return State;
            if(last>=0 && time-last>.18)Break();
            last=time;
            if(f.Plausible && confidence>=MinQuality && f.Gap>MinGap && f.Shape>MinShape && f.Image>MinImage)
            {
                if(votes++==0)first=time;
                if(votes>=3 && time-first>=ConfirmSeconds+(oblique?ObliqueExtra:0))
                {
                    Park=recovering;
                    return State=ContactState.Released;
                }
                return State=ContactState.Opening;
            }
            votes=0;
            // A confirmed pinch has a wider retention band. In particular,
            // modest disagreement between the two depth estimates is common
            // on the KM7. Never start a grab from this band.
            bool agreement=f.Gap<=.73f && f.Shape<=.79f;
            bool foreshortened=confidence>=.80f && f.Image<.40f && f.Gap<.86f && f.Shape<.91f;
            if(!f.Plausible || confidence<.68f || !(agreement || foreshortened))return State=ContactState.Uncertain;
            recovering=false;
            return State=ContactState.Held;
        }
    }
}
