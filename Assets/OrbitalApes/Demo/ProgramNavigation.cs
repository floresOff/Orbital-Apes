using System;
using System.IO;
using OrbitalApes.Celestial;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        public SpaceProgram Career {get;private set;}
        string programTicket;
        double retryRefundAt;
        double reviewRetry;
        SpaceProgram.MissionSave missionSave;

        void CheckAchievements()
        {
            if(Career==null || Time.unscaledTimeAsDouble<reviewRetry)return;
            bool launched=Center!=null && LaunchLab && ContactFlight?.Vehicle!=null;
            missionSave??=CaptureCentre;
            int previous=launched?Career.Technology.Available:0;
            if(!Career.Review(launched?programTicket:null,launched?ContactFlight:null,
                launched && Outside,Snapshot.Instant.Seconds,missionSave,crewWork,fieldKit?.flight))
            {
                if(Career.Error!=null)reviewRetry=Time.unscaledTimeAsDouble+3;
                return;
            }
            int unlocked=launched?Career.Technology.Available-previous:0;
            if(Career.LastRecognition!=null || unlocked>0)
            {
                string message=Career.LastRecognition??"Новые разработки";
                if(unlocked>0)message+=$"    ·    Детали  +{unlocked}";
                if(launched && !AtCenter && !overlay)FlightMessage(message);
                else programMessage=message;
            }
            uiDirty=true;
        }

        bool CanReuse=>LaunchLab && ContactFlight.Recovery.Success && Center!=null &&
            Career.AwaitingReturn(programTicket);

        void CheckProgramReturn()
        {
            if(Career==null || !CanReuse || Time.unscaledTimeAsDouble<retryRefundAt)return;
            retryRefundAt=Time.unscaledTimeAsDouble+15;
            var prior=Career.Earned;
            var state=CaptureCentre(out var flight);
            if(Career.ReturnEquipment(programTicket,ContactFlight,state,flight))
                FlightMessage("Оборудование возвращено   +"+Coins(Career.Earned-prior));
            else FlightMessage(Career.Error??"Возврат ожидает проверки");
        }

        string CareerHome=>System.IO.Path.Combine(Application.persistentDataPath,"Careers");
#if UNITY_EDITOR
        public string ReviewProgramRoot {get;set;}
        string ProgramRoot=>ReviewProgramRoot??CareerHome;
#elif OA_LAPTOP_PREVIEW
        string ProgramRoot=>AuditCampaign?CampaignRoot:CareerHome;
#else
        string ProgramRoot=>CareerHome;
