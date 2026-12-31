using UnityEngine;

namespace NeoXR.Diagnostics
{
    public sealed partial class LabDirector
    {
        AudioClip keySound,glassSound,waterSound,finishSound;
        AudioSource basinSound;
        bool streamWasOn;
        float nextTick;

        // Damped partials and a seeded sequence of chirped drops. No audio-thread allocations.
        static AudioClip Timbre(string name,float hz,float duration,bool water=false)
        {
            const int sr=24000;
            var data=new float[(int)(sr*duration)];
            var r=new System.Random(39);
            for(int k=0;k<(water?43:1);k++)
            {
                int start=water?r.Next(data.Length):0;
                float f=water?hz*(.8f+(float)r.NextDouble()*2.1f):hz;
                int length=water?1800:data.Length;
                for(int i=0;i<length;i++)
                {
                    float t=i/(float)sr,phase=6.283185f*f*t*(water?1+3*t:1);
                    float env=Mathf.Min(1,t*350)*Mathf.Exp(-6*i/(float)length);
                    data[(start+i)%data.Length]+=env*(Mathf.Sin(phase)+.29f*Mathf.Sin(2.76f*phase)+.1f*Mathf.Sin(4.1f*phase))*(water?.095f:.46f);
                }
            }
            var clip=AudioClip.Create(name,data.Length,1,sr,false);
            clip.SetData(data,0);return clip;
        }
        void OpenSounds()
        {
            keySound=Timbre("Noyer",431,.106f);
            glassSound=Timbre("Cristal",1354,.26f);
            finishSound=Timbre("Résonance",784,.68f);
            waterSound=Timbre("Transfert",366,.84f,true);
            basinSound=model.Basin.gameObject.AddComponent<AudioSource>();
            basinSound.playOnAwake=false;
            basinSound.clip=waterSound;basinSound.loop=true;
            basinSound.spatialBlend=.65f;basinSound.minDistance=1;basinSound.maxDistance=4;
        }
        void FluidSound()
        {
            bool run=flowing && page==Page.Explore && P.volume>0 && !paused && !frozen && model.Basin.gameObject.activeInHierarchy;
            if(run)basinSound.volume=.46f*P.volume;
            if(run==streamWasOn)return;
            streamWasOn=run;
            if(run){basinSound.volume=.46f*P.volume;basinSound.Play();}
            else basinSound.Stop();
        }
        void KeySound(Command command)
        {
            if(P.volume<=0 || command==Command.None || Now<nextTick)return;
            nextTick=Now+.08f;
            var tone=command==Command.Microscope || command>=Command.TubeA && command<=Command.TubeC?glassSound:
                command==Command.Advance || command==Command.ContinueNote?finishSound:keySound;
            sound.PlayOneShot(tone,P.volume*.72f);
        }
        void CloseSounds()
        {
            if(signature)Destroy(signature);if(air)Destroy(air);
            if(keySound)Destroy(keySound);
            if(glassSound)Destroy(glassSound);
            if(finishSound)Destroy(finishSound);
            if(waterSound)Destroy(waterSound);
        }
    }
}
