using System;
using System.Collections.Generic;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    // Body-fixed latitude/longitude chart. One cached atlas texture, independent
    // of the render camera, the floating origin and the telemetry point count.
    [RequireComponent(typeof(CanvasRenderer))]
    sealed class ScienceMap : MaskableGraphic,IPointerClickHandler
    {
        [NonSerialized] public IReadOnlyList<Finding> Entries;
        public ScienceReading Focus;
        public Action<ScienceReading> Select;
        public double West,Mid,South,Zoom,Low,High;
        const int Columns=144,Rows=72;
        readonly bool[] used=new bool[Columns*Rows];

        public static Texture2D Relief(PlanetAtlas atlas)
        {
            const int w=1024,h=w/2;
            var map=new Texture2D(w,h,TextureFormat.RGBA32,false)
            {
                hideFlags=HideFlags.DontSave,name="Элирия   /   Области измерений",
                wrapModeU=TextureWrapMode.Repeat,wrapModeV=TextureWrapMode.Clamp,
                filterMode=FilterMode.Bilinear
            };
            var bytes=atlas.map.GetPixelData<byte>(0);
            var pixels=map.GetPixelData<Color32>(0);
            var shades=new Color32[768];
            for(int i=0;i<256;i++)
            {
                float t=i/255f;
                shades[i]=Color.Lerp(OaTheme.Ink,OaTheme.Accent,.055f+.205f*t);
                shades[256+i]=Color.Lerp(Color.Lerp(OaTheme.Line,OaTheme.Focus,.36f),OaTheme.Secondary,t);
                shades[512+i]=Color.Lerp(OaTheme.Disabled,OaTheme.Text,t);
            }
            int stride=PlanetAtlas.Width/w;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                int i=4*(((h-y-1)*stride+stride/2)*PlanetAtlas.Width+x*stride+stride/2);
                int land=bytes[i+1]>>4;
                int z=bytes[i+2]+256*bytes[i+3]-32768;
                int biome=bytes[i+1]&15;
                int index=land is 0 or 7?Mathf.Clamp(255+z/62,0,255):
                    (biome==9?512:256)+Mathf.Clamp(z/61,0,255);
                pixels[x+y*w]=shades[index];
            }
            map.Apply(false,true);
            return map;
        }

        public Rect SetArea(int zoom)
        {
            Zoom=zoom;
            Mid=Zoom==1?0:Focus.longitude;
            West=Mid-180/Zoom;
            South=Math.Max(-90,Math.Min(90-180/Zoom,Focus.latitude-90/Zoom));
            return new Rect((float)(.5+West/360),(float)(.5+South/180),1f/zoom,1f/zoom);
        }
        bool Point(ScienceReading r,out Vector2 pt)
        {
            var box=rectTransform.rect;
            double delta=r.longitude-Mid;
            delta-=360*Math.Floor((delta+180)/360);
            double u=.5+Zoom*delta/360,v=(r.latitude-South)*Zoom/180;
            pt=new Vector2(box.xMin+(float)u*box.width,box.yMin+(float)v*box.height);
            return u>=0 && u<=1 && v>=0 && v<=1;
        }
        public void OnPointerClick(PointerEventData e)
        {
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,e.pressEventCamera,out var q))return;
            float best=26*26;
            ScienceReading nearest=null;
            foreach(var item in Entries)
            {
                if(!Point(item.Data,out var p))continue;
                float d=(p-q).sqrMagnitude;
                if(d>best)continue;
                best=d;nearest=item.Data;
            }
            if(nearest!=null)Select(nearest);
        }
        protected override void OnPopulateMesh(VertexHelper m)
        {
            m.Clear();
            if(Entries==null)return;
            var b=rectTransform.rect;
            void Quad(Vector2 c,float rx,float ry,Color tint)
            {
                int n=m.currentVertCount;
                m.AddVert(c+new Vector2(-rx,-ry),tint,Vector2.zero);
                m.AddVert(c+new Vector2(-rx,ry),tint,Vector2.zero);
                m.AddVert(c+new Vector2(rx,ry),tint,Vector2.zero);
                m.AddVert(c+new Vector2(rx,-ry),tint,Vector2.zero);
                m.AddTriangle(n,n+1,n+2);m.AddTriangle(n,n+2,n+3);
            }
            Color line=OaTheme.Text;
            line.a=.15f;
            for(int i=0;i<=12;i++)Quad(new Vector2(b.xMin+i*b.width/12,b.center.y),.65f,b.height*.5f,line);
            for(int i=0;i<=6;i++)Quad(new Vector2(b.center.x,b.yMin+i*b.height/6),b.width*.5f,.65f,line);
            // Bound vertex count for a large archive. All records remain selectable.
            Array.Clear(used,0,used.Length);
            for(int i=Entries.Count-1;i>=0;i--)
            {
                var item=Entries[i];
                if(!Point(item.Data,out var p))continue;
                int col=Mathf.Clamp((int)(Columns*(p.x-b.xMin)/b.width),0,Columns-1);
                int row=Mathf.Clamp((int)(Rows*(p.y-b.yMin)/b.height),0,Rows-1);
                int cell=col+Columns*row;
                if(used[cell])continue;
                used[cell]=true;
                float t=High>Low?(float)((item.Data.value-Low)/(High-Low)):0;
                Quad(p,4.2f,4.2f,Color.Lerp(OaTheme.Accent,OaTheme.Warning,t));
            }
            if(Point(Focus,out var at))
            {
                Quad(at,17,2,OaTheme.Text);
                Quad(at,2,17,OaTheme.Text);
                Quad(at,8,8,OaTheme.Ink);
                Quad(at,5,5,OaTheme.Text);
            }
        }
    }
}
