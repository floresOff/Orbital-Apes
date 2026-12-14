using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.Rendering;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        public string SaveWeather()=>WeatherState.Save(Clock,WeatherSeed,Catalogue.Revision,"elyria");
        public void LoadWeather(string data)
        {
            WeatherSeed=WeatherState.Restore(Clock,data,Catalogue.Revision,"elyria");
            Atmosphere?.Invalidate();
        }
    }

    public sealed partial class AtmosphereRenderer
    {
        Texture2D climate;
        RenderTexture noise;

        // Bilinear sampling must operate on decoded altitude and wetness,
        // never the packed bytes of the classification atlas.
        void Climate(Texture2D atlas)
        {
            if(climate) return;
            const int width=1024, height=512;
            var data=atlas.GetRawTextureData<Color32>();
            var pixels=new Color32[width*height];
            for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)
            {
                int land=0,dry=0,total=0;
                for(int j=0;j<4;j++)
                {
                    var v=data[(4*y+(j>>1)*2)*4096+(4*x+(j&1)*2)];
                    int region=v.g>>4;
                    if(region>0 && region<7) land++;
                    if((v.r>>4) is 4 or 5) dry++;
                    total+=Mathf.Max(0,v.b+v.a*256-32768);
                }
                pixels[y*width+x]=new Color32((byte)(land*63),(byte)(dry*63),(byte)(total/512),255);
            }
            climate=new Texture2D(width,height,TextureFormat.RGBA32,false,true)
                {name="Elyria climate",wrapModeU=TextureWrapMode.Repeat,wrapModeV=TextureWrapMode.Clamp};
            climate.SetPixels32(pixels);
            climate.Apply(false,true);
            mat.SetTexture("_Climate",climate);
        }
        Vector3 lastEye,lastForward,lastRight,lastUp,lastWind,lastSun;
        int previousSeed,previousQuality,previousFocus,frameNumber;
        bool previousNear;
        SimulationInstant previousTime;

        void CreateNoise()
        {
            noise=new RenderTexture(128,128,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear)
            {
                name="Periodic cloud cells",enableRandomWrite=true,useMipMap=true,autoGenerateMips=false,
                dimension=TextureDimension.Tex3D,volumeDepth=128,wrapMode=TextureWrapMode.Repeat,
                filterMode=FilterMode.Trilinear
            };
            noise.Create();
            var build=Resources.Load<ComputeShader>("CloudNoise");
            int kernel=build.FindKernel("Build");
            build.SetTexture(kernel,"_Noise",noise);
            build.Dispatch(kernel,32,32,32);
            noise.GenerateMips();
            mat.SetTexture("_Noise",noise);
        }

        ulong previousSeek;
        void PrepareWeather(AurelisView view,Vector3 eye,Vector3 right,Vector3 up,Vector3 forward,Vector3 star,int q)
        {
            if(!noise && (layers&WeatherLayers.Clouds)!=0) CreateNoise();
            var time=view.Snapshot.Instant;
            var state=new WeatherState(time,view.WeatherSeed);
            Vector3 wind=Vec(state.Low);
            double dt=(double)(time.Total-previousTime.Total);
            bool cut=previousSeek!=view.FrameSeekVersion || previousSeed!=view.WeatherSeed || previousQuality!=q || view.Selected!=previousFocus ||
                previousNear!=view.Near || dt<0 || dt>4 || view.FrameRateMultiplier<0 || view.FrameRateMultiplier>100 ||
                Vector3.Dot(lastForward,forward)<.99f || Vector3.Dot(lastSun,star)<.99995f ||
                (lastEye-eye).sqrMagnitude>36 || Mathf.Abs(up.magnitude-lastUp.magnitude)>.01f;
            if(cut || (layers&WeatherLayers.History)==0) Invalidate();
            Accumulating=valid;
            mat.SetVector("_PrevEye",lastEye+wind-lastWind);
            mat.SetVector("_PrevU",lastRight/Mathf.Max(1e-6f,lastRight.sqrMagnitude));
            mat.SetVector("_PrevV",lastUp/Mathf.Max(1e-6f,lastUp.sqrMagnitude));
            mat.SetVector("_PrevZ",lastForward);
            mat.SetVector("_Low",V(wind,(float)state.Spiral));
            mat.SetVector("_High",V(Vec(state.High),(float)state.Front));
            mat.SetVector("_Storm",V(Vec(state.Storm),(float)state.Strength));
            mat.SetVector("_Seed",V(Vec(state.SeedOffset),profileId=="elyria"?1:0));
            mat.SetVector("_Blend",new Vector4(Accumulating?(q==2?.85f:.76f):0,
                (frameNumber++&15)*.618034f,view.FrameRateMultiplier>=10000 || view.FrameRateMultiplier<=-10000?1:0,0));
            previousSeek=view.FrameSeekVersion;
            previousTime=time; previousNear=view.Near; previousFocus=view.Selected;
            previousQuality=q; previousSeed=view.WeatherSeed;
            lastEye=eye; lastWind=wind; lastSun=star;
            lastUp=up; lastForward=forward; lastRight=right;
        }
    }
}
