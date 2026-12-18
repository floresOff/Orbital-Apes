using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    [Serializable]
    public sealed class ImageSubject
    {
        public string id,name;
        public int pixels,x0,y0,x1,y1;
        public double distance,diameter,lit;
        public bool central,edge;
        public double Coverage(int width,int height)=>pixels/(double)(width*height);
        public int Span=>Math.Max(x1-x0,y1-y0)+1;
    }

    // Only the compact observation transcript travels with ordinary packet
    // metadata. The encoded frame is content-addressed in the archive's store.
    [Serializable]
    public sealed class PhotoPlate
    {
        public int version=1,part,stop,width,height,bytes;
        public double bearing,elevation,light,clipped;
        public bool footprint;
        public double latitude,longitude;
        public string digest;
        public string spectrum,spectrumDigest;
        [NonSerialized] SpectralTrace cachedTrace;
        [NonSerialized] string cachedSpectrum;
        public SpectralTrace Spectrum
        {
            get
            {
                if(string.IsNullOrEmpty(spectrum) || spectrum.Length>16384)return null;
                if(cachedSpectrum!=spectrum)
                {
                    cachedSpectrum=spectrum;
                    try{cachedTrace=JsonUtility.FromJson<SpectralTrace>(spectrum);}
                    catch(ArgumentException){cachedTrace=null;}
                }
                return cachedTrace;
            }
        }
        public ImageSubject[] bodies;
        public ImageSubject Main=>bodies?.Length>0?bodies[0]:null;
        public int Area=>footprint?SurveyGrid.Index(latitude,longitude):-1;
        public bool Includes(string id)
        {
            foreach(var b in bodies)if(b.id==id)return true;
            return false;
        }
        public string Topic=>Main==null?"image/sky":footprint?
            "image/ground/"+Main.id+"/"+Area:
            "image/disc/"+Main.id+"/"+Math.Min(3,(int)(4*Main.lit));

        // New information is paid once per observed surface cell or phase bin.
        // Another instrument can improve the same entry but not duplicate it.
        public int Credit
        {
            get
            {
                if(Main==null)return 0;
                // Keep the existing observation key: the added information
                // improves the best record for this region or phase only.
                int points=Spectrum is { } trace?2*math.min(8,trace.Detections/6):0;
                if(light<.008 || clipped>.995)return points;
                int detail=Main.pixels>=65536?4:Main.pixels>=4096?3:Main.pixels>=256?2:1;
                if(Main.edge && !footprint)detail=Math.Min(2,detail);
                return points+detail*(footprint?2:6);
            }
        }

        public bool Valid(ScienceReading r)
        {
            if((version!=1 && version!=2) || part<1 || !OpticalTrain.Fits(r.kind) || (uint)stop>OpticalTrain.Stops ||
                !PhotoStore.ValidDigest(digest) || bytes<=0 || bytes>PhotoStore.Maximum ||
                !(bearing>=0 && bearing<360 && Math.Abs(elevation)<=90 && light>=0 && light<=1 &&
                    clipped>=0 && clipped<=1 && Math.Abs(latitude)<=90 && Math.Abs(longitude)<=180) ||
                bodies==null || bodies.Length>128)return false;
            var lens=OpticalTrain.For(r.kind);
            if(width!=lens.Width || height!=lens.Height || Math.Abs(r.value-lens.PixelScale(stop))>1e-6 ||
                Math.Abs(r.aux-math.degrees(lens.WidthRad(stop)))>1e-6)return false;
            if(version==1)
            {
                if(!string.IsNullOrEmpty(spectrum) || !string.IsNullOrEmpty(spectrumDigest))return false;
            }
            else if(Spectrum==null || Spectrum.adapter==part || !Spectrum.Valid(Main,lens,stop) ||
                Spectrum.star!=(Main.id=="aurelis") || CelestialSystem.Hash(spectrum)!=spectrumDigest)return false;
            int left=width*height;
            for(int i=0;i<bodies.Length;i++)
            {
                var b=bodies[i];
                if(b==null || string.IsNullOrEmpty(b.id) || string.IsNullOrEmpty(b.name) ||
                    b.id.Length>64 || b.name.Length>96 || b.pixels<ExposureMeter.Threshold ||
                    b.x0<0 || b.x1<b.x0 || b.x1>=width || b.y0<0 || b.y1<b.y0 || b.y1>=height ||
                    b.pixels>(b.x1-b.x0+1)*(b.y1-b.y0+1) || b.pixels>left ||
                    !(b.distance>0 && b.distance<1e16 && b.diameter>0 && b.diameter<=180 &&
                      b.lit>=0 && b.lit<=1))return false;
                for(int j=0;j<i;j++)if(bodies[j].id==b.id)return false;
                left-=b.pixels;
            }
            return (r.target??"")== (Main?.id??"") && (r.targetName??"")== (Main?.name??"") &&
                Math.Abs(r.range-(Main?.distance??0))<.001 &&
                Math.Abs(r.third-100*(Main?.Coverage(width,height)??0))<1e-5 &&
                (!footprint || Main!=null && Main.central && r.body==Main.id);
        }
    }

    // The byte ID image comes from a second raster pass sharing actual scene
    // depth. Pointing at a catalogue target alone never records its identity.
    public sealed class ExposureMeter
    {
        internal const int Threshold=12;
        readonly ImageSubject[] counts;
        readonly int w,h;
        int samples,clipped,centre=-1;
        long intensity;
        // Deterministic reservoir of actual target pixels. No extra readback
        // or screen-size mask, and nothing collected for an ordinary exposure.
        readonly int2[][] directions;
        readonly OpticalTrain optics;
        public ExposureMeter(int count,OpticalTrain lens,bool spectrum=false)
        {
            optics=lens;
            w=lens.Width;h=lens.Height;
            if(spectrum)directions=new int2[count][];
            counts=new ImageSubject[count];
            for(int i=0;i<count;i++)counts[i]=new ImageSubject{x0=w,y0=h};
        }

        // Submit one pixel in bottom-left row order, including sky and obstructions.
        public void Add(int x,int y,int index,Color32 srgb)
        {
            samples++;
            intensity+=54*srgb.r+183*srgb.g+19*srgb.b;
            if(srgb.r>=253 && srgb.g>=253 && srgb.b>=253)clipped++;
            if((uint)index>=counts.Length)return;
            var b=counts[index];
            if(x==w/2 && y==h/2)centre=index;
            b.pixels++;
            if(directions!=null)
            {
                int slot=b.pixels-1;
                if(slot==0)directions[index]=new int2[SpectralTrace.MaxSamples];
                if(slot>=SpectralTrace.MaxSamples)
                {
                    // Algorithm R with a stateless, reproducible hash per ordinal.
                    uint word=math.hash(new uint2((uint)b.pixels,(uint)index+0xB3E5u));
                    word^=word>>16;word*=0x7feb352du;word^=word>>15;
                    slot=(int)(((ulong)word*(uint)b.pixels)>>32);
                }
                if(slot<SpectralTrace.MaxSamples)directions[index][slot]=new int2(x,y);
            }
            b.x0=Math.Min(x,b.x0);b.x1=Math.Max(x,b.x1);
            b.y0=Math.Min(y,b.y0);b.y1=Math.Max(y,b.y1);
        }

        public PhotoPlate Read(in LensPose pose,int part,int stop)
        {
            if(samples!=w*h || pose.Frame.System.Count!=counts.Length)throw new InvalidOperationException("Incomplete exposure");
            var detected=new List<ImageSubject>();
            var frame=new PhotoPlate{width=w,height=h,part=part,stop=stop,
                bearing=pose.Bearing,elevation=pose.Elevation,light=intensity/(256d*255*samples),clipped=clipped/(double)samples};
            for(int i=0;i<counts.Length;i++)
            {
                var b=counts[i];
                if(b.pixels<Threshold)continue;
                var state=pose.Frame[i];
                var vector=pose.To(i);
                b.id=state.Body.Id;
                b.name=state.Body.Name;
                b.distance=math.length(vector);
                b.diameter=math.degrees(2*math.asin(math.saturate(state.Body.Radius/b.distance)));
                b.lit=i==0?1:math.saturate(.5+.5*math.dot(math.normalize(-vector),
                    math.normalize(pose.Frame[0].Position-state.Position)));
                b.edge=b.x0==0 || b.y0==0 || b.x1==w-1 || b.y1==h-1;
                b.central=i==centre;
                detected.Add(b);
            }
            detected.Sort((a,b)=>a.central!=b.central?b.central.CompareTo(a.central):
                a.pixels!=b.pixels?b.pixels.CompareTo(a.pixels):string.CompareOrdinal(a.id,b.id));
            frame.bodies=detected.ToArray();
            if(centre==pose.Primary && frame.Main?.central==true)Intersect(frame,pose);
            return frame;
        }

        internal bool SampleSpectrum(in LensPose pose,PhotoPlate plate,int adapter)
        {
            if(directions==null || plate.Main==null)return false;
            int index=Array.IndexOf(counts,plate.Main);
            if(index<0 || directions[index]==null)return false;
            var trace=SpectralTrace.Observe(pose,optics,plate.stop,plate.Main,index,adapter,directions[index]);
            if(trace==null)return false;
            plate.version=2;
            plate.spectrum=JsonUtility.ToJson(trace);
            plate.spectrumDigest=CelestialSystem.Hash(plate.spectrum);
            return true;
        }

        // Reference-sphere intercept only; mountains cannot manufacture an
        // intersection above the limb or a surface credit through a foreground.
        static void Intersect(PhotoPlate frame,in LensPose pose)
        {
            var host=pose.Frame[pose.Primary];
            double t=-math.dot(pose.Position,pose.Forward);
            double c=math.lengthsq(pose.Position)-host.Body.Radius*host.Body.Radius;
            if(t<=0 || c<0 || t*t<c)return;
            var point=pose.Position+pose.Forward*(c/(t+math.sqrt(t*t-c)));
            var up=math.mul(math.transpose(host.Rotation.Axes),math.normalize(point));
            ScienceSite.Coordinates(up,out frame.latitude,out frame.longitude);
            frame.footprint=true;
        }
    }
}
