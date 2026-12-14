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
        public Sprite Art(string key)
        {
            if(index==null)
            {
                index=new Dictionary<string,Sprite>(StringComparer.Ordinal);
                for(int i=0;i<keys.Length;i++) index.Add(keys[i],art[i]);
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
        public static readonly Color Text=Hex(0xfafaff), Secondary=Hex(0xbfc0d0),
            Accent=Hex(0x9191ff), Lavender=Hex(0xb0b0ff), Success=Hex(0x89e77a),
            Focus=Hex(0x71edd6), Ink=Hex(0x1a1a20), Line=Hex(0x464652),
            Selected=Hex(0x5757c9), Disabled=Hex(0x747481), Warning=Hex(0xffca79),
            Danger=Hex(0xffca79), Surface=new Color32(26,26,32,244);
        public const int Gutter=32, Gap=8, BodySize=16, Caption=14, Heading=24;
        public const float Fade=.14f;
        public const string Primary="Buttons/State-Default", SecondaryButton="Buttons/State-Secondary",
            Active="Buttons/State-Selected", Sheet="Panels/Panel-340x559-r24-717180-1",
            Cell="Controls/Key-144x54-r14", Strip="Panels/Panel-332x48-r15-747481-1";
        static Color Hex(uint v)=>new Color32((byte)(v>>16),(byte)(v>>8),(byte)v,255);
        public static float TreeHeight(float height)=>Mathf.Min(772,height-111-114);
        public static float FooterOffset(float height)=>Mathf.Min(0,(height+1080)*.5f-1060);
        public static float Scale(float width,float height,float preference)=>
            Mathf.Min(width/1920f,height/1080f)*Mathf.Clamp(preference,.8f,1.1f);
    }
}
