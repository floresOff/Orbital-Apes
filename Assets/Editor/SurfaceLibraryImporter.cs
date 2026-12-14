using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Threading.Tasks;
using OrbitalApes.Planets;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

// Original periodic material recipes. Source evaluation at 2K; area-filter the
// physical quantities before differentiating and compressing. No runtime bake.
[ScriptedImporter(1,"strata")]
public sealed class SurfaceLibraryImporter : ScriptedImporter
{
    const int S=SurfaceLibrary.SourceSize, N=SurfaceLibrary.Size, Ratio=S/N;
    const float Tau=6.28318530718f;
    static float Sat(float x)=>Math.Max(0,Math.Min(1,x));
    static float Ease(float x){x=Sat(x);return x*x*(3-2*x);}
    static float Hash(int x,int y,int seed)
    {
        uint h=unchecked((uint)(x*73856093 ^ y*19349663 ^ seed*83492791));
        h=unchecked((h^(h>>16))*0x7feb352d);
        h=unchecked((h^(h>>15))*0x846ca68b);
        return (h^(h>>16))*(1f/4294967296f);
    }

    static float Noise(float u,float v,int cells,int seed)
    {
        float x=u*cells,y=v*cells;
        int a=(int)x,b=(int)y;
        float tx=Ease(x-a),ty=Ease(y-b);
        int c=(a+1)%cells,d=(b+1)%cells;
        return (1-ty)*((1-tx)*Hash(a,b,seed)+tx*Hash(c,b,seed))+
            ty*((1-tx)*Hash(a,d,seed)+tx*Hash(c,d,seed))-.5f;
    }

    struct Grain
    {
        public float bulk,warp,chip,dust,speck;
        public float fissure,stone,vein,seed;
    }

    // Two nearest Voronoi centres give angular shards and weathered joint margins.
    static void Cells(float u,float v,int scale,int seed,out float edge,out float radius,out float tint)
    {
        float x=(u+1)*scale,y=(v+1)*scale;
        float first=10,second=10;
        tint=0;
        for(int j=(int)y-1;j<=(int)y+1;j++)
        for(int i=(int)x-1;i<=(int)x+1;i++)
        {
            int a=i%scale,b=j%scale;
            float dx=x-i-.1f-.8f*Hash(a,b,seed);
            float dy=y-j-.1f-.8f*Hash(a,b,seed+7);
            float q=dx*dx+dy*dy;
            if(q<first){second=first;first=q;tint=Hash(a,b,seed+23);}
            else if(q<second) second=q;
        }
        radius=MathF.Sqrt(first);
        edge=MathF.Sqrt(second)-radius;
    }

    static Grain[] Bed()
    {
        var bed=new Grain[S*S];
        Parallel.For(0,S,y=>{
            for(int x=0;x<S;x++)
            {
                float u=(x+.5f)/S,v=(y+.5f)/S;
                ref var a=ref bed[y*S+x];
                a.bulk=Noise(u,v,4,43)+.55f*Noise(u,v,11,7);
                a.warp=Noise(u,v,7,118)+.35f*Noise(u,v,26,70);
                a.chip=Noise(u,v,57,31)+.65f*Noise(u,v,143,130);
                a.dust=Noise(u,v,247,58)+.78f*Noise(u,v,452,97);
                a.speck=Hash(x,y,177)-.5f;
                Cells(u+a.bulk*.03f+a.chip*.004f,v+a.warp*.035f+a.dust*.0015f,6,40,out float g,out _,out float tone);
                a.fissure=(1-Ease(g*17))*(.4f+tone*.6f);
                Cells(u+a.dust*.0009f,v+a.chip*.0016f,37,93,out float f,out float d,out a.seed);
                a.stone=Ease((.44f-d+a.chip*.06f)*6)*Ease(f*9);
                a.vein=1-Ease(f*13);
            }
        });
        return bed;
    }

