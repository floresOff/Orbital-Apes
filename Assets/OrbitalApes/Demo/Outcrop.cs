using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed partial class VenetsMesh
    {
        // Angular shoulders with a tilted cap. The lower ring passes through
        // the bed so the fragment remains embedded on an inclined slope.
        internal void Outcrop()
        {
            V[] ring=new V[8];
            for(int i=0;i<8;i++){
                var d=Rad((i+R(-.19f,.19f))*(Mathf.PI/4))*R(.73f,1.08f);
                ring[i]=new V(d.x,0,d.z*.73f);
            }
            float[] height={-.74f,.11f,.43f,.65f};
            float[] width={.81f,1,.85f,.57f};
            V At(int i,int level){
                V p=ring[i%8]*width[level];
                float seam=Mathf.Sin(i%8*3.13f+level)*.063f;
                return new V(p.x-.095f*level,height[level]+.19f*p.x-.074f*p.z+seam,p.z);
            }
            const uint pigment=0x9c9081;
            for(int side=0;side<8;side++)
            for(int j=0;j<3;j++)
                Quad(At(side,j),At(side+1,j),At(side+1,j+1),At(side,j+1),pigment,ring[side]);
            for(int i=1;i<=5;i+=2)
                Quad(At(0,3),At(i,3),At(i+1,3),At(i+2,3),pigment,V.up);
        }
    }
}
