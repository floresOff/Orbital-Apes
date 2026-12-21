using System;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        bool library;
        VehicleDrawing clipboard;
        int overwriteBranch=-1;
        string AssemblyKey(int i)=>Slot(i)+".subassembly.1";

        void TakeBundle(VehicleDrawing branch)
        {
            // Experiments on a locked blueprint can still be copied inside
            // that drawing. Pasting new hardware from another one needs proof.
            var missing=branch.parts.Find(p=>!KnownPart(p.kind) && !Drawing.parts.Exists(q=>q.kind==p.kind));
            if(missing!=null){FindTechnology(missing.kind);return;}
            BeginPart(branch.parts[0].kind,Mouse.current?.position.ReadValue()??default);
            inBundle=branch;
            pickupFrame=Time.frameCount;
            carrying=true;
        }

        static VehicleDrawing Booster(bool large)
        {
            var w=new VehicleWorkshop();
            int rail=w.Add(ModuleKind.Radial);
            int booster=w.Add(large?ModuleKind.TankL:ModuleKind.TankS,Mount.Side);
            if(large)w.Add(ModuleKind.Nose,Mount.Top);
            w.Selected=booster;
            w.Add(large?ModuleKind.MotorL:ModuleKind.MotorS);
            w.Selected=rail;
            return w.CaptureBranch();
        }

        void AssemblyShelf(RectTransform panel,float height)
        {
            var note=ui.CaptionAt(panel,"",20,89,297,16,Secondary);
            void Explain(VehiclePart p)=>note.text=p==null?"Сначала выбери деталь ракеты":
                "Сохранить от "+p.Spec.Code+"   ·   "+Drawing.Branch(p.id).Count+" дет.   →   ячейка";
            Explain(Picked);
            onPartSelection+=p=>{overwriteBranch=-1;Explain(p);};
            var shelf=ui.Scroll(panel,6,118,326,height-120,641);
            ui.CaptionAt(shelf,"Готовые ускорители    /    X  симметрия",13,23,298,16,Lavender,600);

            void Tile(VehicleDrawing data,string name,int top,int width)
            {
                var parts=data.parts;
                var first=parts[0];
                ui.Image(shelf,Cell,6,top+9,52,55);
                var thumb=OaControls.Node(shelf,"Корень",6,top+10,52,52).gameObject.AddComponent<RawImage>();
                thumb.texture=Center.Workshop.Kit.Icon(first.Spec);
                thumb.raycastTarget=false;
                ui.CaptionAt(shelf,name,69,top+25,width-71,17,null,700);
                var missing=parts.Find(q=>!KnownPart(q.kind));
                if(missing!=null)
                {
                    ui.Icon(shelf,"Lock",77,top+47,15,Secondary);
                    ui.CaptionAt(shelf,"Нужна деталь "+missing.Spec.Code,92,top+47,width-100,15,Secondary);
                    ui.Hit(shelf,name,0,top,width,72,()=>FindTechnology(missing.kind),null,"Найти в дереве технологий");
                    return;
                }
                var description=parts.Count<=4?string.Join(" + ",parts.ConvertAll(q=>q.Spec.Code)):
                    $"{first.Spec.Code}    ·    {parts.Count} дет.";
                ui.CaptionAt(shelf,description,69,top+47,width-71,15,Secondary);
                var button=ui.Hit(shelf,name,0,top,width,72,()=>TakeBundle(data),null,"Перетащи за первую деталь");
                var move=button.gameObject.AddComponent<CatalogDrag>();
                move.begin=p=>{BeginPart(first.kind,p);inBundle=data;};
                move.drag=PreviewDrop;move.drop=EndDrop;
            }
            Tile(Booster(false),"Малый блок",48,312);
            Tile(Booster(true),"Большой блок",124,312);
            ui.Rule(shelf,14,205,284);
            ui.CaptionAt(shelf,"Мои сборки",13,236,268,18,null,700);
            for(int i=0;i<DrawingSlots;i++)
            {
                int index=i;
                int top=262+75*i;
                var saved=SavedDesign(i,true);
                bool has=saved.Present;
                void Save()
                {
                    if(Picked==null){note.text="Выбери деталь на ракете";return;}
                    if(has && overwriteBranch!=index){overwriteBranch=index;uiDirty=true;return;}
                    if(!WriteDesign(index,"Сборка",Workbench.CaptureBranch().Encode(),true))
                    {
                        note.text="Не удалось сохранить сборку";
                        overwriteBranch=-1;
                        return;
                    }
                    overwriteBranch=-1;
                    uiDirty=true;
                }
                if(has && overwriteBranch==i)
                {
                    ui.Button(shelf,"Заменить "+(i+1).ToString("00")+"?",7,top+10,201,48,Save);
                    ui.Button(shelf,"Нет",214,top+10,86,48,()=>{overwriteBranch=-1;uiDirty=true;});
                }
                else if(has)
                {
                    try
                    {
                        var data=VehicleWorkshop.ReadBranch(saved.Data);
                        Tile(data,$"{index+1:00}   {data.parts[0].Spec.Name}",top,258);
                    }
                    catch(Exception ex) when(ex is ArgumentException || ex is FormatException)
                    {
                        ui.CaptionAt(shelf,"Ошибка чтения "+(index+1),16,top+34,230,17,Warning);
                    }
                    ui.Tool(shelf,"Save",285,top+34,Save,"Сохранить с заменой");
                }
                else ui.Button(shelf,$"{i+1:00}    Сохранить ветвь",8,top+11,296,49,Save,false,"Plus");
            }
        }
    }
}
