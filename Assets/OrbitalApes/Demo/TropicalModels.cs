using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal enum Flora { RoyalPalm, Coconut, Kapok, RainTree, Fig, Sapling, Shrub, Fern, Banana, Grass, Stone, Litter }

    internal sealed partial class VenetsMesh
    {
        const uint Wood=0x775339, PalmWood=0x99805b;
        // Tapered stems, root buttresses and branches. Texture continuity along each stem.
        void Stem(V from,V to,float r,float tip,uint bark,int count)
        {
            V axis=(to-from).normalized;
            V x=V.Cross(axis,Mathf.Abs(axis.z)>.94f?V.right:V.forward).normalized;
            V z=V.Cross(x,axis);
            V Side(int i)=>x*Mathf.Cos(i*6.283185f/count)+z*Mathf.Sin(i*6.283185f/count);
            float length=(to-from).magnitude;
            for(int i=0;i<count;i++)
            {
                V a=Side(i),b=Side(i+1);
                int k=points.Count;
                Quad(from+a*r,from+b*r,to+b*tip,to+a*tip,bark,a+b);
                normals[k]=normals[k+3]=a;normals[k+1]=normals[k+2]=b;
                float u=6.28f*r/count;
                uv[k]=new Vector2(i*u,0);uv[k+1]=new Vector2((i+1)*u,0);
                uv[k+2]=new Vector2((i+1)*u,length);uv[k+3]=new Vector2(i*u,length);
            }
        }

        // Bent lamina with a raised midrib; used for palm pinnae, banana, grasses and litter.
        void Blade(V root,V reach,float width,float arch,uint tone,int segments)
        {
            V across=V.Cross(reach,V.up).normalized;
            V at=root,edge=across*width*.09f;
            for(int j=1;j<=segments;j++)
            {
                float f=(float)j/segments;
                V q=root+reach*f+V.up*(4*f*(1-f)*arch);
                V tip=across*(width*(.03f+Mathf.Sin(f*3.14159f)))-V.up*(.21f*width);
                for(int side=-1;side<=1;side+=2)
                {
                    int k=points.Count;
                    V outer=side>0?edge:Vector3.Reflect(edge,across);
                    V end=side>0?tip:Vector3.Reflect(tip,across);
                    Quad(at,at+outer,q+end,q,tone,V.up+side*across*.32f);
                    float v=(float)(j-1)/segments;
                    uv[k]=new Vector2(0,v);uv[k+1]=new Vector2(1,v);
                    uv[k+2]=new Vector2(1,f);uv[k+3]=new Vector2(0,f);
                }
                edge=tip;at=q;
            }
        }
        // Each spray is a pair of curved fans carrying separate sprays of textured twigs.
        // Shade each cluster as a continuous crown. A leaf card has two
        // physical sides, but neither side represents a flat glossy wall.
        void Spray(V p,V dir,float radius,uint tone,int count,float depth=1)
        {
            for(int i=0;i<count;i++)
            {
                V radial=Quaternion.AngleAxis(i*137.5f,V.up)*dir;
                V across=V.Cross(radial,V.up).normalized*radius;
                V down=(radial*R(.55f,1.14f)-V.up*(depth*R(.24f,1.09f)))*radius;
                V middle=p+radial*.32f*radius;
                int first=points.Count;
                Quad(middle-across+down,middle+across+down,middle+across*.8f-down*.63f,middle-across*.8f-down*.63f,
                    tone,V.up+radial,true);
                for(int j=first;j<first+4;j++)
                {
                    var offset=(points[j]-p)/radius;
                    offset.y*=.63f;
                    normals[j]=(V.up*.78f+radial*.16f+offset*.64f+dir*.09f).normalized;
                }
            }
        }
        void PalmTree(bool coconut,int lod)
        {
            float h=coconut?10.7f:15.6f;
            V Trunk(float t)=>new((coconut?2.45f:.61f)*t*t,h*t-.38f,Mathf.Sin(t*4)*.24f);
            int steps=lod==0?9:lod==1?4:1;
            for(int i=0;i<steps;i++){
                float f=(float)i/steps;
                Stem(Trunk(f),Trunk((i+1f)/steps),.33f-.16f*f,.33f-.16f*(i+1)/steps,PalmWood,lod==0?10:5);
            }
            V crown=Trunk(1);
            int leaves=lod==0?20:lod==1?14:10;
            for(int i=0;i<leaves;i++){
                float f=(i+.5f)/leaves;
                V a=Rad(i*2.4f);
                float len=(coconut?4.7f:4.1f)*(.45f+.55f*Mathf.Sin(f*2.5f));
                V Tip(float u)=>crown+a*(u*len)+V.up*(u*(6.1f-f*5.7f)-u*u*3.35f);
                uint tone=i%4==0?0x799533u:i%4==1?0x426b24u:coconut?0x5c842bu:0x42732au;
                int ribs=lod==0?11:lod==1?5:3;
                for(int j=0;j<ribs;j++){
                    float t=(float)j/ribs;
                    V p=Tip(t),q=Tip((j+1f)/ribs);
                    float w=.21f+.58f*Mathf.Sin(t*3.14f);
                    if(lod==0){
                        Stem(p,q,.055f,.033f,PalmWood,3);
                        for(int s=-1;s<=1;s+=2)
                            Blade(p,V.Cross(a,V.up)*(w*s)+a*.52f-V.up*.42f,.206f,.12f,tone,3);
                    }
                    else{
                        // Both halves share the same curved rachis. Evaluate the
                        // outer edge at the joint, independent of the segment.
                        V side=V.Cross(a,V.up);
                        float u=(j+1f)/ribs;
                        V Edge(float v,int sign)
                        {
                            float spread=.032f+.78f*Mathf.Sin(Mathf.PI*v);
                            float sag=.43f+.16f*Mathf.Sin(i*2.7f+v*3+sign);
                            return Tip(v)+(side*sign+a*.38f-V.up*sag)*spread;
                        }
                        for(int sign=-1;sign<=1;sign+=2){
                            int k=points.Count;
                            Quad(p,Edge(t,sign),Edge(u,sign),q,tone,V.up+side*(sign*.44f));
                            // -1 at the rib, -2 at the fringe. Ordinary blades
                            // have positive U and retain their original finish.
                            uv[k]=new Vector2(-1,t);uv[k+1]=new Vector2(-2,t);
                            uv[k+2]=new Vector2(-2,u);uv[k+3]=new Vector2(-1,u);
                        }
                    }
                }
            }
        }
        public void Plant(Flora species,int lod)
        {
            if((int)species<=(int)Flora.Coconut){PalmTree(species==Flora.Coconut,lod);return;}
            if(species==Flora.Stone){
                Ring(0,-.37f,0,.68f,.84f,.47f,0x776b58,8);
                Dome(.23f,.22f,.03f,.42f,0x817966);return;
            }
            if(species==Flora.Litter){
                Stem(new V(-.82f,.12f,.1f),new V(.78f,.15f,.34f),.14f,.09f,Wood,6);
                for(int i=0;i<14;i++) Blade(Rad(i*2.41f)*R(.18f,.76f)+V.up*.13f,Rad(i)*.27f,.074f,.046f,0x89632c,3);
                return;
            }
            if((int)species>=(int)Flora.Fern){
                bool fern=species==Flora.Fern,grass=species==Flora.Grass;
                int n=grass?21:fern?10:9;
                for(int i=0;i<n;i++){
                    var a=Rad(i*2.4f);
                    float h=R(.3f,1.1f);
                    V b=a*(grass?.29f:fern?1.27f:1.75f)+V.up*h*(grass?.57f:fern?.74f:2);
                    uint pigment=i%2==0?0x689832u:0x497826u;
                    if(!fern || lod!=0)Blade(grass?a*.23f:V.zero,b,grass?.042f:fern?.22f:.42f,h*.48f,pigment,lod==0?6:3);
                    else for(int j=0;j<10;j++){
                        float f=j*.1f;
                        V p=b*f+V.up*(1.9f*f*(1-f)*h);
                        for(int s=-1;s<=1;s+=2)
                            Blade(p,V.Cross(a,V.up)*(.34f*s*(1-f*.63f))+b*.18f,.059f,.056f,pigment,3);
                    }
                }
                return;
            }
            bool high=species==Flora.Kapok,flat=species==Flora.RainTree;
            float tall=species switch{Flora.Kapok=>20,Flora.RainTree=>12,Flora.Fig=>9,Flora.Sapling=>5,_=>1.85f};
            float r=flat?8.3f:tall*(high?.37f:.53f);
            float girth=tall*(high?.032f:.026f);
            V fork=new V(girth,tall*(high?.61f:.4f),0);
            uint paint=flat?0x615044u:Wood;
            uint tint=high?0x476620u:flat?0x67812cu:species==Flora.Shrub?0x537a25u:0x326128u;
            if(lod==2)
            {
                // Three asymmetrical boughs share the same eight cards as
                // the old distant model. Extend the trunk into the crown.
                var heart=V.up*(tall*(flat?.88f:.81f));
                Stem(V.down*.55f,heart,girth*1.52f,girth*.48f,paint,5);
                float depth=flat?.62f:high?1.12f:.91f;
                var side=Rad(high?.86f:flat?.3f:1.55f);
                var back=V.Cross(side,V.up);
                float span=flat?.57f:high?.43f:.37f;
                Spray(heart+side*(span*r),side,r*.66f,tint,3,depth);
                Spray(heart-(side*span+back*.19f)*r,-side,r*.72f,tint,3,depth);
                Spray(V.up*tall+back*(r*.33f),back,r*(flat?.69f:.58f),high?0x62772bu:0x536d2fu,2,depth);
                return;
            }
            Stem(V.down*.55f,fork,girth*1.52f,girth*.79f,paint,lod==0?12:5);
            if(lod==0) for(int j=0;j<7;j++)
                {
                var a=Rad(j*.898f+R(-.26f,.26f));
                V knee=a*girth*R(1.25f,2.4f)+V.up*girth*.37f;
                Stem(V.up*girth*R(.92f,3.54f),knee,girth*.67f,girth*.37f,paint,7);
                Stem(knee,(a+Rad(j*2.3f)*.32f)*girth*R(2.8f,5.4f)-V.up*.24f,girth*.37f,girth*.06f,paint,6);
            }
            int arms=high?11:flat?10:7;
            for(int i=0;i<arms;i++){
                float t=(i+.5f)/arms;
                V a=Rad(i*2.4f);
                V end=V.up*(tall*(1-t*(flat?.15f:.27f)))+a*r*(.24f+.61f*t);
                V elbow=V.Lerp(fork,end,.57f)+a*r*(flat?.14f:-.09f);
                Stem(fork,elbow,girth*.49f,girth*.28f,paint,lod==0?7:3);
                Stem(elbow,end,girth*.28f,girth*.094f,paint,lod==0?5:3);
                uint tone=i%4==0?0x648432u:i%4==1?0x37591au:tint;
                if(lod==1)Spray(end,a,r*.52f,tone,3);
                else for(int j=-1;j<=1;j++){
                    V tip=end+V.Cross(a,V.up)*(r*.28f*j)+a*R(-.12f,.23f)*r+V.up*r*R(-.22f,.13f);
                    Stem(elbow,tip,girth*.17f,.024f,paint,4);
                    Spray(tip,a,r*.36f,tone,5);
                }
            }
        }
    }
}
