using UnityEngine;

namespace NeoXR.Diagnostics
{
    // Angles from vertical. Fractions refer to one initial charge. Gravity
    // and rim coordinates must be expressed in a common upright space.
    internal readonly struct VesselProfile
    {
        internal static readonly VesselProfile Tube=new(.049f,.334f,.257f,.66f,45,3,2.65f);
        internal readonly float Radius,Height,InitialHeight,Assist,MaxStart,Hysteresis,MaxRate;
        internal VesselProfile(float radius,float height,float fill,float assist,float maxStart,float hysteresis,float maxRate)
        {
            Radius=radius;Height=height;InitialHeight=fill;Assist=assist;
            MaxStart=maxStart;Hysteresis=hysteresis;MaxRate=maxRate;
        }
        internal float Start(float transferred)
        {
            float free=Height-InitialHeight*(1-Mathf.Clamp01(transferred));
            return Mathf.Min(MaxStart,Assist*Mathf.Atan2(free,Radius)*Mathf.Rad2Deg);
        }
        internal bool CanPour(Vector3 mouth,Vector3 axis,Vector3 rim,Vector3 normal,float opening,
            float transferred,bool running,out Vector3 lip,out float tilt,out float threshold)
        {
            tilt=Vector3.Angle(axis,Vector3.up);
            threshold=Start(transferred);
            var low=Vector3.ProjectOnPlane(Vector3.down,axis);
            lip=mouth+(low.sqrMagnitude>.0001f?low.normalized*Radius:Vector3.zero);
            if(transferred>=1 || tilt<threshold-(running?Hysteresis:0) || normal.y<.25f)return false;
            float height=Vector3.Dot(lip-rim,normal)/normal.y;
            var impact=lip-Vector3.up*height;
            return height>.006f && height<.52f && (impact-rim).sqrMagnitude<opening*opening;
        }
        internal float Rate(float tilt,float threshold)=>MaxRate*Mathf.Lerp(.21f,1,Mathf.InverseLerp(threshold,93,tilt));
        internal static float Transfer(float previous,float rate,float elapsed)=>
            elapsed<=0 || elapsed>.16f?previous:Mathf.Min(1,previous+rate*Mathf.Min(.10f,elapsed));
    }
}