    static void Material(int id,float u,float v,in Grain a,out float h,out float tint,out float hue,out float wet)
    {
        float b=a.bulk,w=a.warp,c=a.chip,d=a.dust,s=a.speck,f=a.fissure,z=a.seed-.5f;
        float pebble=a.stone*Ease(3*z+.3f);
        float pore=Ease((-d-.19f)*6);
        float vein=a.vein;
        float ripple=MathF.Sin(Tau*(v*16+u*3+.45f*b+.16f*w+.032f*c));
        float grit=d*.06f+s*.16f;
        wet=0;hue=z*.14f+c*.12f;
        switch(id)
        {
            case 0: // interlocking light and dark minerals
                h=.34f*b+.18f*w+.12f*c-.32f*f+.08f*z+grit;
                tint=.42f*c+.41f*z+.42f*d+.63f*s-.69f*f;break;
            case 1:
                h=.30f*w-.28f*f+.17f*c-.12f*pore+.75f*grit;
                tint=.55f*w-.55f*pore-.55f*f+.34f*c+.42f*s;break;
            case 2:
                float lamina=MathF.Sin(Tau*(v*9+u*2+.6f*b+.14f*w+.025f*c));
                h=.12f*b+.15f*Ease(2*lamina)+.08f*ripple+.07f*c-.2f*f+.6f*grit;
                tint=.27f*lamina+.15f*ripple+.2f*d-.42f*f;break;
            case 3:
                h=.27f*b+.19f*w+.10f*c+.12f*pebble-.13f*f+grit;
                tint=.37f*b+.42f*c+.3f*pebble-.41f*f-.22f*pore;break;
            case 4:
                h=.13f*b+.09f*c+.12f*pebble-.11f*vein+grit;
                tint=.29f*w+.22f*c-.38f*vein+.35f*pebble+.42f*d;break;
            case 5:
                wet=Ease(.26f-b-w);
                h=.12f*b+(.14f*pebble+.08f*c+grit)*(1-.81f*wet);
                tint=.39f*c+.32f*b+.23f*pebble-.48f*wet;break;
            case 6:
                float litter=Ease(6*(c+d*.28f-.21f));
                h=.17f*w+.13f*litter+.09f*c+grit-.045f*vein;
                hue+=.45f*litter-.3f*w;
                tint=.27f*b+.57f*litter+.34f*z+.4f*d-.18f*vein;break;
            case 7:
                float blades=Noise((u+v)%1,v,189,62);
                h=.11f*c+.08f*blades+.07f*d+grit;
                hue+=.3f*w;
                tint=.45f*w+.35f*c+.48f*blades+.43f*d+.34f*s;break;
            case 8:
                h=.14f*ripple+.06f*ripple*ripple+.10f*b+.44f*grit;
                tint=.11f*ripple+.09f*b+.12f*d+.38f*s;break;
            case 9:
                h=.095f*b+.045f*c+.055f*pebble+.55f*grit;
                tint=.12f*b+.22f*d+.44f*s-.16f*pebble;break;
            case 10:
                h=.12f*w+.09f*b+.06f*c+.43f*grit;
                tint=.10f*b+.09f*w+.07f*c+.13f*s;break;
            case 11:
                h=.17f*w-.23f*f-.044f*vein+.026f*c+.24f*grit;
                tint=.3f*w+.17f*c-.48f*f+.28f*vein;
                wet=.38f-w*.4f;break;
            case 12:
                h=.23f*a.stone+.11f*pebble+.07f*c+grit;
                tint=.63f*z+.45f*a.stone-.36f*vein+.26f*c;break;
            case 13:
                h=.07f*w+.08f*z-.16f*vein-.12f*f+.6f*grit;
                tint=.24f*z-.38f*vein-.35f*f+.27f*d;break;
            case 14:
                h=.075f*b+.04f*ripple+.055f*c+.72f*grit;
                tint=.36f*b+.23f*c+.55f*d+.52f*s;break;
            default:
                h=.17f*z+.15f*c-.22f*vein+.13f*pebble+.13f*b+grit;
                tint=.54f*z+.38f*c-.47f*vein+.23f*d;break;
        }
    }

