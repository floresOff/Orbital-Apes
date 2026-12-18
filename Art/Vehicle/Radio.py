"""Orbital Apes • parametric Venets radio hardware in Blender, metres, +Z to nose."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Optics'))
sys.dont_write_bytecode=True
from Hardware import *


# All four instruments have +X facing away from their supporting module.
# Preserve the workshop contact at X = -radius. The two mirrors have different
# focal ratios and feed supports. Rotation of the dish is not simulated.
def whip():
    g=Body('A2')
    g.section('Saddle')
    g.box((-.088,0,-.179),(.064,.119,.242),STEEL,.009)
    g.box((-.058,0,-.188),(.046,.131,.223),DARK,.007)
    for z in (-.258,-.123):
        g.box((-.068,0,z),(.095,.145,.037),SILVER,.005)
        for t in (-1,1):
            q=V((-.069,t*.071,z))
            g.tube(q,q+Y*t*.011,.012,BLACK,6)
    g.section('RF amplifier')
    g.box((.013,0,-.209),(.122,.144,.247),WHITE,.014)
    g.box((.074,0,-.224),(.022,.115,.145),INDIGO,.004)
    for i in range(6):
        g.plate((.087,0,-.273+i*.016),(.006,.098,.006),COBALT)
    g.plate((.087,-.016,-.174),(.007,.062,.007),CYAN)
    g.box((.013,0,-.116),(.132,.148,.029),AMBER,.005)
    for s in (-1,1):
        g.plate((.015,.072*s,-.253),(.06,.005,.056),STEEL)
        g.plate((.015,.075*s,-.253),(.04,.003,.036),FOIL)
    g.section('Two section radiator')
    p=X*.022
    g.spin(p,[(0,-.096),(.053,-.096,DARK),(.055,-.074,SILVER),(.048,-.066,STEEL),
        (.046,-.036,BLACK),(.038,-.023,SILVER),(.032,-.008,WHITE),(.022,0,STEEL),
        (.014,.01,COPPER),(.013,.113,DARK),(.016,.117,GOLD),(.016,.138,SILVER),
        (.012,.144,STEEL),(.01,.291,SILVER),(.014,.30,BLACK),(.014,.319,AMBER),
        (.008,.334,CREAM),(0,.336,WHITE)],20)
    for i in range(4):g.belt(.051,-.063+i*.009,.005,DARK,20,p)
    for t in (-1,1):
        q=p-Z*.077+Y*.036*t
        b=q+Y*t*.06+Z*.156
        g.tube(q,b,.0048,STEEL,8)
        g.tube(b-Z*.009,b+Z*.008,.007,AMBER,8)
    return g.build('Hardware')

def drive():
    g=Body('Q1')
    mount(g,.2,.48)
    g.section('Pressure can')
    g.box((-.014,0,0),(.191,.29,.45),DARK,.016)
    for t in (-1,1):
        g.box((-.022,0,.206*t),(.228,.288,.062),CREAM,.013)
        g.box((-.016,.14*t,0),(.204,.032,.327),WHITE,.008)
        for i in range(6):
            g.plate((-.015,.157*t,.019+i*.019),(.148,.005,.01),STEEL)
        g.box((-.014,.156*t,-.082),(.118,.008,.088),INDIGO,.004)
        for j in range(2):
            q=V((-.043+.058*j,.16*t,-.082))
            g.tube(q,q+Y*.013*t,.022,GOLD,12)
            g.tube(q+.013*t*Y,q+.017*t*Y,.017,BLACK,12)
    g.section('Shielded cartridges')
    for i in range(4):
        z=.126-.084*i
        g.box((.097,0,z),(.067,.239,.074),STEEL,.005)
        g.plate((.131,0,z),(.007,.217,.055),INDIGO)
        g.box((.14,0,z),(.014,.12,.026),BLACK,.003)
        for t in (-1,1):
            p=V((.141,.053*t,z))
            g.tube(p,p+.028*X,.0075,SILVER,10)
            g.tube((.135,.097*t,z),(.14,.097*t,z),.005,BLACK,6)
        g.tube((.168,-.054,z),(.168,.054,z),.008,FOIL if i==0 else WHITE,10)
        g.plate((.136,.075,z),(.006,.012,.02),CYAN if i<2 else BLUE)
    g.section('Thermal bridge')
    for t in (-1,1):
        g.box((.088,0,.209*t),(.065,.288,.053),SILVER,.007)
        g.plate((.122,0,.209*t),(.008,.231,.031),GOLD)
        g.plate((.127,.026,.209*t),(.003,.128,.03),FOIL)
    return g.build('Hardware')

def mirror(deep):
    r=.65 if deep else .4
    g=Body('A30' if deep else 'A9')
    def at(x,y=0,z=0):return V((x*r,y*r,z*r))
    def lathe(path,n=32):g.spin(O,[(a*r,b*r,*c) for a,b,*c in path],n,X)
    def block(p,d,c,k=.018):g.box(at(*p),at(*d),c,k*r)
    def rod(p,q,w,c,n=8):g.tube(p*r,q*r,w*r,c,n)
    g.section('Radio pedestal')
    block((-.887,0,0),(.226,.57,.60),STEEL,.045)
    block((-.753,0,0),(.156,.493,.703),DARK)
    for sign in (-1,1):
        block((-.858,0,.298*sign),(.234,.526,.104),SILVER)
        block((-.773,0,.343*sign),(.081,.278,.03),AMBER)
    lathe([(0,-.741),(.29,-.741,DARK),(.304,-.672,SILVER),(.287,-.63,BLACK),
        (.268,-.603,GOLD),(.212,-.583,STEEL),(.204,-.47,DARK),(.245,-.448,STEEL),
        (.258,-.411,CREAM),(.22,-.405,BLACK),(.192,-.184,COBALT),(.134,-.16,STEEL),(0,-.16,BLACK)])
    for i in range(2):
        t=(-1)**i
        p=V((-.424,.12*t,0))
        q=V((-.424,.249*t,0))
        rod(p,q,.17,WHITE,20)
        rod(q,q+t*Y*.042,.131,INDIGO,20)
        rod(q+t*Y*.043,q+t*Y*.048,.099,SILVER,16)
        rod(q+t*Y*.047,q+t*Y*.053,.052,FOIL,8)
        block((-.285,.168*t,0),(.33,.077,.185),WHITE)
    g.section('Receiver and harness')
    lathe([(0,-.241),(.173,-.241,SILVER),(.229,-.213,INDIGO),(.244,-.187,SILVER),
        (.242,-.145,WHITE),(.261,-.119,AMBER),(.265,-.071,INDIGO),(.301,-.05,STEEL),
        (.322,-.01,DARK),(.312,.025,STEEL),(0,.026,DARK)])
    for i in range(2):
        t=(-1)**i
        points=[V((-.685,0,.215*t)),V((-.572,0,.323*t)),V((-.258,0,.338*t)),V((-.147,0,.216*t))]
        for a,b in zip(points,points[1:]):rod(a,b,.018,COPPER,10)
    g.section('Paraboloid')
    # y^2+z^2=4*f*x. Segment seams and rolled lip follow the same profile.
    f=.573 if deep else .669
    def u(t):return t*t/(4*f)
    rim=.887 if deep else .906
    skin='BACCDC8A' if deep else CREAM
    path=[(0,-.036)]+[(s,u(s)-.036,STEEL if deep else SILVER) for s in (.13,.21,.34,.52,.67,.80,rim)]
    x=u(rim)
    path+=[(rim+.014,x-.052,INDIGO),(rim+.038,x-.028,DARK),
        (rim+.04,x-.008,GOLD if deep else COBALT),(rim+.037,x+.013,CREAM),
        (rim+.018,x+.019,STEEL),(rim,x,WHITE)]
    for s in (.863,.814,.761,.693,.628,.556,.487,.425,.36,.29,.221,.16,.09,0):
        path.append((s,u(s),skin if s>.15 else SILVER))
    lathe(path,64 if deep else 48)
    count=16 if deep else 12
    g.section('Radial stiffeners')
    for i in range(count):
        a=tau*i/count
        d=Y*cos(a)+Z*sin(a)
        def hull(s):return X*(u(s)-.052)+d*s
        line=[hull(v) for v in (.23,.47,.71,rim)]
        for p,q in zip(line,line[1:]):rod(p,q,.02 if deep else .018,INDIGO if deep else WHITE,6)
        rod(hull(rim-.014)-X*.016,hull(rim-.014)+X*.03,.029,FOIL if i%4==0 else SILVER)
        if deep:
            # Thin insulation strips between plated petals.
            points=[X*(u(t)+.003)+d*t for t in (.140,.298,.453,.611,.778,rim)]
            for p,q in zip(points,points[1:]):rod(p,q,.0032,'8297AF89',4)
    if deep:
        g.section('Prime focus tripod')
        for i in range(3):
            a=tau*(i+.25)/3
            d=Y*cos(a)+Z*sin(a)
            mount=X*u(.847)+d*.847
            rod(mount-X*.021,mount+X*.047,.042,STEEL,10)
            rod(mount+X*.035,mount+X*.06,.033,AMBER,10)
            anchor=mount+X*.042
            focus=X*(f+.104)+d*.078
            rod(anchor,focus,.014,BLACK,10)
            rod(anchor,anchor.lerp(focus,.16),.021,SILVER,10)
        lathe([(0,-.013),(.148,0,STEEL),(.149,.027,SILVER),(.127,.049,INDIGO),
            (.11,.052,FOIL),(0,.061,GOLD)])
        rod(.05*X,(f+.07)*X,.016,GOLD,12)
    else:
        g.section('Axial waveguide')
        lathe([(0,-.02),(.155,0,DARK),(.151,.04,STEEL),(.089,.069,INDIGO),
            (.066,.121,GOLD),(.039,.162,STEEL),(.034,f+.11,SILVER),(0,f+.11,BLACK)])
    g.section('Focal horn')
    lathe([(0,f),(.124,f,BLACK),(.133,f-.006,FOIL),(.146,f+.015,GOLD),
        (.089,f+.087,COPPER),(.126,f+.098,DARK),(.127,f+.127,SILVER),
        (.108,f+.14,WHITE),(.107,f+.197,AMBER if deep else COBALT),
        (.076,f+.221,WHITE),(.064,f+.224,SILVER),(.032,f+.235,INDIGO),(0,f+.235,DARK)],28)
    return g.build('Hardware')

models=[whip(),mirror(False),mirror(True),drive()]
for p,x,r,h in zip(models,(-1.83,-1.03,.39,1.58),(.12,.4,.65,.2),(.68,.8,1.3,.48)):
    p.location=(0,x,0)
    assert all(abs(q.co.x)<=r+.0001 and abs(q.co.y)<=r+.0001 and abs(q.co.z)<=h*.5+.0001 for q in p.data.vertices)
    assert abs(max(q.co.x for q in p.data.vertices)-r)<.0001
save_workbench(models,'Venets comms and recorder','Aurelis-Radio.blend',5.7)
