using UnityEngine;
using BangreNeoLab.Hands;

namespace NeoXR.Diagnostics
{
    // Normalized to the fitted mean palm bone-pair distance. No image-space
    // shortcut: overlapping fingertips at different depths are not a pinch.
    internal sealed class ContactSignal
    {
        public float Close=.46f, Open=.79f;
        public bool Closed {get;private set;}
        public float Strength {get;private set;}
        public bool Firm {get;private set;}
        public bool Releasing {get;private set;}
        double stamp=-1;
        float previous;
        public void Reset(){Closed=Firm=Releasing=false;Strength=0;stamp=-1;}
        public void Sample(float gap,float palm,float depth,float quality,double now,bool owner)
        {
            if(now<=stamp)return;
            double dt=now-stamp;
            if(dt>.24 && !owner)Reset();
            float ratio=gap/Mathf.Clamp(palm,.041f,.073f);
            float closing=stamp>=0 && dt<=.22?(previous-ratio)/Mathf.Max(.03f,(float)dt):0;
            float uncertainty=Mathf.Max(Mathf.InverseLerp(.46f,.86f,depth),Mathf.InverseLerp(.90f,.60f,quality));
            float enter=Close+Mathf.Clamp01(closing*.14f)*.045f-.045f*uncertainty;
            float exit=Open+.08f*uncertainty;
            Strength=Mathf.InverseLerp(exit,enter,ratio);
            Firm=ratio<enter-(owner?.065f:.035f) && quality>=.74f && closing>.32f;
            if(!Closed)Closed=ratio<enter;
            if(Closed && ratio>exit)
            {
                // A single noisy fingertip never drops a held vessel.
                if((Releasing && dt<=.23) || (!owner && ratio>exit+.12f && quality>=.74f))
                    Closed=Releasing=false;
                else Releasing=true;
            }
            else Releasing=false;
            previous=ratio;stamp=now;
        }
    }

    // The KM7 trace shows overlapping detector jobs lengthen an owner's
    // landmark pass. Back off only searches for an absent second hand.
    internal static class CapturePriority
    {
        internal static bool DeferSearch(double age,bool joining,bool busy,bool reliable)
        {
            double minimum=joining?.26:.55;
            return age<minimum || (age<minimum+.16 && (busy || !reliable));
        }
        internal static double CropInterval(bool reduced,bool owner,bool single,bool budgetAvailable,bool engaged)
        {
            if(reduced)return owner && single && budgetAvailable?.078:.10;
            return engaged?.052:.075;
        }
    }

    // Predict only the next neural network input window. Never synthesize
    // landmarks, input events, pose or object motion from crop velocity.
    internal sealed class CropMotion
    {
        HandRegion last;
        Vector2 velocity;
        float angular;
        double stamp=-1;
        public void Reset(){stamp=-1;velocity=default;angular=0;}
        public void Observe(HandRegion measured,double time)
        {
            float dt=(float)(time-stamp);
            if(stamp<0 || dt<.015f || dt>.23f){velocity=default;angular=0;}
            else
            {
                float roll=Mathf.DeltaAngle(last.rotation*Mathf.Rad2Deg,measured.rotation*Mathf.Rad2Deg)*Mathf.Deg2Rad;
                if(roll*angular<0)angular=0;
                angular=Mathf.Abs(roll)<.15f || Mathf.Abs(roll)>1.18f?0:
                    Mathf.Lerp(angular,Mathf.Clamp(roll/dt,-7,7),.65f);
                var v=(measured.center-last.center)/dt;
                if(Vector2.Dot(v,velocity)<0)velocity=default;
                velocity=Vector2.Lerp(velocity,Vector2.ClampMagnitude(v,measured.size*3),.60f);
            }
            last=measured;stamp=time;
        }
        public HandRegion Next(HandRegion fallback,double time,bool retry)
        {
            float dt=(float)(time-stamp);
            if(stamp<0 || dt<0 || dt>.30f)return fallback;
            var crop=last;
            var shift=Vector2.ClampMagnitude(velocity*Mathf.Min(dt,.11f),last.size*.19f);
            crop.center+=shift;
            if(!retry && dt<=.16f)crop.rotation+=Mathf.Clamp(angular*dt,-.42f,.42f);
            crop.size*=retry?1.32f:1.04f+Mathf.Min(.14f,shift.magnitude/last.size);
            return crop;
        }
    }
}
