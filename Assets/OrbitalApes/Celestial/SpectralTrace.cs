using System;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // One trace per *actual* exposure. Units throughout are W m^-2 sr^-1 um^-1.
    // These are estimates for the visible part of a reference sphere with a grey
    // Lambert surface. They cannot identify minerals or absorption lines.
    [Serializable]
    public sealed class SpectralTrace
    {
        public const int Bins=65,MaxSamples=512;
        public const double First=.28,Last=28,Seconds=.04,Throughput=.14;
        public const int Joules=620;
        public const double H=6.62607015e-34,C=299792458d,Kb=1.380649e-23;
        public const double Sigma=5.670374419e-8;
        public const double ReadNoise=6,Calibration=.025;
        const double Limit=3;
        public int version=1,adapter,samples,pixels;
        public string subject;
        public double steradians;
        public bool star;
        public double[] scatter,emission,ratio;

        public static double Wavelength(int i)=>First*math.pow(Last/First,i/(double)(Bins-1));
        public static double Width(int i)
        {
            double q=math.pow(Last/First,.5/(Bins-1));
            return Wavelength(i)*(q-1/q);
        }
        public static int Channel(double microns)=>(int)math.round(
            math.saturate(math.log(microns/First)/math.log(Last/First))*(Bins-1));
        public static double Planck(double microns,double kelvin)
        {
            if(!(kelvin>0 && microns>0))return 0;
            double m=microns*1e-6;
            double exponent=H*C/(m*Kb*kelvin);
            if(exponent>=700)return 0;
            return 2*H*C*C*1e-6/(math.pow(m,5)*(math.exp(exponent)-1));
        }
        public static double Equilibrium(double flux,double bond)=>
            math.pow((1-bond)*flux/(4*Sigma),.25);

        public double Total(int i)=>scatter[i]+emission[i];
        public bool Detected(int i)=>ratio[i]>=Limit;
        public enum Contrast { Missing, Unresolved, Brighter, Fainter }

        // Treat calibration errors as independent between visits. A measured
        // difference smaller than twice the combined error is inconclusive.
        public Contrast Compare(SpectralTrace reference,int i,out double factor)
        {
            factor=0;
            if(reference==null || (uint)i>=Bins || !Detected(i) || !reference.Detected(i))
                return Contrast.Missing;
            double a=Total(i),b=reference.Total(i);
            if(!(a>0 && b>0))return Contrast.Missing;
            double error=math.sqrt(math.square(a/ratio[i])+math.square(b/reference.ratio[i]));
            if(math.abs(a-b)<=2*error)return Contrast.Unresolved;
            factor=math.max(a,b)/math.min(a,b);
            return a>b?Contrast.Brighter:Contrast.Fainter;
        }
        public int Detections
        {
            get
            {
                int n=0;
                for(int i=0;i<Bins;i++)if(Detected(i))n++;
                return n;
            }
        }
        public int Maximum
        {
            get
            {
                int peak=-1;
                for(int i=0;i<Bins;i++)
                    if(Detected(i) && (peak<0 || Total(i)>Total(peak)))peak=i;
                return peak;
            }
        }

        // Colour temperature from two measured channels, not a stored catalogue
        // temperature. Do not fit the Wien tail below sensitivity or through
        // substantial contamination by reflected sunlight.
        public int ShortBand=>Channel(star?.57:12);
        public int LongBand=>Channel(star?1.18:22);
        public bool ColourTemperature(out double k)
        {
            k=0;
            int a=ShortBand,b=LongBand;
            if(ratio[a]<8 || ratio[b]<8 || scatter[a]>.03*Total(a) || scatter[b]>.03*Total(b))return false;
            double l=Wavelength(a),r=Wavelength(b),observed=Total(a)/Total(b);
            double At(double t)=>Planck(l,t)/Planck(r,t);
            double lo=star?800:10,hi=star?20000:3000;
            if(!(observed>=At(lo) && observed<=At(hi)))return false;
            for(int i=0;i<42;i++)
            {
                double m=(lo+hi)*.5;
                if(At(m)>observed)hi=m;else lo=m;
            }
            k=(lo+hi)*.5;
            return true;
        }

        internal static SpectralTrace Observe(in LensPose pose,OpticalTrain lens,int stop,ImageSubject image,
            int index,int adapter,int2[] sample)
        {
            var frame=pose.Frame;
            var target=frame[index];
            if(index!=0 && !target.Body.BondAlbedo.HasValue)return null;
            double bond=target.Body.BondAlbedo??0;
            var relative=pose.To(index);
            double r=target.Body.Radius;
            double pitch=lens.Sensor/(lens.Width*lens.Focal(stop));
            int n=0;
            double weight=0,reflection=0;
            for(int j=0;j<math.min(sample.Length,image.pixels);j++)
            {
                double x=(sample[j].x+.5-lens.Width*.5)*pitch;
                double y=(sample[j].y+.5-lens.Height*.5)*pitch;
                var ray=pose.Ray(x,y);
                double t=math.dot(ray,relative);
                if(t<=0)continue;
                double3 miss=t*ray-relative;
                double chord2=r*r-math.lengthsq(miss);
                if(chord2<=0 || t<=math.sqrt(chord2))continue;
                double w=math.pow(1+x*x+y*y,-1.5);
                n++;weight+=w;
                if(index==0)continue;
                var normal=(miss-ray*math.sqrt(chord2))/r;
                var light=new StellarLight(frame,target.Position+normal*r,index);
                double mu=math.max(0,math.dot(normal,light.Direction));
                reflection+=w*mu*light.DirectFlux;
            }
            if(n<8)return null;
            var trace=new SpectralTrace{subject=image.id,adapter=adapter,samples=n,pixels=image.pixels,star=index==0,
                steradians=pitch*pitch*image.pixels*weight/math.min(sample.Length,image.pixels),
                scatter=new double[Bins],emission=new double[Bins],ratio=new double[Bins]};
            double source=frame.System.StarTemperature;
            double flux=index==0?0:frame.System.LuminosityWatts/(4*Math.PI*math.distancesq(target.Position,frame[0].Position));
            double temp=index==0?source:Equilibrium(flux,bond);
            double factor=reflection/weight*bond/(Sigma*math.pow(source,4));
            for(int i=0;i<Bins;i++)
            {
                double um=Wavelength(i);
                trace.scatter[i]=factor*Planck(um,source);
                trace.emission[i]=Planck(um,temp);
                trace.ratio[i]=trace.Sensitivity(i,lens);
            }
            return trace;
        }

        // Projected solid angle is measured from the identity raster, including
        // any occulting foreground. Signal and noise are expectations. Optical
        // attenuation is idealised in the high-count regime.
        double Sensitivity(int i,OpticalTrain lens)
        {
            double pupil=Math.PI*math.square(lens.Aperture*.0005);
            double energy=Total(i)*Width(i)*pupil*steradians*Seconds*Throughput;
            double charge=energy*Wavelength(i)*1e-6/(H*C);
            return charge/math.sqrt(charge+ReadNoise*ReadNoise*pixels+math.square(Calibration*charge));
        }

        public bool Valid(ImageSubject body,OpticalTrain lens,int stop)
        {
            if(version!=1 || adapter<=0 || body==null || subject!=body.id || pixels!=body.pixels ||
                samples<8 || samples>MaxSamples || samples>pixels || !(steradians>0 && steradians<=1) ||
                scatter?.Length!=Bins || emission?.Length!=Bins || ratio?.Length!=Bins ||
                !Supports(lens.Kind) || (uint)stop>OpticalTrain.Stops)return false;
            double pitch=lens.Sensor/(lens.Width*lens.Focal(stop));
            // Even the corner rays on the widest compatible optics lose
            // under 0.1% to projection. Reject a fabricated solid angle.
            double reference=math.square(pitch)*pixels*samples/math.min(MaxSamples,pixels);
            if(steradians>reference*1.000001 || steradians<reference*.999)return false;
            for(int i=0;i<Bins;i++)
                if(!(scatter[i]>=0 && emission[i]>=0 && Total(i)<1e11 && ratio[i]>=0 &&
                    math.abs(Sensitivity(i,lens)-ratio[i])<1e-5) || star && scatter[i]!=0)return false;
            return true;
        }
        public static bool Supports(K kind)=>kind is K.Reflector or K.Observatory;
    }
}
