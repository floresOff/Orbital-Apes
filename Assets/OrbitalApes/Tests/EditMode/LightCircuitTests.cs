using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed partial class DeviceTests
    {
        VehiclePlan Circuit(out int work,out int flood,out int beacon,out int spot)
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);
            int rack=w.Add(K.Sampler,Mount.Top);
            w.Add(K.Chute,Mount.Top);
            w.Selected=rack;work=w.Add(K.WorkLamp,Mount.Side,1,0);
            w.Selected=rack;beacon=w.Add(K.Beacon,Mount.Side,1,180);
            w.Selected=cab;w.Add(K.Shield);w.Add(K.TankS);
            flood=w.Add(K.Floodlight,Mount.Side);
            w.Selected=w.Drawing.parts.Single(p=>p.kind==K.TankS).id;
            w.Add(K.MotorS);w.Add(K.Decoupler);
            int baseTank=w.Add(K.TankL);
            spot=w.Add(K.Searchlight,Mount.Side);
            w.Selected=baseTank;w.Add(K.MotorL);
            return VehiclePlan.Prepare(w.Drawing);
        }

        [Test] public void LightsAreRealPartsAndConsumeTheSharedSupplyOnlyOnce()
        {
            var stack=Circuit(out int work,out int flood,out int beacon,out int spot).Stages[0];
            var lamps=stack.Parts.Where(p=>p.Spec.Lamp).ToArray();
            Assert.AreEqual(4,lamps.Length);
            Assert.AreEqual(4,lamps.Select(p=>p.Spec.Code).Distinct().Count());
            Assert.True(lamps.All(p=>p.Spec.SkinMount && !p.Spec.Instrument && p.Spec.Size==PartSize.XS));
            var lab=new SciencePayload(new ResearchArchive(),Station,null,At(0),stack);
            Assert.AreEqual(4,lab.Lamps.Count);
            // The four reserves (50 Wh) share the K1 sampling rack's 8 Wh.
            Assert.AreEqual(58*3600,lab.Bus.Charge);
            Assert.True(lab.SetLights(LampMode.On));
            const int load=12+48+3+136;
            Assert.AreEqual(load,lab.LightingDemand);
            lab.Advance(At(2),stack,false,false,false);
            Assert.AreEqual(58*3600-load*2,lab.Bus.Charge,1e-6);
            Assert.AreEqual(load,lab.LightingLoad,1e-6);
            Assert.Zero(lab.DriveLoad);
            Assert.True(lab.SetLamp(spot,LampMode.Off,70,false));
            Assert.True(lab.SetLamp(flood,LampMode.On,15,true,LampTint.Blue));
            Assert.AreEqual(12+3+48*.32,lab.LightingWatts,1e-8);
            lab.Advance(At(4),stack,false,false,false);
            Assert.AreEqual(58*3600-load*2-2*(12+3+48*.32),lab.Bus.Charge,1e-6);
            Assert.AreEqual(.32,lab.LampOutput(flood),1e-8);
            Assert.AreEqual(1,lab.LampOutput(work));
            Assert.AreEqual(1,lab.LampOutput(beacon));
            Assert.Zero(lab.LampOutput(spot));
        }

        [Test] public void AimingTintAndPowerRoundTripAndInvalidSwitchesFailClosed()
        {
            var stack=Circuit(out _,out int flood,out int beacon,out _).Stages[0];
            SciencePayload Read(string save=null)=>new(new ResearchArchive(),Station,null,At(0),stack,saved:save);
            var lab=Read();
            Assert.False(lab.SetLamp(beacon,LampMode.On,30,false));
            Assert.False(lab.SetLamp(flood,(LampMode)4,15,true));
            Assert.False(lab.SetLamp(flood,LampMode.On,-2,true));
            Assert.False(lab.SetLamp(flood,LampMode.On,23,true,(LampTint)99));
            Assert.True(lab.SetLamp(flood,LampMode.On,27,true,LampTint.Violet));
            string save=lab.Save();
            var restored=Read(save).Lamp(flood);
            Assert.AreEqual(LampTint.Violet,restored.Tint);
            Assert.AreEqual(27,restored.Pitch);
            Assert.True(restored.Low);
            Assert.AreEqual(LampMode.On,restored.Mode);
            Assert.Throws<InvalidDataException>(()=>Read(Edit(save,"\"pitch\":27","\"pitch\":91")));
            Assert.Throws<InvalidDataException>(()=>Read(Edit(save,"\"tint\":8","\"tint\":114")));
            Assert.Throws<InvalidDataException>(()=>Read(Edit(save,"\"lamps\":[","\"lamps\":[{\"part\":"+flood+"},")));
            Assert.Zero(Lab().Lamps.Count);
        }

        [Test] public void ASeparatedLampCannotSpendCabinEnergyOrComeBackOnReload()
        {
            var stages=Circuit(out int work,out int flood,out int beacon,out int spot).Stages;
            var lab=new SciencePayload(new ResearchArchive(),Station,null,At(0),stages[0]);
            lab.SetLights(LampMode.On);
            lab.Advance(At(1),stages[1],false,false,false);
            Assert.Null(lab.Lamp(spot));
            Assert.False(lab.SetLamp(spot,LampMode.On,45,false));
            Assert.AreEqual(24*3600-63,lab.Bus.Charge,1e-6);
            lab.Advance(At(2),stages[1],true,false,false);
            Assert.Null(lab.Lamp(flood));
            Assert.AreEqual(15,lab.LightingWatts);
            Assert.AreEqual(12*3600*(1-63d/(24*3600))-15,lab.Bus.Charge,1e-6);
            var restored=new SciencePayload(new ResearchArchive(),Station,null,At(2),stages[1],true,false,lab.Save());
            Assert.AreEqual(2,restored.Lamps.Count);
            Assert.NotNull(restored.Lamp(work));
            Assert.NotNull(restored.Lamp(beacon));
            restored.Advance(At(4),stages[1],true,true,false);
            Assert.Zero(restored.LightingDemand);
            Assert.Zero(restored.Bus.Charge);
        }

        [Test] public void EmptyCellsAndPauseDoNotCreateLightOrEnergy()
        {
            var stage=Circuit(out int id,out _,out _,out _).Stages[0];
            var lab=new SciencePayload(new ResearchArchive(),Station,null,At(0),stage);
            lab.SetLights(LampMode.On);
            lab.Advance(At(0),stage,false,false,false);
            Assert.AreEqual(lab.Bus.Capacity,lab.Bus.Charge);
            lab.Advance(At(1300),stage,false,false,false);
            Assert.AreEqual(0,lab.Bus.Charge,1e-7);
            Assert.AreEqual(58*3600/1300d,lab.LightingLoad,1e-7);
            Assert.AreEqual(0,lab.LampOutput(id),1e-7);
            Assert.AreEqual(0,lab.LightingWatts,1e-7);
            lab.Advance(At(1350),stage,false,false,false);
            Assert.AreEqual(0,lab.LightingLoad,1e-7);
        }

        [Test] public void TwilightAndBeaconFollowTheCelestialClock()
        {
            var stage=Circuit(out _,out _,out int id,out _).Stages[0];
            var lab=new SciencePayload(new ResearchArchive(),Station,null,At(0),stage);
            Assert.True(lab.Lamp(id).Enabled(-4));
            Assert.False(lab.Lamp(id).Enabled(15));
            Assert.AreEqual(lab.Site.SolarElevation<1,lab.LightingDemand>0);
            var flash=LampSpec.For(K.Beacon);
            Assert.Greater(flash.PulseAt(0),flash.PulseAt(.25));
            Assert.AreEqual(flash.PulseAt(-.075),flash.PulseAt(.925),1e-6);
            Assert.AreEqual(flash.PulseAt(.102),flash.PulseAt(1e6+.102),1e-6);
            Assert.AreEqual(1,LampSpec.For(K.Floodlight).PulseAt(2.84));
        }
    }
}
