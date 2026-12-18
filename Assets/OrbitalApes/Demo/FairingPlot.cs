using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        void ProfilePlot(RectTransform parent,ShellEdit edit)
        {
            var profile=edit.Shape;
            float scale=Mathf.Min(121/profile.Radius,284/profile.Height);
            Vector2 ToChart(Vector2 q,int sign=1)=>new(167+q.x*scale*sign,326-q.y*scale);
            void Trace(RectTransform line,Vector2 a,Vector2 b)
            {
                Vector2 v=b-a;
                line.pivot=new Vector2(0,.5f);
                line.sizeDelta=new Vector2(v.magnitude,line.sizeDelta.y);
                line.anchoredPosition=new Vector2(a.x,-a.y);
                line.localRotation=Quaternion.Euler(0,0,-Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg);
            }
            for(int i=1;i<=5;i++)
            {
                ui.Image(parent,null,19,326-i*56,296,1,Line);
                ui.Image(parent,null,167-i*28,28,1,300,Line);
                ui.Image(parent,null,167+i*28,28,1,300,Line);
            }
            ui.Image(parent,null,166,19,2,311,Disabled);

            // The very same conservative envelope used for automatic sizing
            // and clearance warnings is visible inside the meridian.
            foreach(var p in profile.Cargo)
            {
                var load=new FairingProfile.Envelope(profile.Deck,p);
                float r=Mathf.Min(145,scale*load.Radius);
                float bottom=Mathf.Clamp(load.Bottom*scale,0,305);
                float h=Mathf.Clamp(load.Top*scale-bottom,1,305-bottom);
                if(h<1)continue;
                ui.Image(parent,null,167-r,326-bottom-h,r*2,h,new Color(Accent.r,Accent.g,Accent.b,.38f));
            }

            var links=new List<RectTransform>();
            var nodes=new List<RectTransform>();
            var dots=new List<UnityEngine.UI.Image>();
            for(int i=0;i<profile.Points.Count;i++)
            {
                if(i==0)continue;
                links.Add(ui.Image(parent,null,0,0,2,2,Secondary).rectTransform);
                links.Add(ui.Image(parent,null,0,0,2,3,OaTheme.Focus).rectTransform);
            }
            ui.Image(parent,null,117,327,100,5,Secondary);
            ui.CaptionAt(parent,"N2",119,348,96,14,Secondary,600,TextAnchor.MiddleCenter);
            for(int i=0;i<profile.Points.Count;i++)
            {
                int index=i;
                var hit=ui.Image(parent,null,0,0,28,28,Color.clear);
                hit.name="Сечение "+(i+1);
                hit.raycastTarget=true;
                var dot=ui.Image(hit.transform,null,8,8,12,12);
                dot.rectTransform.pivot=new Vector2(.5f,.5f);
                dot.rectTransform.anchoredPosition=new Vector2(14,-14);
                dot.rectTransform.localRotation=Quaternion.Euler(0,0,45);
                nodes.Add(hit.rectTransform);
                dots.Add(dot);
                var drag=hit.gameObject.AddComponent<ShellKnot>();
                Vector2 start=default;
                drag.Select=()=>{
                    if(fairingEdit!=edit)return;
                    edit.Knot=index;
                    start=edit.Shape.Points[index];
                };
                drag.Move=delta=>{
                    if(fairingEdit!=edit)return;
                    var point=start+delta/(ui.Root.scaleFactor*scale);
                    point.x=Mathf.Min(point.x,146/scale);
                    point.y=Mathf.Min(point.y,309/scale);
                    MoveKnot(point,false);
                };
                drag.Release=()=>{if(fairingEdit==edit)uiDirty=true;};
            }

            FairingProfile previous=null;
            int active=-1;
            void UpdateChart()
            {
                if(edit!=fairingEdit || previous==edit.Shape && active==edit.Knot)return;
                var points=edit.Shape.Points;
                if(points.Count!=nodes.Count)return;
                previous=edit.Shape;active=edit.Knot;
                for(int i=0;i<points.Count;i++)
                {
                    Vector2 at=ToChart(points[i]);
                    nodes[i].anchoredPosition=new Vector2(at.x-14,14-at.y);
                    dots[i].color=i==active?Warning:OaTheme.Focus;
                    dots[i].rectTransform.sizeDelta=Vector2.one*(i==active?15:10);
                    if(i==0)continue;
                    Trace(links[2*i-2],ToChart(points[i-1],-1),ToChart(points[i],-1));
                    Trace(links[2*i-1],ToChart(points[i-1]),at);
                }
                nodes[active].SetAsLastSibling();
            }
            UpdateChart();
            onInstrument+=UpdateChart;
        }
    }
}