#endif
        string Scoped(string key)=>Career?.Scope(key)??key;
        string programMessage;
        int programSlot=-1;
        string programName;
        bool creating;
        StartFunding startFunding;
        bool HasFlightSave=>Career==null?PlayerPrefs.HasKey(FlightSlot):!string.IsNullOrEmpty(Career.Probe);
        string CentreRecord=>Career==null?PlayerPrefs.GetString(CenterKey):Career.Centre;

        public bool CheckpointProgram()
        {
            if(Career==null)return false;
            string centre=Career.Centre;
            string flight=Career.Probe;
            if(Center!=null && (!LabOpen || LaunchLab))
            {
                centre=CaptureCentre(out var mission);
                flight=mission;
            }
            else if(LabOpen)flight=CaptureFlight();
            bool written=CanReuse?Career.ReturnEquipment(programTicket,ContactFlight,centre,flight):Career.Save(centre,flight);
            programMessage=written?"Программа сохранена":Career.Error;
            saveMessage=programMessage;saveUntil=Time.unscaledTime+3;
            if(written)PlayerPrefs.Save();
            uiDirty=true;
            return written;
        }

        string CaptureCentre(out string mission)
        {
            RememberRoom();
            PortState.drawing=Workbench?.Drawing.Encode();
            PortState.craftName=draftName;
            PortState.time=Clock.Save(Catalogue.Revision);
            PortState.mission=mission=LaunchLab?CaptureFlight():null;
            try {return JsonUtility.ToJson(PortState);}
            finally {PortState.mission=null;}
        }

        static bool ProgramFileError(Exception e)=>e is ArgumentException or IOException or
            InvalidDataException or UnauthorizedAccessException or OverflowException or FormatException;

        void SelectProgram(SpaceProgram next)
        {
            EndTrial();StopRoute();CloseScience();
            loading?.Dispose();
            loading=null;
            Career=next;
            ResetTree();
            reviewRetry=retryRefundAt=0;
            ResetMissionDesk();
            construction=GroundService.Assembly;approvingWorks=false;
            prototype=Kit.Recorder;trialResult=null;trialLoad=1;trayPick=null;trayPage=0;tray=Tray.Inbox;
            research=next?.Fund.Archive;
            noteId=pendingRecord=studioId=null;
            writing=null;discoveryIndex=null;selectionFilter=default;
            globePick=-1;globeBody=null;
            Navigator=null;book=null;selectedMark=0;location="";
            currentDraft=new DraftHeader();replaceSlot=-1;
            clipboard=null;inBundle=null;overwriteBranch=-1;expeditionDesigns=false;
            flightTipsFolded=false;
            next?.ImportDesigns(ReadLocalDesign);
            savedRate=0;
            Clock.SetRate(0);
            Clock.Seek(default);
            Snapshot=CelestialEphemeris.EvaluateAll(Catalogue,Clock.Now);
            programSlot=-1;programMessage=null;
            void Unreadable()
            {
                // A failed resume is never an empty profile that autosaves over the original.
                EndTrial();
                Career=null;research=null;
                resumeSession=false;
                Approach(earth,false,false);
                programMessage="Запись несовместима. Она оставлена на диске.";
                uiDirty=true;
            }
            if(next!=null)
            {
                if(HasCenterSave)
                {
                    if(LoadCenter())return;
                    Unreadable();
                    return;
                }
                if(HasFlightSave)
                {
                    if(LoadFlight()){PlayWorld();return;}
                    Unreadable();
                    return;
                }
            }
            OpenCenter();
            if(Career!=null)CheckpointProgram();
        }

        void ChangeProgram()
        {
            try
            {
                if(Career!=null && !CheckpointProgram())return;
                SpaceProgram next=null;
                if(programSlot>0)
                {
                    next=creating?SpaceProgram.Create(ProgramRoot,programSlot,programName,Catalogue.Revision,startFunding):
                        SpaceProgram.Open(ProgramRoot,programSlot,Catalogue.Revision);
                    if(next==null || !next.Ready)throw new InvalidDataException("Archive");
                }
                SelectProgram(next);
            }
            catch(Exception e) when(ProgramFileError(e))
            {
                programMessage="Не удалось открыть программу. Проверь имя, версию и файлы.";
            }
            uiDirty=true;
        }

        void RestoreCheckpoint()
        {
            try
            {
                var saved=SpaceProgram.Open(ProgramRoot,Career.Slot,Catalogue.Revision);
                if(saved==null || !saved.Ready)throw new InvalidDataException("Career");
                SelectProgram(saved);
            }
            catch(Exception e) when(ProgramFileError(e))
            {
                programMessage="Не удалось загрузить сохранение. Проверь файлы.";
                uiDirty=true;
            }
        }

        bool CanPayForRollout()
        {
            if(Career==null)return true;
            var quote=new LaunchQuote(Drawing);
            if(Career.Technology.Missing(quote) is { } missing)
            {
                FocusTree(missing);
                return false;
            }
            if(Career.Missing(quote)!=Kit.None)
            {
                ProjectsFor(Career.Missing(quote));
                programMessage="Для этой доработки нужен стенд. Можно вернуть штатную деталь.";
                return false;
            }
            var services=Career.Needs(quote);
            if(services!=GroundService.None)
            {
                InspectWorks(services);
                programMessage=NeedsMessage(services,quote);
                return false;
            }
            if(Career.Ready && quote.Total<=Career.Balance)return true;
            RefreshDrawing(Career.Ready?
                $"Не хватает {quote.Total-Career.Balance:N0} БК. Открой смету.":"Проверь научный архив.");
            return false;
        }
    }
}
