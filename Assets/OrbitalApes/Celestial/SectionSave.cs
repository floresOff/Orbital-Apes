using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using OrbitalApes.Coordinates;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // One self-contained field in an existing flight slot. Exact doubles survive
    // JSON round trips. Validate everything before changing the current fleet.
    public sealed partial class ProbeFlight
    {
        const int SectionFormat=0x4F410702;
        static FormatException BadSection()=>new("Повреждён журнал отделённых ступеней");
        static void Put(BinaryWriter writer,double3 a)
        {writer.Write(a.x);writer.Write(a.y);writer.Write(a.z);}
        static void Put(BinaryWriter writer,SimulationInstant time)
        {writer.Write(time.Seconds);writer.Write(time.Nanos);}
        static void Put(BinaryWriter writer,double3x3 basis)
        {Put(writer,basis.c0);Put(writer,basis.c1);Put(writer,basis.c2);}
        static void Put(BinaryWriter writer,AirNode node)
        {
            Put(writer,node.Position);Put(writer,node.Velocity);Put(writer,node.Axes);Put(writer,node.Spin);
            writer.Write(node.Heat.Surface);writer.Write(node.Heat.Core);writer.Write(node.Heat.Absorbed);
        }
        static void Put(BinaryWriter writer,SectionContact hit)
        {
            writer.Write((byte)hit.Target);
            if(hit.Target==ContactTarget.None)return;
            Put(writer,hit.Time);Put(writer,hit.Position);Put(writer,hit.Normal);
            writer.Write(hit.Speed);writer.Write(hit.Energy);writer.Write(hit.Fuel);
        }
        static double Number(BinaryReader r,double max=1e20)
        {
            double value=r.ReadDouble();
            if(!(math.abs(value)<max))throw BadSection();
            return value;
        }
        static double3 Vector(BinaryReader r)=>new(Number(r),Number(r),Number(r));
        static double3x3 Basis(BinaryReader r)
        {
            var axes=new double3x3(Vector(r),Vector(r),Vector(r));
            _=new ReferenceFrame(default,axes);
            return axes;
        }
        static SimulationInstant When(BinaryReader r)=>new(r.ReadInt64(),r.ReadInt32());
        static AirNode Flying(BinaryReader r)
        {
            var p=Vector(r);var v=Vector(r);var a=Basis(r);var spin=Vector(r);
            double t=Number(r,1e5),c=Number(r,1e5),q=Number(r,1e30);
            if(t<0 || c<0 || q<0 || math.length(p)<1 || math.length(v)>1e8 || math.length(spin)>1e6)
                throw BadSection();
            return new AirNode(p,v,a,spin,new ThermalState(t,c,q));
        }
        SectionContact ReadStrike(BinaryReader r)
        {
            var kind=(ContactTarget)r.ReadByte();
            if(kind==ContactTarget.None)return default;
            var t=When(r);
            var position=Vector(r);
            var normal=Vector(r);
            double speed=Number(r),energy=Number(r,1e30),fuel=Number(r);
            if(kind>ContactTarget.Thermal || t.Total>State.Instant.Total || t.Total<Launch.Instant.Total ||
               speed<0 || fuel<0 || energy<0 || !(math.abs(1-math.lengthsq(normal))<1e-5))throw BadSection();
            return new SectionContact(kind,t,position,normal,speed,speed>0?2*energy/(speed*speed):0,fuel);
        }

        public string SaveSections()
        {
            if(debris.Count==0 && VehicleStrike.Target==ContactTarget.None)return null;
            using var stream=new MemoryStream();
            using var writer=new BinaryWriter(stream);
            writer.Write(SectionFormat);
            writer.Write(CollisionDamage);
            Put(writer,VehicleStrike);
            writer.Write(debris.Count);
            foreach(var part in debris)
            {
                writer.Write(part.SourceStage);
                writer.Write(part.Fragment);writer.Write(part.Cleared);
                writer.Write((byte)part.Phase);
                writer.Write(part.Parts.Count);
                for(int i=0;i<part.Parts.Count;i++){writer.Write(part.Parts[i].id);writer.Write(part.Inventory[i]);}
                Put(writer,part.Released);Put(writer,part.Instant);Put(writer,part.State);
                Put(writer,part.Strike);Put(writer,part.Breakup);
                if(part.Phase!=SectionState.Free){Put(writer,part.Rest);Put(writer,part.RestAxes);}
                if(part.Phase==SectionState.Afloat)Put(writer,part.WaterRunout);
                writer.Write(part.CoastArc.HasValue);
                if(part.CoastArc.HasValue){Put(writer,part.CoastArc.Value.Epoch);Put(writer,part.VacuumOrigin);}
            }
            writer.Flush();
            using var hash=SHA256.Create();
            writer.Write(hash.ComputeHash(stream.GetBuffer(),0,checked((int)stream.Length)));
            return Convert.ToBase64String(stream.GetBuffer(),0,checked((int)stream.Length));
        }

        public void RestoreSections(string field)
        {
            // Earlier saves contained no loose state. Do not invent missing pieces.
            if(string.IsNullOrEmpty(field))return;
            if(Vehicle==null || field.Length>8*1024*1024)throw BadSection();
            var bytes=Convert.FromBase64String(field);
            int size=bytes.Length-32;
            if(size<17)throw BadSection();
            using var hash=SHA256.Create();
            var expected=hash.ComputeHash(bytes,0,size);
            for(int i=0;i<32;i++)if(expected[i]!=bytes[i+size])throw BadSection();
            using var stream=new MemoryStream(bytes,0,size,false);
            using var reader=new BinaryReader(stream);
            try
            {
                if(reader.ReadInt32()!=SectionFormat)throw BadSection();
                double damage=Number(reader);
                var contact=ReadStrike(reader);
                if(damage<0 || damage>1 || damage>0 && contact.Target==ContactTarget.None)throw BadSection();
                int count=reader.ReadInt32();
                var available=Vehicle.Stages[0].Installed.ToDictionary(p=>p.id);
                if(damage<1)
                    foreach(var p in Stack.Installed)
                        if(!Recovery.Detached || Stack.IsReturned(p))available.Remove(p.id);
                if(count<0 || count>available.Count || damage==1 && count==0)throw BadSection();
                var blocks=new List<LooseSection>(count);
                for(int i=0;i<count;i++)
                {
                    int stage=reader.ReadInt32();
                    bool fragment=reader.ReadBoolean(),clear=reader.ReadBoolean();
                    var phase=(SectionState)reader.ReadByte();
                    int n=reader.ReadInt32();
                    if(phase>SectionState.Afloat || (uint)stage>(uint)StageIndex || n<1 ||
                       n>available.Count || fragment && n!=1)throw BadSection();
                    var parts=new List<VehiclePart>(n);
                    var fuel=new double[n];
                    for(int j=0;j<n;j++)
                    {
                        int id=reader.ReadInt32();
                        if(!available.TryGetValue(id,out var part))throw BadSection();
                        available.Remove(id);
                        parts.Add(part);fuel[j]=Number(reader);
                    }
                    var born=When(reader);var date=When(reader);
                    if(born.Total<Launch.Instant.Total || born.Total>date.Total || date.Total>State.Instant.Total)
                        throw BadSection();
                    if(parts.Any(p=>!Vehicle.Stages[stage].Installed.Contains(p)))throw BadSection();
                    var unit=new LooseSection(stage,born,parts,fuel,Vehicle.Stages[stage].Installed,fragment)
                    {
                        Instant=date,State=Flying(reader),Phase=phase,Cleared=clear,
                        Strike=ReadStrike(reader),Breakup=ReadStrike(reader)
                    };
                    if(phase!=SectionState.Free)
                    {
                        unit.Rest=Vector(reader);
                        unit.RestAxes=Basis(reader);
                        if(math.abs(math.length(unit.Rest)-primary.Radius)>30000+unit.Extent ||
                           unit.Strike.Time.Total>date.Total || unit.Strike.Time.Total<born.Total)throw BadSection();
                        if(phase==SectionState.Afloat)
                        {
                            unit.WaterRunout=Vector(reader);
                            if(unit.Strike.Target!=ContactTarget.Sea || math.length(unit.WaterRunout)>12.00001 ||
                               math.abs(math.dot(math.normalize(unit.Rest),unit.WaterRunout))>1e-5)throw BadSection();
                        }
                        else if(unit.Strike.Target!=ContactTarget.Rock)throw BadSection();
                        var expectedState=unit.State;
                        unit.RestAt(primary,date);
                        if(math.distance(unit.State.Position,expectedState.Position)>.001 ||
                           math.distance(unit.State.Velocity,expectedState.Velocity)>1e-5 ||
                           math.distance(unit.State.Axes.c2,expectedState.Axes.c2)>1e-6)throw BadSection();
                    }
                    if(reader.ReadBoolean())
                    {
                        var start=When(reader);
                        if(phase!=SectionState.Free || start.Total<born.Total || start.Total>date.Total)
                            throw BadSection();
                        unit.VacuumOrigin=Flying(reader);
                        var origin=new UniversalArc(unit.VacuumOrigin.Motion,primary.Mu,start);
                        if(!origin.TryAt(date,out var test) || math.distance(test.Position,unit.State.Position)>.001 ||
                           math.distance(test.Velocity,unit.State.Velocity)>1e-5)throw BadSection();
                        unit.CoastArc=origin;
                    }
                    blocks.Add(unit);
                }
                if(stream.Position!=size)throw BadSection();
                debris.Clear();debris.AddRange(blocks);
                DebrisRevision++;
                VehicleStrike=contact;
                CollisionDamage=damage;
            }
            catch(EndOfStreamException){throw BadSection();}
        }
    }
}
