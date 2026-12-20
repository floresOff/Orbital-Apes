using System;
using UnityEngine;
using Random=System.Random;

namespace OrbitalApes.Demo
{
    internal enum Greeting { Wave, Cheer, Pennant }

    // Presentation randomness is deliberately independent of the simulation, saves,
    // UnityEngine.Random, and the running time of the underlying movie.
    internal sealed class FlybyDeck
    {
        static readonly string[] Lines={"Я потерял бананы","Здесь кто-нибудь есть?","Кирбал меньше"};
        readonly Random rng;
        readonly Bag lines,actions;

        internal FlybyDeck(int seed)
        {
            rng=new Random(seed);
            lines=new Bag(Lines.Length);
            actions=new Bag(Enum.GetValues(typeof(Greeting)).Length);
        }

        sealed class Bag
        {
            readonly int[] ids;
            int current,last=-1;
            public Bag(int count)
            {
                ids=new int[count];
                for(int i=0;i<count;i++)ids[i]=i;
                current=count;
            }

            public int Draw(Random rng)
            {
                if(current==ids.Length)
                {
                    for(int i=ids.Length-1;i>0;i--)
                    {
                        int j=rng.Next(i+1);
                        (ids[i],ids[j])=(ids[j],ids[i]);
                    }
                    if(ids.Length>1 && ids[0]==last)
                    {
                        int n=1+rng.Next(ids.Length-1);
                        (ids[0],ids[n])=(ids[n],ids[0]);
                    }
                    current=0;
                }
                return last=ids[current++];
            }
        }

        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
        public float Delay(bool opening)=>opening?Range(.82f,1.86f):Range(6.6f,12.4f);

        public FlybyPass Draw()
        {
            var motion=(Greeting)actions.Draw(rng);
            return new FlybyPass
            {
                Caption=Lines[lines.Draw(rng)],Gesture=motion,
                Duration=Range(8.7f,11.3f),SeedAngle=Range(-Mathf.PI,Mathf.PI),
                Roll=Range(-20,17),Lean=Range(-.205f,.205f),Lane=Range(.392f,.608f),
                Rise=rng.Next(2)==0,Spin=rng.Next(2)==0?1:-1,
                Companion=motion!=Greeting.Pennant && rng.Next(4)==0,
                Turn=motion==Greeting.Cheer && rng.Next(2)==0,
                Salute=motion==Greeting.Wave && rng.Next(2)==0
            };
        }
    }

    internal struct FlybyPass
    {
        internal string Caption;
        internal Greeting Gesture;
        internal float Duration,SeedAngle,Roll,Lean,Lane;
        internal int Spin;
        internal bool Rise,Companion,Turn,Salute;
        internal bool Banner=>Gesture==Greeting.Pennant;

        // Local screen axes, y down. Keep the entire render target to the right of
        // the control rail even on 4:3 screens and 110% text layouts.
        public Rect Bounds(float width,float height,float t)
        {
            float left=Mathf.Max(0,(width-1920)*.5f)+660;
            float room=width-left;
            float q=2*t-1;
            float passage=q*(.50f+.50f*q*q);
            float approach=1-.26f*q*q+.047f*Mathf.Sin(5*t+SeedAngle);
            float w=Mathf.Min(room*.82f,height*(Banner?.893f:.774f))*approach;
            float h=w*7/12;
            float offset=Lane+Lean*passage+.055f*Mathf.Sin(3.2f*t+SeedAngle);
            float x=left+Mathf.Clamp(room*offset,w*.5f,room-w*.5f);
            float y=height*(.5f+(Rise?-.93f:.93f)*passage);
            return new Rect(x-w*.5f,y-h*.5f,w,h);
        }
    }
}
