using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.UI;
using static OrbitalApes.Demo.OaTheme;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    // One retained overlay; real axes follow the part and camera. Never use
    // an invisible physics collider to compete with the attachment picker.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class WorkshopAxes : MaskableGraphic
    {
        readonly Vector2[] ends=new Vector2[3];
        int selected;
        bool turn;
        public static Color InkFor(int axis)=>axis==0?Warning:axis==1?Success:Focus;

        public void Set(int axis,Vector2 end,int active,bool rotate)
        {
            if(ends[axis]==end && selected==active && turn==rotate)return;
            ends[axis]=end;selected=active;turn=rotate;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            void Bar(Vector2 a,Vector2 b,Color ink,float radius)
            {
                var n=Vector2.Perpendicular((b-a).normalized)*radius;
                int start=mesh.currentVertCount;
                mesh.AddVert(a-n,ink,Vector2.zero);
                mesh.AddVert(a+n,ink,Vector2.zero);
                mesh.AddVert(b+n,ink,Vector2.zero);
                mesh.AddVert(b-n,ink,Vector2.zero);
                mesh.AddTriangle(start,start+1,start+2);
                mesh.AddTriangle(start,start+2,start+3);
            }
            var centre=rectTransform.rect.center;
            for(int i=0;i<3;i++)
            {
                var ink=InkFor(i);
                float r=i==selected?2.7f:1.55f;
                if(turn)
                {
                    Vector2 arm=ends[i];
                    for(int j=0;j<64;j++)
                    {
                        var next=(Vector2)(Quaternion.AngleAxis(360f/64,V.forward)*arm);
                        if(j>=2 && j<62)Bar(centre+arm,centre+next,ink,r);
                        arm=next;
                    }
                }
                else
                {
                    var dir=ends[i].normalized;
                    var tip=centre+ends[i]-dir*26;
                    var right=Vector2.Perpendicular(dir)*8;
                    Bar(centre+dir*11,tip,ink,r);
                    Bar(tip,tip-dir*13+right,ink,r);
                    Bar(tip,tip-dir*13-right,ink,r);
                }
            }
        }
    }

    public sealed partial class AurelisView
    {
        bool onHandle,localAxes;
        Vector2 axisCentre,axisScreen;
        float lever,valueShown,lastTurn,angleTotal;
        V Axis(int axis)
        {
            var vector=axis==0?V.right:axis==1?V.up:V.forward;
            return localAxes && Picked!=null?Picked.rotation*vector:vector;
        }

        Vector2 AimAxis(int axis,V pivot)
        {
            var direction=ScreenPoint(pivot+Axis(axis)*.1f)-ScreenPoint(pivot);
            float scale=(ScreenPoint(pivot+Center.Workshop.Root.InverseTransformDirection(lens.transform.right)*.1f)-ScreenPoint(pivot)).magnitude;
            // Do not divide by a near-zero projection for a depth handle.
            if(direction.magnitude<.26f*scale)return new Vector2(-.73f,-.684f);
            return direction.normalized;
        }

        void StartAdjustment(Vector2 screen)
        {
            axisCentre=ScreenPoint(HandleOrigin(Picked));
            lever=Mathf.Max(1,(ScreenPoint(Picked.position+Center.Workshop.Root.InverseTransformDirection(lens.transform.right))-axisCentre).magnitude);
            axisScreen=AimAxis(axisFilter,Picked.position);
            valueShown=angleTotal=0;
            lastTurn=Mathf.Atan2(screen.y-axisCentre.y,screen.x-axisCentre.x)*Mathf.Rad2Deg;
        }

        float Translation(Vector2 screen,float grid)
        {
            float amount=Vector2.Dot(screen-startPointer,axisScreen)/lever;
            return valueShown=grid>0?Mathf.Round(amount/grid)*grid:amount;
        }

        float Rotation(Vector2 screen,float step)
        {
            float turn=(screen.x-startPointer.x)*.5f;
            if(onHandle)
            {
                var v=screen-axisCentre;
                if(v.sqrMagnitude>16)
                {
                    float angle=Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg;
                    angleTotal+=Mathf.DeltaAngle(lastTurn,angle);
                    lastTurn=angle;
                }
                turn=angleTotal;
            }
            return valueShown=Mathf.Round(turn/step)*step;
        }

        V HandleOrigin(VehiclePart p)
        {
            if(buildTool==BuildTool.Rotate && p.kind==ModuleKind.Radial && Drawing.Find(p.parent) is VehiclePart tank)
                return tank.position+V.Project(p.position-tank.position,tank.Axis);
            return p.position;
        }

        void Handles()
        {
            if(buildTool==BuildTool.Select)return;
            bool rotate=buildTool==BuildTool.Rotate;
            var overlay=OaControls.Node(page,"Оснастка",0,0,320,320);
            var axes=overlay.gameObject.AddComponent<WorkshopAxes>();
            axes.raycastTarget=false;
            ui.Icon(overlay,"Crosshair",160,160,20);
            var targets=new RectTransform[3];
            for(int i=0;i<3;i++)
            {
                int n=i;
                var node=targets[i]=OaControls.Node(overlay,"XYZ"[i].ToString(),0,0,46,46);
                ui.Image(node,Cell,0,0,46,46);
                ui.CaptionAt(node,"XYZ"[i].ToString(),0,23,46,21,WorkshopAxes.InkFor(i),700,TextAnchor.MiddleCenter);
                var b=ui.Hit(node,"Ось "+"XYZ"[i],0,0,46,46,()=>{axisFilter=n;uiDirty=true;},null,
                    rotate?"Веди по кольцу   ·   Shift  1°":"Тяни вдоль стрелки   ·   Shift  без сетки");
                var gesture=b.gameObject.AddComponent<CatalogDrag>();
                gesture.begin=at=>{
                    if(Picked==null)return;
                    CancelDrag();ui.HideTip();
                    axisFilter=n;sourceId=dragId=Workbench.Selected;
                    ExcludeFamily(Picked);
                    onHandle=dragged=true;
                    startPointer=at;
                    StartAdjustment(at);
                };
                gesture.drag=at=>{if(onHandle)PreviewDrop(at);};
                gesture.drop=at=>{if(onHandle)EndDrop(at);};
            }
            onInstrument+=()=>{
                var part=Ghost??Picked;
                if(part==null || InHand && buildTool==BuildTool.Select || showTree || showFiles)
                {
                    overlay.gameObject.SetActive(false);return;
                }
                var pos=ScreenPoint(HandleOrigin(part));
                float x=pos.x*W/Screen.width,y=pos.y*H/Screen.height-H;
                bool visible=onHandle || x>305 && x<W-325 && y<0 && y>-H;
                if(visible!=overlay.gameObject.activeSelf)overlay.gameObject.SetActive(visible);
                if(!visible)return;
                overlay.anchoredPosition=new Vector2(x-160,y+160);
                for(int i=0;i<3;i++)
                {
                    var arm=rotate?(Vector2)(Quaternion.AngleAxis(15+120*i,V.forward)*V.right)*(84+i*30):
                        AimAxis(i,part.position)*130;
                    axes.Set(i,arm,axisFilter,rotate);
                    targets[i].anchoredPosition=new Vector2(137,-137)+arm;
                }
            };
        }
    }
}