    static byte Byte(float x)=>(byte)(255*Sat(x)+.5f);
    static void Bake(int id,float[] param,Grain[] bed,Color32[] pigment,Color32[] structure)
    {
        float[] heights=new float[N*N];
        Parallel.For(0,N,y=>{
            for(int x=0;x<N;x++)
            {
                float h=0,t=0,c=0,w=0;
                for(int b=0;b<Ratio;b++)
                for(int a=0;a<Ratio;a++)
                {
                    int i=(x*Ratio+a+id*173)&(S-1),j=(y*Ratio+b+id*311)&(S-1);
                    Material(id,(i+.5f)/S,(j+.5f)/S,bed[j*S+i],out var z,out var tone,out var hue,out var wet);
                    h+=z;t+=tone;c+=hue;w+=wet;
                }
                const float f=1f/(Ratio*Ratio);
                int p=y*N+x;
                heights[p]=.5f+h*f;
                float value=Math.Max(.15f,1+t*f);
                pigment[p]=new Color32(Byte(param[0]*value*(1+c*f)),Byte(param[1]*value),
                    Byte(param[2]*value*(1-c*f)),Byte(param[3]+(.16f*t-.28f*w)*f));
            }
        });
        float Height(int x,int y)=>heights[(y&(N-1))*N+(x&(N-1))];
        Parallel.For(0,N,y=>{
            for(int x=0;x<N;x++)
            {
                float u=Height(x-1,y),v=Height(x+1,y),a=Height(x,y-1),b=Height(x,y+1);
                var normal=new Vector3((u-v)*param[4],(a-b)*param[4],1).normalized;
                float h=Height(x,y);
                float cavity=Sat(((u+v+a+b)*.25f-h)*3.1f);
                structure[y*N+x]=new Color32(Byte(.5f+.5f*normal.x),Byte(.5f+.5f*normal.y),Byte(h),Byte(1-cavity*.86f));
            }
        });
    }

    static Texture2DArray Bank(string label)=>new(N,N,SurfaceLibrary.Count,TextureFormat.BC7,true,true)
        {name=label,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4};

    static void Store(Texture2DArray target,int slice,Color32[] pixels)
    {
        var scratch=new Texture2D(N,N,TextureFormat.RGBA32,true,true);
        try
        {
            scratch.SetPixels32(pixels);
            scratch.Apply(true);
            EditorUtility.CompressTexture(scratch,TextureFormat.BC7,TextureCompressionQuality.Fast);
            for(int mip=0;mip<scratch.mipmapCount;mip++)
                target.SetPixelData(scratch.GetPixelData<byte>(mip),mip,slice);
        }
        finally{DestroyImmediate(scratch);}
    }

    public override void OnImportAsset(AssetImportContext context)
    {
        string[] lines=File.ReadAllLines(context.assetPath).Where(x=>x.Length>0 && x[0]!='#').ToArray();
        if(lines.Length!=SurfaceLibrary.Count) throw new InvalidDataException("Expected 16 surface recipes");
        var library=ScriptableObject.CreateInstance<SurfaceLibrary>();
        library.names=new string[lines.Length];
        library.pigment=Bank("Elyria Albedo + Roughness");
        library.structure=Bank("Elyria Normal XY + Height + AO");
        var bed=Bed();
        var colour=new Color32[N*N];var relief=new Color32[N*N];
        for(int i=0;i<lines.Length;i++)
        {
            var fields=lines[i].Split(' ');
            library.names[i]=fields[0];
            float[] param=fields.Skip(1).Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
            Bake(i,param,bed,colour,relief);
            Store(library.pigment,i,colour);
            Store(library.structure,i,relief);
        }
        library.pigment.Apply(false,true);
        library.structure.Apply(false,true);
        context.AddObjectToAsset("surface",library);
        context.AddObjectToAsset("pigment",library.pigment);
        context.AddObjectToAsset("structure",library.structure);
        context.SetMainObject(library);
    }
}
