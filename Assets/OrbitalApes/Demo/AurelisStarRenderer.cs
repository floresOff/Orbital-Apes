using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace OrbitalApes.Demo
{
    public enum SpaceQuality { Performance, High, Ultra }

    // One observer, one star from the ephemeris. No simulation state in the effects.
    public sealed class AurelisStarRenderer : IDisposable
    {
        readonly Camera lens;
        readonly UniversalAdditionalCameraData data;
        readonly Volume volume;
        readonly VolumeProfile profile;
        readonly Bloom bloom;
        readonly Material photosphere, corona, optics;
        readonly Transform halo, ghosts;
        readonly Color tint;
        readonly double reference;
        double phase;
        float gain;
        public float RadiusPixels { get; private set; }
        public float Glare { get; private set; }
        public StellarLight Observer { get; private set; }
        public SpaceQuality Quality { get; private set; }
        public float Exposure => gain;
        public float SeaRoughness { get; set; }=.195f;

        public AurelisStarRenderer(Camera camera,CelestialSystem catalogue,Material disc,
            Transform halo,Transform ghosts,SpaceQuality quality)
        {
            lens=camera;
            photosphere=disc;
            this.halo=halo;
            this.ghosts=ghosts;
            corona=halo.GetComponent<MeshRenderer>().sharedMaterial;
            optics=ghosts.GetComponent<MeshRenderer>().sharedMaterial;
            tint=Mathf.CorrelatedColorTemperatureToRGB((float)catalogue.StarTemperature);
            double a=catalogue[catalogue.Index("elyria")].Orbit.A;
            reference=catalogue.LuminosityWatts/(4*Math.PI*a*a);
            data=camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing=true;
            lens.allowHDR=true;
            volume=halo.parent.gameObject.AddComponent<Volume>();
            profile=ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile=profile;
            volume.isGlobal=true;
            volume.priority=100;
            bloom=profile.Add<Bloom>();
            bloom.threshold.Override(1.02f);
            bloom.scatter.Override(.59f);
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var grading=profile.Add<ColorAdjustments>();
            grading.contrast.Override(5);
            grading.saturation.Override(4);
            Configure(quality);
        }

        public void Configure(SpaceQuality q)
        {
            Quality=q;
            bloom.active=q!=SpaceQuality.Performance;
            bloom.intensity.Override(q==SpaceQuality.Ultra?.22f:.15f);
            bloom.highQualityFiltering.Override(q==SpaceQuality.Ultra);
            data.antialiasing=q==SpaceQuality.Performance ? AntialiasingMode.FastApproximateAntialiasing :
                AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality=q==SpaceQuality.Ultra ? AntialiasingQuality.High : AntialiasingQuality.Medium;
        }

        public static float OpticalWeight(float pixels,float inFrame,double visible)
        {
            float far=Mathf.Lerp(.47f,1,Mathf.SmoothStep(0,1,Mathf.Clamp01(pixels/12)));
            float near=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(30,320,pixels));
            return inFrame*(float)visible*far*(.04f+.96f*near);
        }

        public void Update(CelestialSnapshot frame,double3 eye,Transform model,double rate,bool enabled)
        {
            Observer=new StellarLight(frame,eye);
            float sine=(float)Math.Sin(Observer.AngularRadius);
            float f=.5f/Mathf.Tan(lens.fieldOfView*Mathf.Deg2Rad*.5f);
            float px=lens.pixelHeight*f;
            RadiusPixels=px*sine/Mathf.Sqrt(Mathf.Max(1e-8f,1-sine*sine));
            float dt=Mathf.Min(.06f,Time.unscaledDeltaTime);
            // Observer-level adaptation preserves flux ratios for every object in the same frame.
            float target=Mathf.Clamp((float)Math.Pow(reference/Observer.Flux,.92),.045f,800);
            gain=gain==0 ? target : Mathf.Exp(Mathf.Lerp(Mathf.Log(gain),Mathf.Log(target),1-Mathf.Exp(-6*dt)));
            if (rate!=0) phase=(phase+Math.Sign(rate)*Math.Min(1.2,.19*Math.Sqrt(Math.Abs(rate)))*dt)%(2*Math.PI);
            var centre=model.localPosition;
            var ray=centre.normalized;
            float quality=(float)Quality;
            float edge=Mathf.Max(Mathf.Abs(ray.x)*2*f/lens.aspect,Mathf.Abs(ray.y)*2*f);
            float screen=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.06f,.19f,ray.z-edge));
            Glare=enabled ? OpticalWeight(RadiusPixels,screen,Observer.Visibility) : 0;
            float distance=model.localScale.x;
            var view=Quaternion.Inverse(model.localRotation)*(-centre/distance);
            photosphere.SetVector("_EyeOS",view);
            Color warm=tint*new Color(1,.39f,.185f);
            float radiance=Mathf.Lerp(9,2.05f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(10,260,RadiusPixels)));
            photosphere.SetVector("_StarColor",warm);
            photosphere.SetVector("_Plasma",new Vector4(RadiusPixels,(float)phase,quality,radiance));
            float z=Mathf.Clamp(centre.z,lens.nearClipPlane*1.1f,lens.farClipPlane*.99f);
            var source=new Vector4(ray.x,ray.y,ray.z,z);
            var disc=new Vector4(sine,RadiusPixels,quality,Glare);
            var tone=new Vector4(warm.r,warm.g,warm.b,(quality==0?.62f:1.55f)*(float)Observer.Visibility);
            halo.localPosition=ghosts.localPosition=Vector3.forward*(lens.nearClipPlane*2);
            bool emit=enabled && ray.z>0 && Observer.Visibility>0 && edge<ray.z+10*sine;
            if (halo.gameObject.activeSelf!=emit) halo.gameObject.SetActive(emit);
            if (ghosts.gameObject.activeSelf!=(Glare>0)) ghosts.gameObject.SetActive(Glare>0);
            if (emit)
            {
                corona.SetVector("_Centre",source);
                corona.SetVector("_Disc",disc);
                corona.SetVector("_Tone",tone);
                corona.SetMatrix("_StellarAxes",Matrix4x4.Rotate(Quaternion.Inverse(model.localRotation)));
            }
            if (Glare>0)
            {
                optics.SetVector("_Centre",source);
                optics.SetVector("_Disc",disc);
                optics.SetVector("_Tone",tone);
            }
        }

        public Vector4 Irradiance(StellarLight light,bool spatial=false)
        {
            float energy=(float)((spatial?light.Flux:light.DirectFlux)/reference)*gain;
            Color color=Color.Lerp(Color.white,tint,.62f);
            return new Vector4(color.r*energy,color.g*energy,color.b*energy,
                Mathf.Clamp(SeaRoughness+(1-(int)Quality)*.032f,.09f,.48f));
        }

        internal void InstrumentView(bool open)
        {
            // Lens-space flares are specific to the player's eye.
            halo.GetComponent<Renderer>().forceRenderingOff=open;
            ghosts.GetComponent<Renderer>().forceRenderingOff=open;
        }

        public void Dispose()
        {
            if (volume) volume.sharedProfile=null;
            foreach (var component in profile.components) if (component) Object.Destroy(component);
            Object.Destroy(profile);
            Object.Destroy(corona);
            Object.Destroy(optics);
        }
    }
}
