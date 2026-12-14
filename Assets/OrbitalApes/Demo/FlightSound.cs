using System;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public struct FlightMix
    {
        public float Power,Air,Load,Hit,Fabric,Motor,Wind,Pan,Click,Pitch;
        public static FlightMix At(FlightFeelSystem feel,FeelSettings cfg,double density,double range,float azimuth)
        {
            float gas=Mathf.Clamp01((float)Math.Sqrt(Math.Max(0,density)));
            float gain=cfg.Master*(cfg.Cinematic?.39f+.61f*gas:gas)*Mathf.Min(1,38/(float)Math.Max(range,1));
            return new FlightMix{
                Power=(float)feel.Motor,Air=(float)feel.Air,Load=(float)feel.Load,
                Hit=(float)feel.Thump,Fabric=(float)feel.Rustle,Pitch=.83f+.17f*gas,
                Motor=gain*cfg.Engine,Wind=gain*cfg.Environment,Pan=Mathf.Clamp(azimuth,-.85f,.85f)};
        }
    }

    // Same stereo renderer for Unity's mixer thread and frame-locked capture.
    public sealed class FlightSynth
    {
        uint random=274883;
        double phase,uiPhase;
        float bass,mid,high,click;
        FlightMix now;
        public void Render(float[] stereo,int rate,FlightMix target)
        {
            float smoothing=1-(float)Math.Exp(-68d/rate);
            float Follow(float a,float b)=>a+(b-a)*smoothing;
            if(target.Click>0) click=target.Click;
            if(click<=.0001f && target.Motor==0 && target.Wind==0 && now.Motor<.00001f && now.Wind<.00001f)
            {
                Array.Clear(stereo,0,stereo.Length);
                return;
            }
            for(int i=0;i<stereo.Length;i+=2)
            {
                random^=random<<13;random^=random>>17;random^=random<<5;
                float white=random*(2f/uint.MaxValue)-1;
                bass+=.014f*(white-bass);
                mid+=.105f*(white-mid);
                high+=.43f*(white-high);
                now.Power=Follow(now.Power,target.Power);
                now.Air=Follow(now.Air,target.Air);
                now.Load=Follow(now.Load,target.Load);
                now.Motor=Follow(now.Motor,target.Motor);
                now.Wind=Follow(now.Wind,target.Wind);
                now.Pan=Follow(now.Pan,target.Pan);
                now.Hit=Follow(now.Hit,target.Hit);
                now.Fabric=Follow(now.Fabric,target.Fabric);
                float p=now.Power;
                phase+=2*Math.PI*(33+31*p+7*mid)*target.Pitch/rate;
                if(phase>Math.PI*2) phase-=Math.PI*2;
                float hum=(float)Math.Sin(phase);
                float low=3.35f*bass+.23f*hum;
                float work=1.38f*(mid-bass)+.13f*(float)Math.Sin(phase*3+mid);
                float hiss=.32f*(high-mid);
                float engine=p*now.Motor*(low+work*(.7f+.54f*p)+hiss*p);
                float air=now.Air*(mid+high*.31f+.065f*(float)Math.Sin(phase*9));
                float structure=now.Load*(1.55f*bass+.075f*hum);
                float events=now.Hit*(4*bass+.46f*hum)+now.Fabric*(mid+high*.45f);
                float signal=engine+now.Wind*(air+structure+events);
                signal/=.92f+Math.Abs(signal);
                float tick=0;
                if(click>.0001f)
                {
                    uiPhase+=5050d/rate;
                    tick=click*(float)Math.Sin(uiPhase);
                    click*=1-98f/rate;
                }
                stereo[i]=signal*(.86f-.32f*now.Pan)+tick;
                stereo[i+1]=signal*(.86f+.32f*now.Pan)+tick;
            }
        }
    }

    public sealed partial class AurelisView
    {
        readonly object mixerLock=new();
        readonly FlightSynth synth=new();
        internal FlightMix CurrentMix;
        AudioSource voice;
        int soundRate;
        void StartVoice()
        {
            soundRate=Math.Max(8000,AudioSettings.outputSampleRate);
            voice=gameObject.AddComponent<AudioSource>();
            voice.playOnAwake=false;
            voice.loop=true;
            voice.spatialBlend=0;
            voice.clip=AudioClip.Create("Flight bus",soundRate,2,soundRate,true,FillAudio);
            voice.Play();
        }
        void FillAudio(float[] data)
        {
            FlightMix copy;
            lock(mixerLock){copy=CurrentMix;CurrentMix.Click=0;}
            synth.Render(data,soundRate,copy);
        }
        void StopVoice()
        {
            if(!voice) return;
            voice.Stop();
            Destroy(voice.clip);
            Destroy(voice);
        }
        void ClickFeedback()
        {
            lock(mixerLock) CurrentMix.Click=options.Master*options.Interface*.13f;
        }
        void Mix(FlightMix next)
        {
            lock(mixerLock){next.Click=CurrentMix.Click;CurrentMix=next;}
        }
    }
}
