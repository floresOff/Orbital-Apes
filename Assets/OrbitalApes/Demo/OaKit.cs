using System;
using System.Collections.Generic;
using UnityEngine;

namespace OrbitalApes.Demo
{
    // One serialized set of references. Layouts, previews and editor code never load in Player.
    public sealed class OaKit : ScriptableObject
    {
        public Texture2D background;
        public Font regular, medium, bold, display;
        public Sprite[] art;
        public string[] keys;
        public Texture2D[] photos;
        public TextAsset[] notices;
        static OaKit cached;
        public static OaKit Shared => cached ? cached : cached=Resources.Load<OaKit>("OrbitalApesUI");
        Dictionary<string,Sprite> index;
        void OnValidate()=>index=null;
        public Sprite Art(string key)
        {
            if(index==null)
            {
                index=new Dictionary<string,Sprite>(keys.Length,StringComparer.Ordinal);
                for(int i=0;i<keys.Length;i++)
                {
                    string path=keys[i];
                    index.Add(path,art[i]);
                    // Older controls use these paths as stable names for bindings and tooltips.
                    if(!path.StartsWith("Icons/",StringComparison.Ordinal))continue;
                    string icon=path.Substring(6);
                    index.Add("Icons/Flight/"+icon,art[i]);
                    index.Add("Icons/Common/"+icon,art[i]);
                }
            }
            return index[key];
        }
        public Texture2D Body(string id)
        {
            foreach(var photo in photos) if(photo.name==id) return photo;
            throw new KeyNotFoundException(id);
        }
        public Font Face(int weight)=>weight>=900?display:weight>=700?bold:weight>=600?medium:regular;
    }

    public static class OaTheme
    {
        // OA-UI-010. Amber marks focus, cyan telemetry, green a positive command or reading.
        public static readonly Color Text=Hex(0xf5f6ff), Secondary=Hex(0xbec6dc),
            Accent=Hex(0xffbd48), Lavender=Hex(0xa6c8ed), Success=Hex(0x49f396),
            Focus=Hex(0x65e8ff), Ink=Hex(0x071123), Line=Hex(0x394f68),
            Selected=Hex(0x594321), Disabled=Hex(0x8293ab), Warning=Accent,
            Danger=Hex(0xff645d), Surface=new Color32(9,22,40,242),
            Plate=Hex(0x1b2c43), Axis=Hex(0xf881ef);
        public const int Gutter=32, Gap=8, BodySize=16, Caption=14, Heading=24;
        public const float Fade=.14f;
        public const string Primary="Buttons/Launch_Normal", MissionKey="Buttons/Mission_Normal",
            ScienceKey="Buttons/Science_Normal", DangerKey="Buttons/Danger_Normal",
            SecondaryButton="Panels/Strip_Navy", Active="Panels/Strip_Selection",
            Sheet="Panels/Panel_Navy", Cell="Panels/Slot_Dark", Strip="Panels/Strip_Dark";
        static Color Hex(uint v)=>new Color32((byte)(v>>16),(byte)(v>>8),(byte)v,255);
        public static float TreeHeight(float height)=>Mathf.Min(772,height-111-114);
        public static float FooterOffset(float height)=>Mathf.Min(0,(height+1080)*.5f-1060);
        public static float Scale(float width,float height,float preference)=>
            Mathf.Min(width/1920f,height/1080f)*Mathf.Clamp(preference,.8f,1.1f);
    }
}
