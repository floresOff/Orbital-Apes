using System.Collections.Generic;
using OrbitalApes.Planets;
using UnityEngine;
using V=UnityEngine.Vector3;
using Route=OrbitalApes.Planets.VenetsPlan.Type;

namespace OrbitalApes.Demo
{
    internal sealed class VenetsRoads
    {
        public readonly List<(V[] path,float width,bool bridge)> Routes=new();
        public readonly List<V> Lamps=new();
        public readonly List<V> Junctions=new();
        readonly byte[] clearance=new byte[800*800];
        public float Margin(float x,float z)
        {
            int a=Mathf.RoundToInt(x)+400,b=Mathf.RoundToInt(z)+400;
            return (uint)a>=800 || (uint)b>=800 ? 40 : 40-clearance[b*800+a]*.25f;
        }
        public bool Crossing(V p,float distance)
        {
            foreach(var q in Junctions)
                if((p-q).sqrMagnitude<distance*distance)return true;
            return false;
        }
        public VenetsRoads()
        {
            foreach(var road in VenetsPlan.Roads)
            {
                var path=new V[road.Nodes.Length];
                bool haul=road.Use==Route.Haul;
                float r=road.Width*.5f;
                for(int i=0;i<path.Length;i++)
                {
                    V p=road.Nodes[i];
                    p.y+=.36f-(p.x*p.x+p.z*p.z)/2400000;
                    path[i]=p;
                    int pad=(int)r+15;
                    int u=Mathf.RoundToInt(p.x),v=Mathf.RoundToInt(p.z);
                    for(int j=-pad;j<=pad;j++)for(int k=-pad;k<=pad;k++){
                        int cell=(v+j+400)*800+u+k+400;
                        float dx=u+k-p.x,dz=v+j-p.z;
                        float gap=Mathf.Sqrt(dx*dx+dz*dz)-r;
                        if(gap>13)continue;
                        byte weight=(byte)Mathf.CeilToInt(4*(40-gap));
                        if(clearance[cell]<weight)clearance[cell]=weight;
                    }
                }
                if(road.Use==Route.Main || haul){
                    float next=16,progress=0;
                    for(int i=1;i<path.Length;i++){
                        progress+=V.Distance(path[i],path[i-1]);
                        if(progress<next || road.Length-progress<9)continue;
                        var right=V.Cross(V.up,path[i]-path[i-1]).normalized;
                        var foot=path[i]+right*(r+.67f);
                        if(Margin(foot.x,foot.z)>-.2f)Lamps.Add(foot);
                        next+=haul?28:32;
                    }
                }
                Routes.Add((path,road.Width,haul));
            }
            Lamps.RemoveAll(p=>Margin(p.x,p.z)<.1f);
            // Only T junctions and apron crossings interrupt the through markings.
            foreach(int index in new[]{7,8,9,10,12,14})
            {
                var line=Routes[index].path;
                Junctions.Add(line[0]);
                if(index==12 || index==14)Junctions.Add(line[^1]);
            }
            Lamps.RemoveAll(p=>Crossing(p,10));
        }
    }

    internal sealed partial class VenetsMesh
    {
        public void Campus(VenetsRoads roads,bool analysis=false)
        {
            foreach(var p in roads.Lamps){
                Beam(p-V.up*.57f,p+V.up*6.7f,.16f,Steel);
                Box(p.x,p.y+6.65f,p.z,.8f,.28f,.8f,Lamp);
            }
            for(int index=0;index<roads.Routes.Count;index++)
            {
                var route=roads.Routes[index];
                var spec=VenetsPlan.Roads[index];
                var path=route.path;
                float r=route.width*.5f,station=0,nextPier=0;
                V previous=default;
                bool runway=spec.Use==Route.Runway;
                for(int i=0;i<path.Length;i++)
                {
                    V p=path[i];
                    V right=V.Cross(V.up,path[Mathf.Min(path.Length-1,i+1)]-path[Mathf.Max(0,i-1)]).normalized;
                    if(i==0){previous=right;continue;}
                    V a=path[i-1];
                    float step=V.Distance(a,p);
                    bool join=roads.Crossing((a+p)*.5f,7);
                    float offset=spec.Use==Route.Access?-.045f:route.bridge?.025f:0;
                    float Bank(float across)=>offset-Mathf.Abs(across)*spec.Crossfall;
                    void Strip(float l,float h,float m,float k,uint tint)
                    {
                        h+=Bank(l);k+=Bank(m);
                        int first=uv.Count;
                        Quad(a+l*previous+V.up*h,p+l*right+V.up*h,p+m*right+V.up*k,a+m*previous+V.up*k,tint,V.up);
                        uv[first]=new Vector2(station,l);
                        uv[first+1]=new Vector2(station+step,l);
                        uv[first+2]=new Vector2(station+step,m);
                        uv[first+3]=new Vector2(station,m);
                    }
                    uint surface=route.bridge?Pavement:Road;
                    Strip(-r,0,0,0,surface);Strip(0,0,r,0,surface);
                    if(!join && (station%9<3 || route.bridge))
                        Strip(-.082f,.025f,.082f,.025f,runway?White:Gold);
                    bool span=route.bridge && p.z>120 && p.z<282;
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        float e=sign*r;
                        if(!join){
                            Strip(e-sign*.36f,.023f,e-sign*.50f,.023f,White);
                            Strip(e,0,e+sign*.94f,-.044f,span?Steel:0x938977);
                            if(!low){
                                Strip(e,.078f,e+sign*.16f,.078f,Pavement);
                                if(station%14<1.6f) Strip(e+sign*.21f,.01f,e+sign*.51f,.01f,Navy);
                                if(!runway)for(int j=-1;j<=1;j+=2){
                                    float wheel=e*.5f+j*.97f;
                                    Strip(wheel-.12f,.011f,wheel+.12f,.011f,route.bridge?0x9f9e94u:0x41454au);
                                }
                            }
                            if(runway && (station<32 || spec.Length-station<32) && station%5<1.6f)
                                Strip(.42f*e,.025f,.91f*e,.025f,White);
                        }
                        float lip=join?e:e+sign*.94f;
                        Strip(lip,join?0:-.044f,span?lip:lip+sign*2,span?-1.26f:-1.55f,span?Steel:0x817563);
                        if(span && !low)
                        {
                            Beam(a+previous*e+V.up,p+right*e+V.up,.13f,Steel);
                            if(i%2==0)Beam(p+right*e,p+right*e+V.up,.12f,Steel);
                            Beam(a+previous*e-V.up,p+right*e-V.up,.57f,Steel);
                        }
                        if(analysis)
                        {
                            Strip(e,.24f,e-sign*.39f,.24f,0x21ffb1);
                            if(route.bridge && i%18==0)
                            {
                                V corner=p+sign*right*5;
                                Beam(corner,corner+V.up*18,.33f,Gold);
                                Beam(corner+V.up*18,p+V.up*18,.33f,Gold);
                            }
                        }
                    }
                    if(analysis)Strip(-.25f,.28f,.25f,.28f,0xf35235);
                    if(span){
                        Strip(-r,-1.23f,r,-1.23f,Steel);
                        if(station>=nextPier){
                            nextPier=station+22;
                            float ground=(float)VenetsRelief.Local(p.x,p.z)-2;
                            Ring(p.x,ground,p.z,Mathf.Max(.3f,p.y-ground),2.6f,2,Pavement,12);
                            Block(p-V.up*1.41f,right*8.6f,V.up*.84f,V.Cross(V.up,right)*1.5f,Pavement);
                        }
                    }
                    station+=step;previous=right;
                }
            }
        }
    }
}
