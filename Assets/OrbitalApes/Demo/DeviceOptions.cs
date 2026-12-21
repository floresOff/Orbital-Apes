using System;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    // One device preference for every campaign. Quiet mode is a reversible
    // override: changing it never writes over the player's rendering choices.
    [Serializable]
    public sealed class DeviceOptions
    {
        public const string Key="OA.Device.1";
        public static readonly int[] Limits={0,20,30,45,60,90,120,144};
        public int version=1,limit,sync;
        public bool muted,quiet,muteInBackground;
        public SpaceQuality ground,light;
        public WeatherLayers weather;
        public SpaceQuality Surface=>quiet?SpaceQuality.Performance:ground;
        public SpaceQuality Lighting=>quiet?SpaceQuality.Performance:light;
        public WeatherLayers Atmosphere=>quiet?weather&~(WeatherLayers.Clouds|WeatherLayers.Shadows):weather;
        public bool Silent(bool focused)=>muted || muteInBackground && !focused;
        public int Cap(bool focused,bool menu)
        {
            if(!quiet)return limit;
            int ceiling=!focused?12:menu?20:30;
            return limit>0?Math.Min(limit,ceiling):ceiling;
        }

        public (int fps,int vsync) Pace(bool focused,bool menu,int inheritedCap)
        {
            int cap=Cap(focused,menu);
            if(inheritedCap>0 && (cap==0 || cap>inheritedCap))cap=inheritedCap;
            return cap>0?(cap,0):(-1,sync);
        }

        public static DeviceOptions Decode(string json,DeviceOptions defaults)
        {
            if(string.IsNullOrEmpty(json))return defaults;
            try
            {
                var value=JsonUtility.FromJson<DeviceOptions>(json);
                if(value==null || value.version!=1 || Array.IndexOf(Limits,value.limit)<0 ||
                   (uint)value.sync>4 || (uint)value.light>2 || (uint)value.ground>2 ||
                   (value.weather&~WeatherLayers.All)!=0)return defaults;
                return value;
            }
            catch(ArgumentException){return defaults;}
        }
    }

    public sealed partial class AurelisView
    {
        DeviceOptions deviceProfile;
        int originalFps,originalSync;
        float originalVolume;
        bool appFocused=true,deviceSession;
        bool displayAdvanced,limitsOpen;
        public bool QuietRendering=>deviceProfile?.quiet==true;

        void InstallDevice(bool interactive)
        {
            originalFps=Application.targetFrameRate;
            originalSync=QualitySettings.vSyncCount;
            originalVolume=AudioListener.volume;
            appFocused=Application.isFocused;
            deviceProfile=new DeviceOptions{ground=GroundQuality,light=spaceQuality,weather=Weather,sync=originalSync};
            if(!interactive)return;
            deviceSession=true;
#if OA_LAPTOP_PREVIEW && !UNITY_EDITOR
            if(AuditCampaign || AuditCrew)
            {
                originalFps=10;
                deviceProfile.quiet=true;
                deviceProfile.muted=true;
                ApplyRendering();
                return;
            }
#endif
            if(PlayerPrefs.HasKey(DeviceOptions.Key))
            {
                deviceProfile=DeviceOptions.Decode(PlayerPrefs.GetString(DeviceOptions.Key),deviceProfile);
                ApplyRendering();
            }
#if OA_LAPTOP_PREVIEW && !UNITY_EDITOR
            else
            {
                // Start this test build quietly. Keep existing preferences and the in-game toggle.
                deviceProfile.quiet=true;
                ApplyRendering();
            }
#endif
        }

        void ApplyPacing()
        {
            if(!deviceSession)return;
            var pacing=deviceProfile.Pace(appFocused,window is Window.Menu or Window.Settings or Window.Programs or Window.Careers or Window.Load or Window.Budget or Window.Exit or Window.Notices or Window.FlightMenu or Window.Retry,originalFps);
            if(QualitySettings.vSyncCount!=pacing.vsync)QualitySettings.vSyncCount=pacing.vsync;
            if(Application.targetFrameRate!=pacing.fps)Application.targetFrameRate=pacing.fps;
            AudioListener.volume=deviceProfile.Silent(appFocused)?0:originalVolume;
        }

        void ReleaseDevice()
        {
            if(!deviceSession)return;
            deviceSession=false;
            QualitySettings.vSyncCount=originalSync;
            Application.targetFrameRate=originalFps;
            AudioListener.volume=originalVolume;
        }

        void OnApplicationFocus(bool focused)
        {
            appFocused=focused;
            if(!Application.isEditor)homeMovie.Focus(focused);
            if(!focused)EndPortGesture();
            ApplyPacing();
            if(window==Window.Settings && settingsTab==0 && QuietRendering)uiDirty=true;
        }

        void ApplyRendering()
        {
            if(GroundQuality!=deviceProfile.Surface)SetGroundQuality(deviceProfile.Surface);
            if(spaceQuality!=deviceProfile.Lighting)SetSpaceQuality(deviceProfile.Lighting);
            Weather=deviceProfile.Atmosphere;
            ApplyPacing();
        }

        void StoreDevice(bool changeQuality=true)
        {
            if(changeQuality)ApplyRendering();
            else ApplyPacing();
            if(deviceSession)PlayerPrefs.SetString(DeviceOptions.Key,JsonUtility.ToJson(deviceProfile));
            uiDirty=true;
        }

        void ToggleMute()
        {
            deviceProfile.muted=!deviceProfile.muted;
            StoreDevice(false);
        }

        void NextRenderQuality(bool terrain)
        {
            if(deviceProfile.quiet)return;
            if(terrain)deviceProfile.ground=(SpaceQuality)(((int)GroundQuality+1)%3);
            else deviceProfile.light=(SpaceQuality)(((int)spaceQuality+1)%3);
            StoreDevice();
        }

        void DisplayPanel(RectTransform p)
        {
            static string Word(SpaceQuality q)=>q switch
            {
                SpaceQuality.Performance=>"Экономно",SpaceQuality.Ultra=>"Максимум",_=>"Высоко"
            };
            var d=deviceProfile;
            string cap=d.limit==0 ? (d.quiet?"По тихому режиму":"Без лимита") : d.limit+" FPS";
            void Toggle(string name,float y,bool on,Action change)
                =>ui.Switch(p,name,y,690,on,()=>{change();StoreDevice();});
            if(displayAdvanced)
            {
                ui.Button(p,"Назад к графике",25,173,640,48,()=>{displayAdvanced=false;uiDirty=true;},false,"ArrowLeft");
                if(d.quiet)
                {
                    Paragraph(p,"Тихий режим временно снижает детализацию и отключает облака. Выключи его на предыдущей странице, чтобы изменить исходное качество.",35,267,609,131,18);
                    return;
                }
                ui.Button(p,"Поверхность     /     "+Word(d.ground)+"    F7",25,248,640,52,()=>NextRenderQuality(true));
                ui.Button(p,"Освещение     /     "+Word(d.light)+"    F8",25,316,640,52,()=>NextRenderQuality(false));
                Toggle("Атмосфера",420,(Weather&WeatherLayers.Air)!=0,()=>d.weather^=WeatherLayers.Air);
                if((d.weather&WeatherLayers.Air)!=0)
                {
                    Toggle("Облака",480,(Weather&WeatherLayers.Clouds)!=0,()=>d.weather^=WeatherLayers.Clouds);
                    if((d.weather&WeatherLayers.Clouds)!=0)
                        Toggle("Тени облаков",540,(Weather&WeatherLayers.Shadows)!=0,()=>d.weather^=WeatherLayers.Shadows);
                }
                return;
            }
            Toggle("Тихий режим",195,d.quiet,()=>d.quiet=!d.quiet);
            ui.CaptionAt(p,d.quiet?"В игре до "+d.Cap(true,false)+" FPS, в меню до 20, без фокуса до 12. Облака скрыты.":
                "Снижает нагрузку. Можно вернуть прежнее качество одним нажатием.",25,236,638,15,Secondary);
            ui.Rule(p,24,269,642);
            ui.Button(p,"Частота кадров    /    "+cap,25,293,640,48,()=>
            {
                limitsOpen=!limitsOpen;resolutions=false;uiDirty=true;
            },false,"ChevronDown",false,"Выбрать ограничение для игры");
            if(d.quiet || d.limit>0)
                ui.CaptionAt(p,d.quiet?$"Сейчас в меню до {d.Pace(appFocused,true,originalFps).fps} FPS. VSync временно отключена.":
                    "Чтобы вернуть вертикальную синхронизацию, выбери «Без лимита».",25,379,637,15,Secondary);
            else Toggle("Вертикальная синхронизация",379,d.sync>0,()=>d.sync=d.sync==0?1:0);
            Toggle("Полноэкранный режим",430,Screen.fullScreen,()=>Screen.fullScreen=!Screen.fullScreen);
            ui.Button(p,$"Разрешение    /    {Screen.width} × {Screen.height}",25,469,640,48,()=>
            {
                limitsOpen=false;resolutions=!resolutions;uiDirty=true;
            },false,"ChevronDown");
            ui.Button(p,"Качество и эффекты",25,538,640,48,()=>{displayAdvanced=true;limitsOpen=resolutions=false;uiDirty=true;},false,"SlidersHorizontal");
            if(limitsOpen)
            {
                var choices=ui.Panel(p,25,348,640,151,CardArt);
                for(int index=0;index<DeviceOptions.Limits.Length;index++)
                {
                    int value=DeviceOptions.Limits[index];
                    ui.Button(choices,value==0?"Без лимита":value+" FPS",12+155*(index%4),12+64*(index/4),150,58,()=>
                    {
                        d.limit=value;limitsOpen=false;StoreDevice(false);
                    },selected:d.limit==value);
                }
                return;
            }
            if(!resolutions)return;
            var dropdown=ui.Panel(p,25,184,640,276);
            int i=0;
            foreach(int w in widths)
                ui.Button(dropdown,$"{w} × {w*9/16}",14,11+i++*51,612,47,()=>{
                    Screen.SetResolution(w,w*9/16,Screen.fullScreenMode);resolutions=false;uiDirty=true;
                },selected:w==Screen.width);
        }
    }
}
