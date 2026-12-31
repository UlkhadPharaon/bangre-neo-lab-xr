using UnityEngine;
using UnityEngine.InputSystem;

namespace NeoXR.Diagnostics
{
    public enum LabTier { Touch, Rotation, Spatial }

    public static class LabPolicy
    {
        public static Vector2 DeckShift(bool stereo,Vector2 angle) =>
            stereo ? -angle*720 : Vector2.zero;

        public static bool Outside(Vector3 uv) =>
            uv.z<=.05f || uv.x<.08f || uv.x>.92f || uv.y<.12f || uv.y>.88f;

        public static LabTier Choose(bool spatial, bool sensor) =>
            spatial ? LabTier.Spatial : sensor ? LabTier.Rotation : LabTier.Touch;

        public static int Rate(bool fast, int thermal, bool busy) =>
            fast && thermal < 1 && !busy ? 60 : 30;

        public static Vector3 Limit(Vector3 offset) => float.IsFinite(offset.sqrMagnitude)?offset:Vector3.zero;

        public static float Distance(float meters) => Mathf.Clamp(meters,.70f,5f);

        public static bool Valid(Quaternion q, double age)
        {
            float n = Quaternion.Dot(q,q);
            return n > .9f && n < 1.1f && age >= -.05 && age < .35;
        }
    }

    // One high-rate trial per lesson. A slow 60 Hz run must not re-arm at 30.
    public sealed class FrameBudget
    {
        int stable,misses;
        bool locked;
        public bool Reduced {get;private set;}
        public int Target {get;private set;}=30;
        public void Reset(bool startFast=false) { stable=misses=0; locked=Reduced=false; Target=startFast?60:30; }
        public int Sample(bool auto,bool heavy,int thermal,float fps,float worstMs)
        {
            if(thermal>=1 || fps<25) Reduced=true;
            if(!auto || heavy || thermal>=1)
            {
                stable=misses=0;
                if(thermal>=1) locked=true;
                return Target=30;
            }
            if(Target==60)
            {
                misses=fps<52 || worstMs>80 ? misses+1 : 0;
                if(misses>=2 || fps<35)
                {
                    locked=Reduced=true;
                    Target=30;
                }
            }
            else if(!locked)
            {
                stable=fps>=28 && worstMs<65 ? stable+1 : 0;
                if(stable>=4) { Target=60; stable=0; }
            }
            return Target;
        }
    }

    public sealed class Dwell
    {
        int last;
        float time;
        bool fired;
        public float Progress => Mathf.Clamp01(time / 2.4f);
        public bool Step(int id, float dt)
        {
            if (id == 0 || last != id || dt > .2f)
            {
                time = 0;
                fired = false;
                last = id;
                return false;
            }
            time += Mathf.Max(0,dt);
            if (fired || Progress < 1) return false;
            fired = true;
            return true;
        }
    }

    public sealed class PinchGate
    {
        int count;
        bool armed;
        public bool Held { get; private set; }

        public void Reset() { armed = Held = false; count = 0; }

        public bool Observe(bool closed)
        {
            if (!closed)
            {
                Reset();
                armed = true;
            }
            else if (armed && ++count >= 2)
            {
                armed = false;
                Held = true;
                return true;
            }
            return false;
        }
    }

    internal sealed class LabAttitude
    {
        AttitudeSensor sensor;
        public bool Present => sensor != null && sensor.added;
        public void Start()
        {
            sensor = AttitudeSensor.current;
            foreach (var device in InputSystem.devices)
                if (device is AttitudeSensor a && a.layout.Contains("GameRotation")) sensor = a;
            if (!Present) return;
            InputSystem.EnableDevice(sensor);
            try { sensor.samplingFrequency = 60; }
            catch (System.Exception e) { Debug.LogWarning(e.Message); }
        }
        public void Stop() { if (Present) InputSystem.DisableDevice(sensor); }
        public bool Read(out Quaternion q)
        {
            q = Quaternion.identity;
            if (!Present || !sensor.enabled || sensor.lastUpdateTime <= 0) return false;
            var raw = sensor.attitude.ReadValue();
            if (!LabPolicy.Valid(raw,Time.realtimeSinceStartupAsDouble - sensor.lastUpdateTime)) return false;
            q = new Quaternion(-raw.x,-raw.y,raw.z,raw.w).normalized;
            return true;
        }
    }
}
