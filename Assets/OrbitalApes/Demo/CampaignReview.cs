#if OA_LAPTOP_PREVIEW && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    // Review only. A second process can reopen the exact campaign next to
    // its log. Neither pass reads, copies or replaces a user's programme.
    public sealed partial class AurelisView
    {
        static readonly bool RepeatCampaign=Array.IndexOf(Environment.GetCommandLineArgs(),"-resumeCareerBuild")>=0;
        static readonly bool AuditCampaign=RepeatCampaign || Array.IndexOf(Environment.GetCommandLineArgs(),"-checkCareerBuild")>=0;
        static readonly bool AuditCrew=Array.IndexOf(Environment.GetCommandLineArgs(),"-checkCrewBuild")>=0;
        static string CampaignLog=>System.IO.Path.GetDirectoryName(Application.consoleLogPath);
        static string CampaignRoot=>System.IO.Path.Combine(CampaignLog,"OA-CA-008-Test");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ReviewCampaign()
        {
            if(!AuditCampaign)return;
            Application.runInBackground=true;
            Application.targetFrameRate=10;
            AudioListener.pause=true;
            QualitySettings.vSyncCount=0;
            Application.logMessageReceived+=(message,stack,kind)=>{
                if(kind is LogType.Exception or LogType.Error or LogType.Assert)Application.Quit(2);
            };
            var app=FindAnyObjectByType<AurelisView>();
            if(!app || AuditCrew || Directory.Exists(CampaignRoot)!=RepeatCampaign)
            {
                Debug.LogError("Need Aurelis and a dedicated launch folder for this review");
                return;
            }
            app.StartCoroutine(app.WindowsCareer());
        }

        static void VerifyRun(bool ok,string part)
        {
            if(!ok)throw new InvalidOperationException("OA-CA-008 "+part);
        }

        IEnumerator Visit(string title)
        {
            // Menus are rebuilt after transitions. Wait for a live control,
            // not a particular render or a detached last-frame button.
            for(int attempt=0;attempt<24;attempt++)
            {
                var button=FindObjectsByType<Button>().SingleOrDefault(b=>b.isActiveAndEnabled && b.IsInteractable() &&
                    (title=="Открыть с "?b.name.StartsWith(title,StringComparison.Ordinal):b.name==title));
                if(button!=null)
                {
                    button.onClick.Invoke();
                    if(title is "Заменить полёт" or "На стартовую А" or "Продолжить карьеру")Clock.SetRate(0);
                    for(int i=0;i<3;i++)yield return null;
                    yield break;
                }
                yield return null;
            }
            throw new InvalidOperationException("OA-CA-008 missing "+title+" in "+
                string.Join(", ",FindObjectsByType<Button>().Select(b=>b.name)));
        }

        IEnumerator CampaignShot(string name)
        {
            for(int n=0;n<5;n++)yield return null;
            yield return new WaitForEndOfFrame();
            var img=ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                var path=System.IO.Path.Combine(CampaignLog,"Player"+name+".jpg");
                using var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
                byte[] jpg=img.EncodeToJPG(94);
                output.Write(jpg,0,jpg.Length);
            }
            finally{Destroy(img);}
            Debug.Log($"OA-CA-008 {name} {Screen.width}x{Screen.height} cap={Application.targetFrameRate} quiet={QuietRendering} " +
                      $"balance={Career.Balance} launches={Career.Launches} parts={Career.Technology.Available} data={Research.Items.Count}");
        }

        IEnumerator TravelTo(Func<bool> done,int frames=800,bool realTimeStep=false)
        {
            while(!done() && frames-->0)
            {
                decimal pace=realTimeStep?.19m:Math.Min(10,Math.Max(1,ContactFlight.LaunchLimit))*.19m;
                Clock.Seek(SimulationInstant.FromSeconds(Snapshot.Instant.Total+pace));
                yield return null;
            }
            VerifyRun(done(),"timeout "+ContactFlight.Elapsed+" "+ContactFlight.Motor.Phase);
        }

        IEnumerator WindowsCareer()
        {
            yield return new WaitForSecondsRealtime(4);
            VerifyRun(AtMenu && QuietRendering && Application.targetFrameRate==10,"quiet menu");
            yield return Visit(RepeatCampaign?"Загрузить игру":"Новая программа");
            yield return Visit("Мои программы");
            yield return Visit("Программа 1");
            if(RepeatCampaign)
            {
                yield return Visit("Продолжить карьеру");
                yield return WindowsReload();
            }
            else
            {
                FindObjectsByType<InputField>().Single(t=>t.name=="Название программы").text="Северный ветер";
                yield return Visit("Открыть с ");
                yield return WindowsHopper();
                yield return WindowsSounding();
                yield return WindowsStation();
            }
            VerifyRun(CheckpointProgram(),"checkpoint");
            Debug.Log($"OA-CA-008 Windows {(RepeatCampaign?"resume":"campaign")} passed");
            Application.Quit();
        }

        IEnumerator WindowsHopper()
        {
            VerifyRun(AtCenter && Career.Balance==SpaceProgram.Seed && Career.Technology.Available==4,"seed");
            Clock.SetRate(0);
            yield return Visit("Собрать аппарат");
            CompleteTransition();
            yield return null;
            VerifyRun(Workbench.Drawing.parts.Count==0,"empty bay");
            yield return CampaignShot("Workshop");
            yield return Visit("Пример «Прыжок»");
            VerifyRun(Workbench.Drawing.parts.Count==4,"starter");
            yield return Visit("На стартовую А");
            Clock.SetRate(0);
            yield return Visit("Поручение пилоту");
            yield return CampaignShot("Launch");
            AutoLaunch();Clock.SetRate(0);
            yield return TravelTo(()=>ContactFlight.Wrecked || ContactFlight.Recovery.Success,580,true);
            VerifyRun(ContactFlight.Recovery.Success && Career.Current.work==Specialty.Pilot,"safe return");
            yield return CampaignShot("Sea");
            ReturnToPort();yield return null;
            yield return Visit("Бюджет");
            yield return Visit("Полёты");
            yield return CampaignShot("ReturnLog");
            yield return Visit("Готово");
        }

        IEnumerator NewExample(string name)
        {
            yield return Visit("Цех");CompleteTransition();yield return null;
            yield return Visit("FolderOpen");
            yield return Visit(name);
            yield return Visit("На стартовую А");
            yield return Visit("Заменить полёт");
            Clock.SetRate(0);yield return null;
            yield return Visit("Быстрый замер");
            yield return TravelTo(()=>Payload.Sent==2,90);
            AutoLaunch();Clock.SetRate(0);
        }

        IEnumerator WindowsSounding()
        {
            yield return NewExample("Стриж");
            double Height()=>math.length(ContactFlight.Working.Position)-math.length(ContactFlight.Stand);
            yield return TravelTo(()=>Height()>=5100,220);
            yield return Visit("Быстрый замер");
            yield return TravelTo(()=>Payload.Sent==4,90);
            yield return CampaignShot("Samples");
            yield return TravelTo(()=>Height()>42000 && ContactFlight.Loads.Dynamic<3500,350);
            yield return Visit(FindObjectsByType<Button>().Single(b=>b.name.EndsWith("    J")).name);
            double separation=ContactFlight.Elapsed;
            yield return TravelTo(()=>ContactFlight.Elapsed>separation+9,60,true);
            VerifyRun(!ContactFlight.Wrecked && Payload.Lost==0,"lost samples");
            ReturnToPort();yield return null;
            yield return Visit("Бюджет");
            yield return Visit("Наука");
            for(int i=0;i<4;i++)yield return Visit("Изучить показания");
            yield return Visit("Гипотезы");
            yield return CampaignShot("Clue");
            yield return Visit("Проверить гипотезу");
            yield return CampaignShot("Evidence");
            yield return Visit("Технологии");
            yield return CampaignShot("Tree");
            yield return Visit("X");
        }

        IEnumerator WindowsStation()
        {
            yield return NewExample("Маяк");
            yield return TravelTo(()=>ContactFlight.CanDrift || ContactFlight.Wrecked);
            VerifyRun(ContactFlight.CanDrift,"orbital carrier");
            yield return Visit(FindObjectsByType<Button>().Single(b=>b.name.EndsWith("    J")).name);
            double at=ContactFlight.Elapsed;
            yield return TravelTo(()=>ContactFlight.Elapsed>=at+9,60,true);
            VerifyRun(ContactFlight.IsSatellite && Career.Achieved("sat") && Career.ContractCount==0,"automation");
            yield return Visit("Быстрый замер");
            yield return CampaignShot("Satellite");
            VerifyRun(Career.Launches==3 && Payload.Records.Last().pending,"beacon checkpoint");
        }

        IEnumerator WindowsReload()
        {
            Clock.SetRate(0);
            VerifyRun(LaunchLab && ContactFlight.IsSatellite && Career.Launches==3 &&
                Career.Name=="Северный ветер" && Payload.Records.Last().pending && Research.Items.Count==6,"reload");
            long balance=Career.Balance;
            var arc=ContactFlight.CurrentOrbit;
            var target=SimulationInstant.FromSeconds(arc.Epoch.Total+(decimal)arc.Period);
            yield return CampaignShot("Restored");
            yield return Visit("Бортжурнал");
            yield return Visit("Полный виток");
            yield return CampaignShot("Plan");
            VerifyRun(Career.Balance==balance && Snapshot.Instant.Equals(arc.Epoch),"preview isolation");
            yield return Visit("До отметки");
            int remaining=180;
            while(!Clock.Paused && remaining-->0)yield return null;
            yield return CampaignShot("Orbit");
            double drift=math.distance(arc.Initial.Position,ContactFlight.Working.Position);
            Debug.Log($"OA-CA-008 one orbit dr={drift:F9}m balance delta={Career.Balance-balance}");
            VerifyRun(Clock.Paused && Snapshot.Instant.Equals(target) && Career.Achieved("lap") && drift<.001,"coast");
            yield return Visit("Бортжурнал");
            yield return Visit("Съёмка");
            yield return Visit("Сканировать");
            if(!Payload.Relay)yield return Visit("Автосвязь   выкл");
            yield return Visit("Один виток");
            remaining=625;
            bool mid=false;
            while(!Clock.Paused && remaining-->0)
            {
                if(!mid && Payload.Records.Count>30)
                {
                    mid=true;
                    yield return CampaignShot("Survey");
                }
                yield return null;
            }
            int sectors=Career.Fund.Coverage("elyria",ModuleKind.Gravimeter);
            VerifyRun(Clock.Paused && mid && sectors>5 && Clock.ResumeRate==1,"observation");
            yield return CampaignShot("FlightStrip");
            yield return Visit("Остановить съёмку");
            yield return Visit("Связь с Венцом");
            yield return CampaignShot("Link");
            Debug.Log($"OA-CA-008 sectors={sectors} records={Payload.Records.Count} sent={Payload.Sent} queued={Payload.Records.Count(p=>p.pending)}");
        }
    }
}
#endif
