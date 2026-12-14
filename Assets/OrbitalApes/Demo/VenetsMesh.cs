using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    // Geometry is authored in metres. Alpha identifies the finish in Venets.shader.
    internal sealed partial class VenetsMesh
    {
        const uint White=0xe6e5db, Navy=0x203547, Blue=0x236488, Trim=0xf28725,
            Glass=0x255674,Steel=0x8397a5,Gold=0xffb32a,Pavement=0xbcb9ac,
            Road=0x484f56,Grass=0x759342,Lamp=0xffe6a1,Red=0xd94423,Beacon=0xff3722;
        readonly List<V> points=new(),normals=new();
        readonly List<Color32> colour=new();
        readonly List<Vector2> uv=new();
        readonly List<int> tris=new();
        readonly bool low;
        readonly System.Random random=new(1747);
        float R(float min,float max)=>min+(float)random.NextDouble()*(max-min);
        readonly byte[] skyline;
        readonly V offset;
        internal VenetsMesh(bool low=false,byte[] skyline=null,V offset=default)
        {this.low=low;this.skyline=skyline;this.offset=offset;}

        // One sample per metre. Only static volumes contribute to the ground shadow.
        void Stamp(float x,float z,float w,float d,float height,bool round=false)
        {
            if(skyline==null || height<.65f) return;
            x+=offset.x+384;z+=offset.z+320;
            byte code=(byte)Mathf.Min(255,Mathf.CeilToInt(height*3));
            for(int j=Mathf.Max(0,Mathf.RoundToInt(z-d/2));j<Mathf.Min(768,z+d/2);j++)
            for(int i=Mathf.Max(0,Mathf.RoundToInt(x-w/2));i<Mathf.Min(768,x+w/2);i++)
            {
                if(round && (i+.5f-x)*(i+.5f-x)+(j+.5f-z)*(j+.5f-z)>w*w*.25f) continue;
                int index=j*768+i;
                if(skyline[index]<code) skyline[index]=code;
            }
        }
        internal Mesh Finish(string label)
        {
            var m=new Mesh{name=label,indexFormat=points.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16};
            m.SetVertices(points);m.SetNormals(normals);m.SetColors(colour);m.SetUVs(0,uv);
            m.SetTriangles(tris,0);
            m.UploadMeshData(true);
            return m;
        }
        void Quad(V a,V b,V c,V d,uint paint,V outside)
        {
            var n=V.Cross(b-a,d-a).normalized;
            if(V.Dot(n,outside)<0) n=-n;
            int k=points.Count;
            byte code=paint switch{Glass=>1,Steel=>2,Lamp=>3,Beacon=>4,Grass=>5,Road=>6,Pavement=>7,_=>0};
            var color=new Color32((byte)(paint>>16),(byte)(paint>>8),(byte)paint,code);
            void Point(V p,float u,float v)
            {points.Add(p);normals.Add(n);colour.Add(color);uv.Add(new Vector2(u,v));}
            float w=(a-b).magnitude,h=(a-d).magnitude;
            Point(a,0,0);Point(b,w,0);Point(c,w,h);Point(d,0,h);
            tris.Add(k);tris.Add(k+1);tris.Add(k+2);tris.Add(k);tris.Add(k+2);tris.Add(k+3);
        }
        void Box(float x,float y,float z,float w,float h,float depth,uint paint,float yaw=0)
        {
            Stamp(x,z,w,depth,y+h*.5f);
            var q=Quaternion.Euler(0,yaw,0);
            Block(new V(x,y,z),q*V.right*w*.5f,V.up*h*.5f,q*V.forward*depth*.5f,paint);
        }
        void Block(V p,V x,V y,V z,uint paint)
        {
            void Face(V d,V a,V b)=>Quad(p+d-a-b,p+d+a-b,p+d+a+b,p+d-a+b,paint,d);
            Face(x,z,y);Face(-x,z,y);Face(y,x,z);Face(-y,x,z);Face(z,x,y);Face(-z,x,y);
        }
        void Beam(V a,V b,float size,uint paint)
        {
            var dir=b-a;
            var q=Quaternion.FromToRotation(V.forward,dir.normalized);
            Block((a+b)*.5f,q*V.right*size*.5f,q*V.up*size*.5f,dir*.5f,paint);
        }
        static V Rad(float angle)=>new(Mathf.Cos(angle),0,Mathf.Sin(angle));
        void Ring(float x,float bottom,float z,float h,float r,float top,uint paint,int sides=24)
        {
            Stamp(x,z,r*2,r*2,bottom+h,true);
            if(low) sides=Mathf.Max(6,sides/2);
            var p=new V(x,bottom,z);var q=p+V.up*h;
            for(int i=0;i<sides;i++)
            {
                var a=Rad(i*Mathf.PI*2/sides);
                var b=Rad((i+1)*Mathf.PI*2/sides);
                Quad(p+a*r,p+b*r,q+b*top,q+a*top,paint,a+b+V.up*(r-top)/h);
                if(top>0) Quad(q+a*top,q+b*top,q,q,paint,V.up);
            }
        }
        void Dome(float x,float y,float z,float r,uint paint)
        {
            int steps=low?4:10;
            for(int i=0;i<steps;i++){
                float a=i*1.5708f/steps,b=(i+1)*1.5708f/steps;
                Ring(x,y+r*Mathf.Sin(a),z,r*(Mathf.Sin(b)-Mathf.Sin(a)),r*Mathf.Cos(a),Mathf.Max(.001f,r*Mathf.Cos(b)),paint,32);
            }
        }
        void Arch(float x,float y,float z,float w,float h,float length,float thickness,uint paint)
        {
            int n=low?10:28;
            V Point(int i)=>new(x+w*Mathf.Cos(i*Mathf.PI/n),y+h*Mathf.Sin(i*Mathf.PI/n),z);
            for(int i=0;i<n;i++)
            {
                var a=Point(i);var b=Point(i+1);var chord=b-a;
                Block((a+b)/2,chord*.515f,V.Cross(V.forward,chord).normalized*thickness*.5f,V.forward*length*.5f,paint);
            }
        }
        void Tower(float x,float z,int levels,float w,uint paint)
        {
            for(int i=0;i<levels;i++){
                float y=i*5;
                Box(x,y+.12f,z,w+.6f,.24f,w+.6f,Steel);
                for(int s=-1;s<=1;s+=2){
                    Box(x+s*w/2,y+2.5f,z,.33f,5,w<3?.25f:.42f,paint);
                    if(!low) Beam(new V(x-w/2,y,z+s*w/2),new V(x+w/2,y+5,z+s*w/2),.19f,paint);
                    Box(x+s*w/2,y+2.5f,z+s*w/2,.34f,5,.34f,paint);
                    Box(x+s*w/2,y+2.5f,z-s*w/2,.34f,5,.34f,paint);
                    Beam(new V(x+s*w/2,y,z-w/2),new V(x+s*w/2,y+5,z+w/2),.23f,paint);
                }
            }
            Box(x,levels*5,z,w+.4f,.35f,w+.4f,White);
            Ring(x,levels*5,z,.9f,.46f,.38f,Beacon,8);
        }
        void Office(float x,float z,float w,float d,int floors,uint stripe=Trim)
        {
            for(int f=0;f<floors;f++){
                float y=f*4;
                Box(x,y+2,z,w,4,d,White);
                Box(x,y+2.24f,z,w+.24f,1.98f,d+.24f,Glass);
                Box(x,y+3.45f,z,w+.84f,.37f,d+.84f,f==floors-1?stripe:Steel);
                if(!low) for(float i=2;i<w;i+=3)
                    for(int s=-1;s<=1;s+=2) Box(x+i-w/2,y+2.2f,z+s*d/2,.23f,2.1f,.42f,White);
            }
            float top=4*floors;
            Box(x,top,z,w+1,.55f,d+1,White);
            Box(x,top+.32f,z,w-1,.21f,d-1,Steel);
            Box(x,1.75f,z-d/2-.26f,5,3.5f,.7f,Navy);
            Box(x,3.38f,z-d/2-1.6f,8,.35f,4,White);
            if(low)return;
            for(float i=3;i<w-3;i+=6){
                Box(x+i-w/2,top+1,z+1,4,1.3f,3,White);
                Ring(x+i-w/2,top+1.6f,z+1,.25f,1,1,Navy,12);
                for(int j=-3;j<=3;j++) Box(x+i-w/2+j*.25f,top+1.9f,z+1,.07f,.07f,1.45f,Steel);
            }
        }

        public void Exterior(int id)
        {
            switch(id)
            {
                case 0:
                    Box(0,31,0,45,62,47,White);
                    Arch(0,62,0,21.8f,9,47,1.6f,White);
                    Box(0,64,0,38,5,46,White);
                    Box(0,69,0,27,6,36,White);
                    Box(0,70,0,28,2,37,Glass);
                    Box(0,73,0,17,2,24,Steel);
                    for(int s=-1;s<=1;s+=2){
                        Office(s*33,3,22,33,s==1?4:5);
                        Box(0,54,0,45.55f,2.4f,47.55f,Trim);
                        Box(s*15,31,-24,2.4f,62,2,Trim);
                        Box(s*12.7f,30,-25,2,60,2.5f,Steel);
                        Beam(new V(s*14,17,-24),new V(s*17,0,-29),2.3f,White);
                        for(int i=-3;i<=3;i++){
                            Box(s*22.6f,34,i*6,1,47,.65f,Steel);
                            if(i%2==0) Box(s*22.75f,35,i*6+2.5f,1,34,2,Glass);
                        }
                        Box(s*15,62,-24,1,1,1,Beacon);
                    }
                    for(int i=-5;i<=5;i++)
                    {
                        Box(i*3.4f,66,-23.7f,3.2f,3.6f,.68f,Glass);
                        Box(i*3.4f,64,-23.7f,3.4f,.3f,1,Steel);
                    }
                    Box(0,29,-23.9f,24,58,1,Navy);
                    for(int i=-2;i<=2;i++) Box(i*5,59,-24,.72f,.55f,1,Lamp);
                    break;
                case 1:
                    Office(-12,0,38,29,4);
                    Office(20,5,21,24,3);
                    Ring(3,0,-10,17,13,13,Glass,40);
                    for(int i=0;i<32;i++){
                        var p=Rad(i*.19635f)*13.17f;Box(3+p.x,8,-10+p.z,.33f,16,.33f,Steel);
                    }
                    Box(3,3,-23,10,6,2,Navy);
                    Box(3,4,-25,14,.62f,7,Trim);
                    for(int f=0;f<=4;f++) Ring(3,f*4,-10,.54f,14,14,White);
                    Tower(-23,4,6,2,Red);
                    break;
                case 2:
                    Office(0,4,53,24,2,Blue);
                    Ring(0,0,-6,15,14,13,White);
                    Ring(0,10,-6,4,13.8f,13.8f,Glass);
                    Ring(0,15,-6,1,14.4f,14.4f,Steel);
                    Dome(0,16,-6,12.8f,White);
                    for(int j=0;j<20;j++){
                        var v=Rad(j*.31416f)*13.73f;
                        Box(v.x,6,v.z-6,.5f,12,.5f,Steel);
                    }
                    Box(0,2,-20,8,4,3,Glass);Box(0,4,-22,13,.46f,6,Blue);
                    Arch(0,16,-6,13,13,2,.75f,Navy);
                    Ring(20,8,3,3,3,3,Steel);
                    Dome(20,11,3,3,White);
                    break;
                case 3:
                    Arch(0,9,0,34,13,44,1.2f,Blue);
                    for(int i=-3;i<=3;i++) Arch(0,9,i*7,34.4f,13.45f,.68f,.9f,White);
                    for(int s=-1;s<=1;s+=2){
                        Box(s*33.5f,4.5f,0,2,9,44,White);
                        Box(s*34.4f,6,0,1.2f,1.6f,44,Trim);
                        Box(0,5,s*21.5f,66,10,1,Steel);
                        for(int i=-16;i<=16;i++) Box(i*2,9,s*21.5f,2,12*Mathf.Sqrt(1-i*i/280f),1,Navy);
                        Arch(0,9,s*22,34,13,1.6f,1.8f,White);
                    }
                    Box(0,6,-22.3f,45,11,.8f,Navy);
                    for(int i=-5;i<=5;i++) Box(i*4,5.5f,-23,3.94f,10.8f,.9f,Steel);
                    break;
                case 4:
                    Office(0,0,34,19,2);
                    Ring(8,8,0,11,3.2f,4,White,10);
                    Ring(8,18,0,5,5,7,Glass,10);
                    Ring(8,23,0,1,7.8f,7.8f,White,10);
                    Tower(-8,1,5,2,Steel);
                    break;
                default:
                    Box(0,.15f,0,80,.3f,80,Pavement);
                    Box(0,.34f,-28,8,.1f,22,Navy);
                    for(int i=-9;i<=9;i++) Box(0,.43f,-28+i,8,.1f,.36f,Steel);
                    for(int s=-1;s<=1;s+=2){
                        Tower(s*32,29,9,1.8f,Steel);
                        Tower(s*32,-29,7,1.6f,Steel);
                        Box(s*32,35,-29,4,1.8f,.6f,Lamp);
                        Box(s*22,.45f,-8,.75f,.6f,54,Navy);
                        for(int i=-18;i<18;i+=2) Box(i,.34f,-22,1.35f,.08f,.75f,Gold);
                    }
                    Box(0,.35f,12,5,.3f,26,Navy);
                    for(int j=1;j<=23;j++) Box(0,.51f,j,4.7f,.06f,.23f,Steel);
                    for(int s=-1;s<=1;s+=2){
                        for(int j=-33;j<=33;j+=3) Box(s*38,1.05f,j,.11f,1.55f,.11f,Gold);
                        Box(s*38,1.78f,0,.14f,.14f,66,Gold);
                        Box(s*38,1.12f,0,.14f,.14f,66,Gold);
                        Box(s*16,.42f,0,.18f,.1f,38,White);
                    }
                    if(id==6) Tower(8,0,7,4,Red);
                    break;
            }
        }
        public void Gate()
        {
            Box(0,0,0,11.3f,56,1,Blue);
            for(int y=-27;y<28;y+=2) Box(0,y,-.55f,11.3f,.14f,.22f,Steel);
            Box(0,21,-.57f,10,1.9f,.26f,Glass);
            Box(0,-27,-.67f,11,.44f,.24f,Gold);
        }
        public void Dish()
        {
            Ring(0,0,0,4,1.1f,.76f,Steel);
            for(int i=0;i<6;i++) Ring(0,4+i*i*.061f,0,(2*i+1)*.061f,i+.01f,i+1,White,32);
            for(int j=0;j<3;j++) Beam(Rad(j*2.0944f)*5+V.up*5.7f,V.up*10,.12f,Steel);
            Ring(0,9.5f,0,1,.6f,.45f,Trim);
        }
    }
}
