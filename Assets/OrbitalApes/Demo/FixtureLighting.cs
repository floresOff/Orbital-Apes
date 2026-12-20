using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Demo
{
    internal sealed partial class VehicleAssets
    {
        readonly Dictionary<(K,int),Mesh> aimed=new();

        // The saddle never moves. The yoke, shells and reflectors are one
        // Blender mesh. UV0 U+20 marks the parts on the rotating axle.
        internal Mesh AimLamp(K kind,int pitch)
        {
            var mesh=MeshFor(kind);
            int angle=LampSpec.For(kind).Pitch-pitch;
            if(angle==0)return mesh;
            if(aimed.TryGetValue((kind,pitch),out var cached))return cached;
            var output=Object.Instantiate(mesh);
            output.name=mesh.name+"   ·   "+pitch+"°";
            var v=output.vertices;
            var n=output.normals;
            var t=output.tangents;
            var uv=output.uv;
            var turn=Quaternion.AngleAxis(angle,Vector3.forward);
            for(int i=0;i<v.Length;i++)
            {
                if(uv[i].x<10)continue;
                v[i]=turn*v[i];
                n[i]=turn*n[i];
                if(i>=t.Length)continue;
                var dir=turn*(Vector3)t[i];
                t[i]=new Vector4(dir.x,dir.y,dir.z,t[i].w);
            }
            output.vertices=v;
            output.normals=n;
            if(t.Length!=0)output.tangents=t;
            output.RecalculateBounds();
            return aimed[(kind,pitch)]=output;
        }
    }

    public sealed partial class AurelisView
    {
        int aimedVersion;

        // Only a change of axle angle warrants updating combined geometry.
        // Changes to tint, energy, pulse or switch state never rebuild a craft.
        void AimFixtures(ProbeFlight ship)
        {
            int version=Payload?.LightGeometryRevision??0;
            if(aimedVersion==version)return;
            aimedVersion=version;
            if(ship.Recovery.Detached)
            {
                if(!rig[0])return; // Built from the current settings when first visible.
                var filter=rig[0].GetComponent<MeshFilter>();
                Destroy(filter.sharedMesh);
                filter.sharedMesh=PodMesh(ship.Stack);
            }
            else displayedStage=-1; // PresentStages rebuilds at most once.
        }

        static Vector3 FixtureAxis(int pitch)=>Quaternion.AngleAxis(-pitch,Vector3.forward)*Vector3.right;

        partial void AppendFloodlights(Camera camera)
        {
            var lab=Payload;
            if(lab==null || lab.Broken || lab.Lamps.Count==0 || !PartRoot || !PartRoot.gameObject.activeInHierarchy)return;
            var root=PartRoot;
            var origin=PartOrigin;
            double seconds=(double)(Snapshot.Instant.Total%1m);
            for(int i=0;i<lab.Lamps.Count && lampCount<LampBudget;i++)
            {
                var lamp=lab.Lamps[i];
                float output=(float)lab.LampOutput(lamp.Part);
                if(output<=0)continue;
                var part=lab.Bus.Find(lamp.Part);
                var spec=LampSpec.For(part.kind);
                var axis=part.rotation*FixtureAxis(lamp.Pitch);
                float radius=part.Spec.Radius;
                float standOff=radius*(part.kind==K.Searchlight?.688f:.535f);
                var from=root.TransformPoint(part.position-origin+axis*standOff)-camera.transform.position;
                if(from.sqrMagnitude>4000000f)continue;
                EmitBeam(from,root.TransformDirection(axis),spec.Colour(lamp.Tint)*(output*spec.PulseAt(seconds)),spec.Reach,spec.Spread);
            }
        }

        static string TintCaption(LampTint tint)=>tint switch
        {
            LampTint.Warm=>"тёплый", LampTint.Neutral=>"белый", LampTint.Cool=>"холодный",
            LampTint.Amber=>"янтарный", LampTint.Red=>"красный", LampTint.Green=>"зелёный",
            LampTint.Blue=>"синий",LampTint.Violet=>"фиолетовый",_=>"штатный"
        };

        static string ModeCaption(LampMode mode)=>mode switch
        {
            LampMode.Automatic=>"авто",LampMode.On=>"включён",_=>"выключен"
        };

        void LightCard(PartCard card,VehiclePart p,SciencePayload lab)
        {
            var spec=LampSpec.For(p.kind);
            var lamp=lab.Lamp(p.id);
            if(lamp==null)return;
            void Set(LampMode? mode=null,int? pitch=null,bool? low=null,LampTint? tint=null)
                =>card.Order(lab.SetLamp(p.id,mode??lamp.Mode,pitch??lamp.Pitch,low??lamp.Low,tint));
            card.Reading("Режим",()=>ModeCaption(lamp.Mode));
            card.Reading("Состояние",()=>lab.LightStatus(p.id));
            card.Reading("Потребление",()=>$"{lab.LampOutput(p.id)*spec.Watts:N1} Вт");
            card.Reading("Луч",()=>$"{spec.Reach} м   ·   {spec.Spread*2}°");
            bool turnOff=lamp.Mode==LampMode.On || lamp.Mode==LampMode.Automatic && lamp.Enabled(lab.Site.SolarElevation);
            card.Button(turnOff?"Выключить":"Включить",()=>Set(turnOff?LampMode.Off:LampMode.On),true,"Light");
            if(lamp.Mode!=LampMode.Automatic)
                card.Button("Авто по сумеркам",()=>Set(LampMode.Automatic),false,"Light","Включение при высоте звезды меньше 1°");
            card.Button("Цвет   ·   "+TintCaption(lamp.Tint),
                ()=>Set(tint:(LampTint)(((int)lamp.Tint+1)%9)),false,"Light","Следующий оттенок");
            card.Button(lamp.Low?"Яркость   ·   32 %":"Яркость   ·   100 %",()=>Set(low:!lamp.Low),false,"Battery",
                "Переключить обычный и экономичный режим");
            if(!spec.Pulse)
            {
                card.Button("Наклон   ·   "+lamp.Pitch+"°",()=>Set(pitch:lamp.Pitch>=90?0:(lamp.Pitch/15+1)*15),
                    false,"Rotate3D","Шаг 15°. От борта при 0° до основания при 90°.");
                if(lamp.Pitch!=spec.Pitch)
                    card.Button("Штатный угол   ·   "+spec.Pitch+"°",()=>Set(pitch:spec.Pitch));
            }
        }

        void LightKey(RectTransform tools,SciencePayload lab)
        {
            if(lab.Lamps.Count==0)return;
            var key=FlightKey(tools,"Бортовой свет","Light",31,lab.Bus.HasWing?281:231,()=>{
                if(Payload!=lab || lab.Broken || lab.Lamps.Count==0)return;
                bool lit=lab.LightingDemand>0;
                lab.SetLights(lit?LampMode.Off:LampMode.On);
                FlightMessage(lit?"Свет выключен":lab.LightingWatts>0?"Свет включён":
                    lab.Bus.Charge<=0?"Нет заряда":"Фонари под обтекателем");
            },"Включить или выключить весь свет. Авто в окне батареи. Настройка фонаря по ПКМ.");
            var icon=key.transform.GetChild(0).GetComponent<UnityEngine.UI.Image>();
            onTelemetry+=()=>{
                key.interactable=lab.Lamps.Count!=0 && !lab.Broken;
                icon.color=lab.LightingWatts>0?OaTheme.Warning:lab.LightingDemand>0?OaTheme.Danger:OaTheme.Secondary;
            };
        }
    }
}
