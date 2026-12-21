using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.UI;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        readonly FlightTool crewTool=new();
        CabinFeed cabin;
        RawImage pilotScreen;

        static RawImage FeedImage(Transform parent,string title,RenderTexture source,float x,float y,float w,float h)
        {
            var image=OaControls.Node(parent,title,x,y,w,h).gameObject.AddComponent<RawImage>();
            image.texture=source;
            image.raycastTarget=false;
            return image;
        }

        void CockpitPortrait(RectTransform tile)
        {
            cabin??=new CabinFeed(lens,OnBoard.Portrait);
            pilotScreen=FeedImage(tile,"Портрет пилота",cabin.Image,62,10,112,101);
            var view=ui.Hit(tile,"Связь с пилотом",58,5,121,125,()=>ToggleTool(crewTool),
                liveHelp:()=>CrewName+"   ·   "+cabin?.Caption+"\nКамера и поручения экипажа");
            ToolIndicator(view.transform,crewTool);
        }

        void CrewDetails(FlightTool tool)
        {
            if(showDuties){DutyPanel(tool);return;}
            var panel=tool.Body;
            FeedImage(panel,"Бортовая камера",cabin.Image,12,53,332,297);
            ui.CaptionAt(panel,CallSign.ToUpperInvariant(),18,377,112,17,OaTheme.Text,700);
            var phase=ui.CaptionAt(panel,"",132,377,206,16,Success,600,TextAnchor.MiddleRight);
            var action=ui.CaptionAt(panel,"",18,406,320,16,Secondary,600);
            ui.Button(panel,"Поручения",15,428,158,47,CabinMode,false,"ClipboardCheck",duties.enabled!=0);
            var exit=ui.Button(panel,"Выход из люка",177,428,164,47,()=>LeaveCabin(),false,"LogOut");
            tool.Window.SetHeight(490);
            tool.Update=()=>{
                if(cabin==null)return;
                phase.text=cabin.Caption;
                action.text=cabin.Hint;
                exit.interactable=LockReason(ContactFlight)==null;
                tool.Window.Summary(CallSign+"   ·   "+cabin.Caption);
            };
        }

        void RefreshCrew()
        {
            if(cabin==null)return;
            if(!CanSeeFlightTools || !pilotScreen || !pilotScreen.isActiveAndEnabled || ContactFlight.Wrecked ||
                ContactFlight.Vehicle?.Crewed==false)
            {
                cabin.Suspend();
                return;
            }
            cabin.Refresh(ContactFlight,Clock.Paused,options.Reduced,crewTool.Window is {Folded:false});
        }
    }
}
