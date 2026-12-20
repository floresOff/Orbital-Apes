"""Orbital Apes • Venets search, flood, service and identification lights.
Metres. +X outboard, +Z towards nose. UV.x += 20 marks parts of the
pivoting head. The detail shader tiles exactly 27 times over this offset.
"""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Optics'))
sys.dont_write_bytecode=True
from Hardware import *

OPAL='FFE4A865'
DAY='BCE8FF65'
FLASH='FF953E65'


def plinth(g,r,w,h):
    g.box((-.89*r,0,0),(.22*r,1.90*w,2*h),STEEL,.067*r)
    g.box((-.76*r,0,0),(.107*r,1.52*w,1.86*h),INDIGO,.042*r)
    for d in (-1,1):
        for j in (-1,1):
            g.tube((-.79*r,d*.82*w,h*j*.79),(-.736*r,d*.82*w,h*j*.79),r*.043,SILVER,6)
    for i,c in enumerate([CYAN,BLUE,AMBER]):
        g.plate((-.695*r,(i-1)*.34*w,h*.78),(.025*r,w*.27,h*.085),c)


def yoke(g,r,w,h):
    plinth(g,r,w,h)
    for d in (-1,1):
        p=Y*d*w
        g.box(p-.37*r*X,(r, .17*r, .233*r),CREAM,.042*r)
        g.plate(p-.389*r*X+Z*.119*r,(r*.58,.114*r,.013*r),BLUE)
        g.spin(p,[(0,-r*.18),(.166*r,-r*.18,DARK),(.17*r,.078*r,STEEL),
                  (.141*r,.114*r,SILVER),(.127*r,.114*r,INDIGO),
                  (.121*r,.144*r,INDIGO),(.077*r,.144*r,GOLD),(.066*r,.177*r,STEEL),
                  (0,.177*r,WHITE)],12,d*Y)
        g.tube((-.75*r,w*d,h*.48),(-.48*r,w*d,.027*r),.036*r,STEEL,8)


def moving(g,angle,fn):
    g.section("Emitter")
    start=len(g.norms)
    fn()
    # Export coordinates mirror X and Y. Rotate clockwise towards the heel.
    pivot=Matrix.Rotation(-angle*pi/180,3,'Y')
    for idx in g.group:g.v[idx]=tuple(pivot@V(g.v[idx]))
    for idx in range(start,len(g.uv)):
        u,v=g.uv[idx]
        g.uv[idx]=(u+20,v)
        g.norms[idx]=tuple(pivot@V(g.norms[idx]))


def rect(g,r,cells,rows):
    # Recessed reflector tray, independently machined heat sinks and baffles.
    w=.731*r
    h=(.394 if rows==1 else .451)*r
    g.box((-.025*r,0,0),(.71*r,2*w,2*h),WHITE,.074*r)
    g.box((.313*r,0,0),(.184*r,1.86*w,1.86*h),DARK,.043*r)
    for i in range(-4,5):
        g.plate((-.45*r,i*r*.143,0),(.18*r,.056*r,1.7*h),STEEL)
    g.plate((.03*r,0,-h),(.245*r,1.84*w,r*.044),AMBER)
    g.plate((.03*r,0,h),(.24*r,1.84*w,r*.044),COBALT)
    for i in range(cells):
        for j in range(rows):
            p=Y*((i+.5)/cells-.5)*w*1.78 + Z*((j+.5)/rows-.5)*h*1.75
            a=min(.82*w/cells,.85*h/rows)
            g.spin(p,[(0,.407*r),(a,.407*r,INDIGO),(a,.481*r,SILVER),
                   (.852*a,.496*r,STEEL),(.649*a,.456*r,GLASS),
                   (.548*a,.505*r,SILVER),(0,.528*r,OPAL if rows==1 else DAY)],12,X)
    g.tube((0,-r*.764,0),(0,r*.764,0),.128*r,STEEL)


def long_beam(g,r):
    def hull(path,n=28):
        g.spin(O,[(a*r,b*r,*c) for a,b,*c in path],n,X)
    hull([(0,-.58),(.38,-.58,DARK),(.43,-.49,STEEL),(.47,-.30,BLUE),(.49,-.28,INDIGO),
          (.49,.047,CREAM),(.53,.063,AMBER),(.53,.142,AMBER),(.52,.147,INDIGO),(.535,.38,WHITE),
          (.54,.47,STEEL),(.52,.54,SILVER),(.46,.54,DARK),(.4,.51,INDIGO),
          (.372,.505,GLASS),(.28,.613,SILVER),(.19,.664,DAY),(0,.68,DAY)])
    for i in range(3):
        q=-.33-.081*i
        hull([(.411,q-.033),(.474,q-.011,STEEL),(.474,q+.015,DARK),(.393,q+.03,STEEL)],20)
    g.tube((0,-r*.763,0),(0,r*.763,0),r*.14,STEEL,14)
    for i in range(6):
        a=tau*i/6+pi/6
        p=(cos(a)*Y+sin(a)*Z)*(.486*r)
        g.tube(p+X*(r*.528),p+X*(r*.566),.029*r,WHITE,6)


def beacon(g,r):
    plinth(g,r,.63*r,1.16*r)
    g.spin(O,[(0,-.079),(.050,-.079,STEEL),(.05,-.036,INDIGO),(.078,-.036,DARK),
             (.084,-.027,WHITE),(.084,0,WHITE),(.082,.004,AMBER),(.079,.012,BLACK),
             (.073,.013,COPPER),(.073,.064,FLASH),(.06,.084,FLASH),(.046,.087,FOIL),
             (.043,.089,STEEL),(0,.089,DARK)],20,X)
    for i in range(8):
        a=tau*i/8
        u=Y*cos(a)+Z*sin(a)
        g.tube(u*.077+X*.003,u*.077+X*.066,.0035,STEEL,6)
        g.tube(u*.077+X*.066,u*.043+X*.088,.0035,STEEL,6)


models=[]
for code,r,h,pitch,x in [('L2',.135,.268,38,-.74),('L3',.22,.44,56,-.207),
                         ('L4',.111,.31,0,.273),('L5',.212,.48,78,.75)]:
    g=Body(code)
    if code=='L4':beacon(g,r)
    else:
        yoke(g,r,.799*r,.41*h)
        if code=='L5':moving(g,pitch,lambda:long_beam(g,r))
        else:moving(g,pitch,lambda:rect(g,r,3 if code=='L2' else 4,1 if code=='L2' else 2))
    assert all(abs(q[0])<=r+.0001 and abs(q[1])<=r+.0001 and abs(q[2])<=h*.5+.0001 for q in g.v),code
    assert abs(max(q[0] for q in g.v)-r)<.0001
    obj=g.build('Hardware')
    obj.location=(0,x,0)
    models.append(obj)

save_workbench(models,'Venets • Light systems','Aurelis-Lights.blend',2.52, (1.7,.76,-.72))
