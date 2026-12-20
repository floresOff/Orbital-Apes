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
        // Shared positions for geometry and the night irradiance map, including
        // the break at the taxiway. The strip heads 302° from its inland end.
        public readonly List<(V at,bool threshold)> Edges=new();
        public bool ApronMouth(V station,int sign)
            =>sign<0 && (station-Routes[14].path[^1]).sqrMagnitude<19.46f*19.46f;

        void RunwayEdges()
        {
            var strip=Routes[13];
            var path=strip.path;
            float length=VenetsPlan.Roads[13].Length;
            for(int i=3;i<path.Length;i+=11)
            {
                V midpoint=(path[i]+path[i-1])*.5f;
                if(Crossing(midpoint,7))continue;
                V right=V.Cross(V.up,path[i]-path[i-1]).normalized;
                float station=V.Distance(path[0],midpoint);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    if(ApronMouth(midpoint,sign))continue;
                    Edges.Add((path[i]+sign*right*(strip.width*.5f+.82f),station<23 || length-station<23));
                }
            }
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
            RunwayEdges();
        }
    }

    internal sealed partial class VenetsMesh
    {
        // Survey X points west and Z south. The strip heads 302° / 122° true.
        // Set the numbers into the banked pavement so the threshold reads from
        // either approach, even when the runway is viewed at a grazing angle.
        void Designator(V[] path,bool reverse,float bank)
        {
            V start=reverse?path[^1]:path[0];
            V axis=(reverse?path[0]:path[^1])-start;
            axis.y=0;axis.Normalize();
            V side=V.Cross(V.up,axis);
            V At(float x,float z)
            {
                V q=start+axis*z+side*x;
                q.y+=((start.x*start.x+start.z*start.z)-(q.x*q.x+q.z*q.z))/2400000;
                return q+V.up*(.041f-Mathf.Abs(x)*bank);
            }
            void Bar(float x,float z,float w,float h)
            {
                float a=x-w*.5f,b=x+w*.5f,u=z-h*.5f,v=z+h*.5f;
                Quad(At(a,u),At(a,v),At(b,v),At(b,u),White,V.up);
            }
            void Digit(float x,int n)
            {
                const float y=27.32f;
                if(n==1)
                {
                    Bar(x,y,.74f,6.6f);
                    Bar(x-.74f,y+2.99f,.74f,.62f);
                    return;
                }
                Bar(x,y+3.01f,3.8f,.66f);
                Bar(x,y-3.01f,3.8f,.66f);
                if(n==0)
                {
                    Bar(x-1.54f,y,.72f,5.36f);
                    Bar(x+1.54f,y,.72f,5.36f);
                    return;
                }
                Bar(x,y,3.8f,.66f);
                Bar(x+1.54f,y+1.505f,.72f,2.35f);
                Bar(x+(n==3?1.54f:-1.54f),y-1.505f,.72f,2.35f);
            }
            Digit(-2.81f,reverse?1:3);
            Digit(2.81f,reverse?2:0);
            for(int s=-1;s<=1;s+=2)
            {
                Bar(5.1f*s,3.22f,10.2f,.47f);
                for(int i=0;i<5;i++)Bar((1.68f+i*1.72f)*s,12.85f,.95f,14.2f);
                Bar(6.41f*s,50,2.889f,10.8f);
                Bar(6.8f*s,88,1.32f,9.43f);
                Bar(4.899f*s,88,1.31f,9.43f);
            }
        }

        // Project the whole doorway onto the banked edge of the runway.
        // The 12 m centre taxiway in the survey describes the wheel track,
        // not the width of the stand needed for a 28 m wingspan.
        void Apron(VenetsRoads roads,bool analysis)
        {
            var hangar=Venets.Sites[3];
            var yaw=Quaternion.Euler(0,Venets.Heading(3),0);
            var runway=roads.Routes[13];
            var pivot=runway.path[0];
            var centre=roads.Routes[14].path[^1];
            var tangent=runway.path[^1]-pivot;
            tangent.y=0;tangent.Normalize();
            var inward=V.Cross(tangent,V.up);
            var strip=VenetsPlan.Roads[13];
            float edge=runway.width*.5f;
            V Point(float x,float t,float raise)
            {
                var door=hangar.At+yaw*V.Scale(new V(1+x,.194f,-24.83f),Venets.HangarScale);
                var sill=centre+tangent*(x*1.04f)+inward*(edge-.24f);
                sill.y=pivot.y+((pivot.x*pivot.x+pivot.z*pivot.z)-(sill.x*sill.x+sill.z*sill.z))/2400000
                       -edge*strip.Crossfall+.018f;
                return V.Lerp(door,sill,t)+V.up*raise;
            }
            void Stripe(float a,float b,float s,float t,float raise,uint paint)
                =>Quad(Point(a,s,raise),Point(b,s,raise),Point(b,t,raise),Point(a,t,raise),paint,V.up);
            for(int k=-4;k<4;k++)
            {
                float x=k*4.5f;
                Stripe(x,x+4.5f,0,1,0,Pavement);
                if(!low && k!=0)Stripe(x,x+.05f,0,1,.012f,0x766f64);
            }
            for(int i=-1;i<=1;i+=2)
            {
                V a=Point(i*18,0,0),b=Point(i*18,1,0);
                Quad(a,b,b+i*tangent*.55f-V.up*.61f,a+i*tangent*.55f-V.up*.61f,Pavement,i*tangent);
                Stripe(i*17.84f,i*17.34f,0,1,.018f,White);
                if(!low)Stripe(i*16.91f,i*16.71f,0,1,.021f,Gold);
            }
            Stripe(-.44f,.44f,0,1,.025f,Road);
            Stripe(-.157f,.157f,0,1,.047f,analysis?0xf35235:Gold);
            if(low)return;
            for(int j=0;j<2;j++)
            for(int k=-5;k<5;k++)
                Stripe(k*1.38f+.21f,k*1.38f+1.17f,.61f+j*.094f,.65f+j*.094f,.039f,Gold);
        }

        public void Campus(VenetsRoads roads,bool analysis=false)
        {
            if(!low)foreach(var edge in roads.Edges)
            {
                var p=edge.at;
                Box(p.x,p.y+.01f,p.z,.52f,.39f,.49f,Steel);
                Box(p.x,p.y+.26f,p.z,.38f,.203f,.363f,edge.threshold?Beacon:Lamp);
            }
            foreach(var p in roads.Lamps){
                Beam(p-V.up*.57f,p+V.up*6.7f,.16f,Steel);
                Box(p.x,p.y+6.65f,p.z,.8f,.28f,.8f,Lamp);
            }
            for(int index=0;index<roads.Routes.Count;index++)
            {
                var route=roads.Routes[index];
                var spec=VenetsPlan.Roads[index];
                var path=route.path;
                if(spec.Name=="Apron"){Apron(roads,analysis);continue;}
                float r=route.width*.5f,station=0,nextPier=0;
                V previous=default;
                bool runway=spec.Use==Route.Runway;
                if(runway && !low)
                {
                    Designator(path,false,spec.Crossfall);
                    Designator(path,true,spec.Crossfall);
                }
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
                    if(!join)
                    {
                        if(runway && station>33 && spec.Length-station>33 && station%17<8)
                            Strip(-.235f,.032f,.235f,.032f,White);
                        if(!runway && (route.bridge || station%9<3))
                            Strip(-.097f,.025f,.097f,.025f,route.bridge?0x9a6d2fu:White);
                        if(!low && !runway && !route.bridge && spec.Use==Route.Main &&
                           (roads.Crossing(p,14) && !roads.Crossing(p,9)) && i%2==0)
                            for(int s=-1;s<=1;s+=2)Strip(s*.24f,.033f,(r-.63f)*s,.033f,White);
                    }
                    bool span=route.bridge && p.z>120 && p.z<282;
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        float e=sign*r;
                        bool shoulder=runway && roads.ApronMouth((a+p)*.5f,sign);
                        if(!join && !shoulder){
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
                            if(!low && runway)
                            {
                                if(station>29 && spec.Length-station>29 && (station<127 || spec.Length-station<127))
                                {
                                    float mark=sign*(2.18f+.061f*Mathf.Sin(station*.118f));
                                    Strip(mark-.19f,.015f,mark+.19f,.015f,0x373f46);
                                    Strip(mark+.33f,.014f,mark+.48f,.014f,0x414951);
                                }
                            }
                            if(!low && route.bridge)
                            {
                                float track=2.16f*sign;
                                Strip(track-.143f,.019f,track+.143f,.019f,Steel);
                                Strip(track-.055f,.029f,track+.055f,.029f,0x485763);
                                if(i%13==3 && span)
                                {
                                    var light=p+right*e+V.up;
                                    Box(light.x,light.y-.26f,light.z,.32f,.92f,.38f,Trim);
                                    Box(light.x,light.y+.27f,light.z,.37f,.36f,.51f,Lamp);
                                }
                            }
                        }
                        float lip=join || shoulder?e:e+sign*.94f;
                        Strip(lip,join || shoulder?0:-.044f,span?lip:lip+sign*2,span?-1.26f:-1.55f,span?Steel:0x817563);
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
