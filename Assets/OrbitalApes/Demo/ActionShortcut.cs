using System;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.EventSystems;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    internal sealed class ActionShortcut : MonoBehaviour,IPointerClickHandler
    {
        internal Action Edit;
        public void OnPointerClick(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Right)Edit?.Invoke();
        }
    }

    public sealed partial class AurelisView
    {
        GroupEditor groupPanel;
        int lastSlot=1;
        const int RibbonWidth=474;

        void ActionStrip(ProbeFlight s)
        {
            if(s.Wrecked || flightActions==null)return;
            var bar=ui.Panel(page,Mathf.Max(708,(W-RibbonWidth)*.5f),H-161,RibbonWidth,60,Strip);
            bar.name="Быстрые команды 1–8";
            for(int i=1;i<=ActionDeck.Count;i++)
            {
                int n=i;
                int x=5+51*(i-1);
                var slot=flightActions.At(i);
                bool filled=slot?.orders.Count>0;
                string tip=filled?ActionName(slot)+"    ·    "+i+"    /    ПКМ для настройки":"Назначить группу "+i;
                var hit=ui.Hit(bar,"Группа "+i,x,6,48,48,()=>UseAction(n),filled?SecondaryButton:null,tip);
                hit.gameObject.AddComponent<ActionShortcut>().Edit=()=>EditActions(true,n);
                var icon=ui.Icon(hit.transform,filled?OrderIcon(slot.orders[0].code):"Plus",27,27,
                    filled?22:14,filled?OaTheme.Text:Disabled);
                var number=ui.CaptionAt(hit.transform,i.ToString(),6,11,18,14,filled?Lavender:Secondary,700);
                if(!filled)continue;
                if(slot.orders.Count>1)ui.Image(hit.transform,null,36,7,6,2,OaTheme.Focus);
                var mark=ui.Image(hit.transform,null,7,43,34,2,Accent);
                onInstrument+=()=>{
                    bool armed=Confirming(slot,s);
                    bool flash=lastAction==n && Time.unscaledTimeAsDouble<actionFlash;
                    bool edit=groupPanel is {Flight:true} editor && editor.Number==n && !editor.Paper.Folded;
                    Color state=armed?Danger:flash?SkippedActions>0?Warning:Success:edit?Accent:Lavender;
                    mark.enabled=armed || flash || edit;
                    if(mark.color!=state)mark.color=state;
                    if(number.color!=state)number.color=state;
                    Color tint=armed || flash || edit?state:OaTheme.Text;
                    if(icon.color!=tint)icon.color=tint;
                };
            }
            ui.Image(bar,null,415,12,1,36,Line);
            ui.Tool(bar,"Настроить группы",444,30,()=>EditActions(true),"Настроить группы действий   ·   1–8","LayoutGrid");
        }

        void EditActions(bool flight,int slot=0,int piece=0)
        {
            if(flight)
            {
                if(!CanUseActions)return;
                pendingSlot=null;
            }
            else
            {
                if(!InRoom || Center.RoomId!=0 || overlay || stageDesk || scienceOpen || planningScience)return;
                CancelDrag();
                showTree=snapMenu=showFiles=false;
                HidePartCommands();
                uiDirty=true;
                if(!CanCompare)return;
            }
            if(groupPanel!=null && groupPanel.Flight!=flight)groupPanel.Paper.Close();
            if(groupPanel==null)
            {
                const string title="Группы действий";
                float width=flight?Mathf.Clamp(Mathf.Floor(W*.5f-467),405,490):490;
                var at=flight?new Vector2(W*.5f+74,216):new Vector2(W-width-185,144);
                var panel=flight?new OaToolWindow(FlightDesk,"Команды",title,title,width,at):
                    BenchPaper("Команды",title,title,width,at);
                groupPanel=new GroupEditor(this,panel,flight);
                panel.Closed+=()=>{if(groupPanel?.Paper==panel)groupPanel=null;};
            }
            groupPanel.Select(slot==0?lastSlot:slot,piece);
            groupPanel.Paper.Focus();
        }

        void RefreshActions()
        {
            if(!CanUseActions)pendingSlot=null;
            if(groupPanel==null || !groupPanel.Paper.Visible)return;
            if(groupPanel.Flight?CanUseActions:CanCompare)groupPanel.Refresh();
            else if(groupPanel.Flight && ContactFlight is {Wrecked:true})groupPanel.Paper.Close();
        }
    }
}
