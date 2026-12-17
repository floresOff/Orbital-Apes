using System;
using UnityEngine;
using Unity.Mathematics;
using OrbitalApes.Celestial;
using static OrbitalApes.Demo.OaTheme;
using Label=UnityEngine.UI.Text;
using System.Globalization;
namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        void BuildNavigation(RectTransform p)
        {
            void Destination(int row,string name,string icon,Action visit,bool available=true)
            {
                ui.Button(p,name,28,110+row*66,634,54,available?()=>{PlayWorld();visit();}:null,false,icon);
            }
            Destination(0,"Система Аурелис    Home","Orbit",()=>Approach(0,true));
            Destination(1,"Система Элирии","Globe",()=>Approach(earth,true));
            Destination(2,"Исследование Элирии    F6","Scan",Explore,!LabOpen);
            Destination(3,"Орбитальная лаборатория    F9","FlaskConical",()=>RunTrial(Trial.Circle));
            Destination(4,"Контакты с поверхностью    F10","ArrowUpFromDot",()=>RunLanding(LandingTest.Drop));
            Destination(5,"Атмосферная лаборатория    F11","Wind",()=>RunAir(AirTrial.Fall));
            Destination(6,"Пусковая площадка   /   OA-R1    F12","Rocket",RunLaunch);
            ui.Button(p,"Настройки",28,593,306,56,SettingsMenu,false,"Settings");
            ui.Button(p,"Главное меню    F1",350,593,312,56,MainMenu,false,"House");
        }

        void BuildDate(RectTransform p)
        {
            ui.CaptionAt(p,"Секунды от AE0",30,137,587,18,Lavender);
            var field=ui.Field(p,Snapshot.Instant.Seconds.ToString(),30,172,391,false);
            var info=ui.CaptionAt(p,"",30,241,608,15,Warning);
            ui.Button(p,"К дате",433,172,226,43,()=>{
                if(decimal.TryParse(field.text.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out var t)
                    && t>=-1e18m && t<=1e18m){Clock.Seek(SimulationInstant.FromSeconds(t));PlayWorld();}
                else info.text="Введи число секунд в пределах ±10¹⁸";
            },true);
            ui.Button(p,"Эпоха AE0",30,290,300,51,()=>{Clock.Seek(default);PlayWorld();});
            ui.Button(p,"+ период",354,290,305,51,Selected!=0?()=>{Clock.Jump(Catalogue[Selected].Orbit.Period);PlayWorld();}:null);
            ui.Button(p,"Обычная скорость",30,361,629,50,()=>{savedRate=1;PlayWorld();});
            ui.Rule(p,30,447,628);
            ui.Button(p,"Записать время",30,483,300,51,()=>{
                Clock.SetRate(savedRate);
                PlayerPrefs.SetString(SaveKey,Clock.Save(Catalogue.Revision));
                Clock.SetRate(0);
                PlayerPrefs.Save();
                info.text="Время сохранено";
            });
            ui.Button(p,"Восстановить",354,483,305,51,()=>{
                try {Clock.Restore(PlayerPrefs.GetString(SaveKey),Catalogue.Revision);savedRate=Clock.Rate;PlayWorld();}
                catch(Exception e) when (e is FormatException || e is OverflowException || e is ArgumentException)
                {info.text="Несовместимая запись";}
            });
        }

        bool resolutions;
        static readonly string[] tabs={"Графика","Управление","Интерфейс","Полёт","Звук"};
        static readonly int[] widths={1280,1600,1920,2560,3840};
        void BuildSettings(RectTransform p)
        {
            for(int i=0;i<tabs.Length;i++)
            {
                int index=i;
                ui.Button(p,tabs[i],25+i*129,106,124,47,()=>{
                    settingsTab=index;resolutions=false;uiDirty=true;
                },selected:settingsTab==i);
            }
            void ToggleSetting(string title,int y,bool active,Action change)
                =>ui.Switch(p,title,y,690,active,()=>{change();uiDirty=true;});
            if(settingsTab==0)
            {
                ui.Button(p,"Поверхность     /     "+GroundQuality+"     F7",25,183,640,45,()=>{
                    SetGroundQuality((SpaceQuality)(((int)GroundQuality+1)%3));uiDirty=true;});
                ui.Button(p,"Освещение     /     "+spaceQuality+"     F8",25,238,640,45,()=>{
                    SetSpaceQuality((SpaceQuality)(((int)spaceQuality+1)%3));uiDirty=true;});
                ToggleSetting("Атмосфера",320,(Weather&WeatherLayers.Air)!=0,()=>Weather^=WeatherLayers.Air);
                ToggleSetting("Облака",373,(Weather&WeatherLayers.Clouds)!=0,()=>Weather^=WeatherLayers.Clouds);
                ToggleSetting("Полноэкранный режим",426,Screen.fullScreen,()=>Screen.fullScreen=!Screen.fullScreen);
                ToggleSetting("Вертикальная синхронизация",479,QualitySettings.vSyncCount>0,()=>
                    QualitySettings.vSyncCount=QualitySettings.vSyncCount>0?0:1);
                ui.Button(p,$"Разрешение     {Screen.width} × {Screen.height}",25,525,640,50,()=>{
                    resolutions=!resolutions;uiDirty=true;},false,"ChevronDown");
                if(resolutions)
                {
                    var dropdown=ui.Panel(p,25,244,640,276);
                    int j=0;
                    foreach(int w in widths)
                        ui.Button(dropdown,$"{w} × {w*9/16}",14,11+j++*51,612,47,()=>{
                            Screen.SetResolution(w,w*9/16,Screen.fullScreenMode);resolutions=false;uiDirty=true;
                        },selected:w==Screen.width);
                }
            }
            if(settingsTab==1)
            {
                ui.Slider(p,"Чувствительность мыши",211,.03f,.5f,(float)(Navigator?.Sensitivity??PlayerPrefs.GetFloat("OA.UI.look",.16f)),v=>{
                    if(Navigator!=null) Navigator.Sensitivity=v;
                    PlayerPrefs.SetFloat("OA.UI.look",v);});
                ui.Slider(p,"Скорость облёта",275,.1f,8,(float)(Navigator?.Gain??PlayerPrefs.GetFloat("OA.UI.speed",1)),v=>{
                    if(Navigator!=null) Navigator.Gain=v;
                    PlayerPrefs.SetFloat("OA.UI.speed",v);});
                ui.CaptionAt(p,"Обе настройки применяются в исследовании Элирии   F6",26,325,627,15,Secondary);
                ui.Rule(p,25,360,635);
                ui.CaptionAt(p,"WS / AD / QE     Оси аппарата         Tab     Стабилизация",26,404,636);
                ui.CaptionAt(p,"Z / X     Двигатель       Стрелки     Тяга       Enter     Автостарт",26,451,636);
                ui.CaptionAt(p,"M     Карта       H     Панели       F1     Меню       Esc     Выход из опыта",26,498,636);
                ui.CaptionAt(p,"F9     Орбита      F10     Контакты      F11     Воздух      F12     Пуск",26,545,636);
            }
            if(settingsTab==2)
            {
                ui.Slider(p,"Масштаб интерфейса",215,.8f,1.1f,uiScale,v=>{uiScale=v;PlayerPrefs.SetFloat("OA.UI.size",v);});
                ToggleSetting("Подсказки",286,ui.Tips,()=>PlayerPrefs.SetInt("OA.UI.tips",(ui.Tips=!ui.Tips)?1:0));
                ToggleSetting("Компактные панели",346,compact,()=>PlayerPrefs.SetInt("OA.UI.dense",(compact=!compact)?1:0));
                ToggleSetting("Увеличенный текст",406,bigText,()=>PlayerPrefs.SetInt("OA.UI.large",(bigText=!bigText)?1:0));
                ToggleSetting("Анимации",461,ui.Motion,()=>PlayerPrefs.SetInt("OA.UI.motion",(ui.Motion=!ui.Motion)?1:0));
                ToggleSetting("Только главное    ·    Ё в игре",512,FocusInterface,()=>
                {
                    ToggleDetail();
                    PlayerPrefs.SetInt(FocusPreference,FocusInterface?1:0);
                });
                ui.CaptionAt(p,"Клавиша Ё временно меняет режим. H скрывает весь интерфейс в полёте.",26,562,631,16,Secondary);
            }
            if(settingsTab==3)
            {
                ToggleSetting("Вибрации камеры",194,options.Shake,()=>{options.Shake=!options.Shake;options.Save();});
                ToggleSetting("Меньше движения",244,options.Reduced,()=>{options.Reduced=!options.Reduced;options.Save();});
                ui.Slider(p,"Амплитуда",297,0,1.4f,options.Strength,v=>{options.Strength=v;options.Save();});
                ui.Slider(p,"Плавность",347,0,1,options.Smoothness,v=>{options.Smoothness=v;options.Save();});
                ui.Slider(p,"Инерция",397,0,1,options.Inertia,v=>{options.Inertia=v;options.Save();});
                ui.Slider(p,"Отклик на удар",447,0,1,options.Impact,v=>{options.Impact=v;options.Save();});
                void Detail(int row,string title,EffectDetail quality,Action<EffectDetail> change)
                    =>ui.Button(p,title+"     /     "+quality,25,477+row*47,640,42,()=>{
                        change((EffectDetail)(((int)quality+1)%3));options.Save();uiDirty=true;});
                Detail(0,"Факел",options.Flame,q=>options.Flame=q);
                Detail(1,"Дым",options.Dust,q=>options.Dust=q);
                Detail(2,"Турбулентность",options.Air,q=>options.Air=q);
            }
            if(settingsTab==4)
            {
                ui.Slider(p,"Общая громкость",211,0,1,options.Master,v=>{options.Master=v;options.Save();});
                ui.Slider(p,"Двигатель",274,0,1,options.Engine,v=>{options.Engine=v;options.Save();});
                ui.Slider(p,"Окружение",337,0,1,options.Environment,v=>{options.Environment=v;options.Save();});
                ui.Slider(p,"Интерфейс",400,0,1,options.Interface,v=>{options.Interface=v;options.Save();});
                ui.Button(p,options.Cinematic?"Кинематографический   /   Cinematic":"Симуляция   /   Simulation",
                    25,465,640,49,()=>{options.Cinematic=!options.Cinematic;options.Save();uiDirty=true;});
                ui.CaptionAt(p,options.Cinematic?"В вакууме слышны художественные звуки полёта.":
                    "В вакууме внешняя камера передаёт только звуки интерфейса.",26,556,638,15,Secondary);
            }
            ui.Button(p,"Готово",25,630,640,55,()=>{PlayerPrefs.Save();Back();},true);
        }
    }
}
