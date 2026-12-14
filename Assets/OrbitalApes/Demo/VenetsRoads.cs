using System.Collections.Generic;
using OrbitalApes.Planets;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed class VenetsRoads
    {
        public readonly List<(V[] path,float width,bool bridge)> Routes=new();
        // Distance mask in the developed district. Includes verges and turning clearance.
        readonly bool[,] verge=new bool[1200,1100];
        public bool Clear(float x,float z)
        {
            int i=Mathf.RoundToInt(x)+600,j=Mathf.RoundToInt(z)+500;
            return (uint)i>=1200 || (uint)j>=1100 || !verge[i,j];
        }
        public VenetsRoads()
        {
            Add(8,false,-184,-94,-178,-77,-115,-50,-65,-43,0,-49,48,-53,73,-27,82,17,110,47,146,42,174,50);
            Add(7,false,-283,74,-225,53,-191,8,-179,-23,-157,-43,-115,-50);
            Add(6,false,-124,-7,-110,-29,-99,-42,-79,-46);
            Add(6,false,-191,8,-146,56,-61,63,18,44,82,17);
            Add(5,false,-10,-24,0,-49,-9,-71,-4,-112,-8,-158,-31,-186,-63,-172,-103,-145);
            Add(6,false,-9,-71,26,-88,59,-124,98,-135,146,-137,177,-106,169,-70,119,-48,85,-38,73,-27);
            Add(5,false,125,-113,98,-135,80,-177,96,-212,150,-305);
            Add(5,false,-103,-145,-111,-121,-100,-77,-74,-61,-65,-43);
            Add(10,true,21,23,71,55,121,100,174,157,220,218,264,271,309,310);
            Add(5,false,110,47,105,73,121,100);
            Add(22,false,-190,-90.3f,190,-329.7f);
        }
        void Add(float width,bool bridge,params float[] controls)
        {
            var points=new List<V>();
            V P(int i){i=Mathf.Clamp(i*2,0,controls.Length-2);return new V(controls[i],0,controls[i+1]);}
            for(int i=0;i<controls.Length/2-1;i++)
            {
                V a=P(i-1),b=P(i),c=P(i+1),d=P(i+2);
                int count=Mathf.CeilToInt(V.Distance(b,c)/2.2f);
                for(int j=0;j<count;j++)
                {
                    float t=(float)j/count;
                    points.Add(b+.5f*t*(c-a+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a))));
                }
            }
            points.Add(P(controls.Length));
            for(int i=0;i<points.Count;i++)
            {
                V p=points[i];
                p.y=bridge?Mathf.Lerp(0,-8.07f,i/(float)(points.Count-1))+4*Mathf.Sin(Mathf.PI*i/(points.Count-1)):
                    (float)VenetsRelief.Local(p.x,p.z);
                p.y+=.34f+Routes.Count*.009f;
                points[i]=p;
                int r=(int)(width*.5f)+5;
                for(int a=-r;a<=r;a++) for(int b=-r;b<=r;b++)
                    verge[600+Mathf.RoundToInt(p.x)+a,500+Mathf.RoundToInt(p.z)+b]=true;
            }
            Routes.Add((points.ToArray(),width,bridge));
        }
    }

    internal sealed partial class VenetsMesh
    {
        public void Campus(VenetsRoads roads)
        {
            foreach(var route in roads.Routes)
            {
                var path=route.path;
                float r=route.width*.5f;
                V previous=default;
                for(int i=0;i<path.Length;i++)
                {
                    V p=path[i];
                    V right=V.Cross(V.up,path[Mathf.Min(path.Length-1,i+1)]-path[Mathf.Max(0,i-1)]).normalized;
                    if(i>0)
                    {
                        V a=path[i-1];
                        void Strip(float l,float h,float m,float k,uint tint)=>
                            Quad(a+l*previous+V.up*h,p+l*right+V.up*h,p+m*right+V.up*k,a+m*previous+V.up*k,tint,V.up);
                        Strip(-r,0,r,0,Road);
                        if(i%4<2)Strip(-.09f,.022f,.09f,.022f,r>9?White:Gold);
                        for(int sign=-1;sign<=1;sign+=2)
                        {
                            float e=sign*r;
                            Strip(e,0,e+sign*.82f,.02f,Pavement);
                            Strip(e-sign*.39f,.015f,e-sign*.53f,.015f,White);
                            Strip(e+sign*.82f,.02f,e+sign*(route.bridge?.82f:3),route.bridge?-1:-2.8f,route.bridge?Steel:0x817563);
                            if(low)continue;
                            Strip(e,.067f,e+sign*.19f,.067f,White);
                            if(i%9==2) Strip(e+sign*.32f,.04f,e+sign*.63f,.04f,Navy);
                            if(i%11==3) Strip(e*.41f,.019f,e*.47f,.019f,0x353639);
                            if(route.bridge)
                            {
                                Beam(a+previous*e+V.up,p+right*e+V.up,.13f,Steel);
                                Beam(p+right*e,p+right*e+V.up,.12f,Steel);
                            }
                            if(r>9 && (i<26 || i>path.Length-26) && i%3==1) Strip(e*.41f,.024f,e*.92f,.024f,White);
                        }
                        if(route.bridge)
                        {
                            Beam(a-V.up*.61f,p-V.up*.61f,1.05f,Steel);
                            if(i%9==1)
                            {
                                float floor=(float)VenetsRelief.Local(p.x,p.z)-2;
                                Ring(p.x,floor,p.z,Mathf.Max(.3f,p.y-floor),2.3f,1.7f,Pavement,10);
                                Block(p-V.up*.82f,right*5.7f,V.up*.74f,V.Cross(V.up,right)*1.5f,Pavement);
                            }
                        }
                    }
                    previous=right;
                }
            }
        }
    }
}
