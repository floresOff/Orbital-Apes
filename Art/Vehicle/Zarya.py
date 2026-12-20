"""Orbital Apes • C1 Zarya | metres, centre of the primary assembly at zero.
Blender +Z up, +X towards the hatch. See Hardware.py for Unity conversion.
"""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Optics'))
sys.dont_write_bytecode=True
from Hardware import *

CARBON='23314989'
WEAVE='17233991'
TILE='3743586A'
TILES=('34425882','2F405877','36496179','3744577A','2A3B547B')
MARK='12264366'
RYE='E9AE3A5A'
CHALK='CCD8E42D'
AQUA='0CEDFF14'
SEA='2948709D'
INDIUM='90B3DADD'
GASKET='0D172727'
WINDOW='103456C3'
STORM='213E65AC'
INK='0C173442'
RADS=pi/180
HATCH=33
BASE=-.580
LINTEL=.535


def rim(z):return .98-.265*(z+.89)
def radial(angle):
    a=angle*RADS
    return V((cos(a),sin(a),0))


def ring(g,path,n=72):g.spin(O,path,n,Z)
def skin(a,z,d=0):return radial(a)*(rim(z)+d)+Z*z
def normal(a):return (radial(a)+Z*.265).normalized()


def panel(g,u,v,h,k,d,c,*,mark=False,wall=False):
    # Four edges follow the same radial profile as the pressure shell.
    n=max(1,math.ceil((v-u)/4))
    for j in range(n):
        a,b=[u+(v-u)*f/n for f in (j,j+1)]
        quad=[skin(a,h,d),skin(b,h,d),skin(b,k,d),skin(a,k,d)]
        normals=[normal(a),normal(b),normal(b),normal(a)]
        if wall:
            g.face(quad[::-1],c,[-x for x in normals[::-1]])
        else:g.face(quad,c,normals)
        if mark:
            # Mirror the decal for the left-handed launch frame in Unity.
            lo,hi=4+1-j/n,4+1-(j+1)/n
            g.uv[-4:]=[(lo,0),(hi,0),(hi,1),(lo,1)]


def screw(g,a,z,d,r=.013):
    p=skin(a,z,d)
    g.tube(p,p+normal(a)*.010,r,STEEL,6)


def bead(g,u,v,h,k,d,c,width):
    # Shell-following rounded gasket. Arc lengths change with the taper.
    def vtx(a,z):return skin(a,z,d)
    for z in [h,k]:
        n=math.ceil((v-u)/5)
        for i in range(n):
            g.tube(vtx(u+(v-u)*i/n,z),vtx(u+(v-u)*(i+1)/n,z),width,c,6,False)
    for a in [u,v]:g.tube(vtx(a,h),vtx(a,k),width,c,8)


def outside(g,u,v,h,k):
    outline=[(u,h),(v,h),(v,k),(u,k)]
    for j,(a,z) in enumerate(outline):
        b,t=outline[(j+1)%4]
        n=max(1,math.ceil(abs(b-a)/3))
        for i in range(n):
            def at(s,d):return skin(a+(b-a)*s/n,z+(t-z)*s/n,d)
            g.face([at(i,-.079),at(i+1,-.079),at(i+1,.014),at(i,.014)],STEEL)


def glass(g,a,h=.06,k=.527,width=19):
    for inset,height,offset,colour in [
            (0,.00,.024,GASKET),(.73,.006,.035,STEEL),(1.2,.012,.038,SILVER),
            (2.1,.023,.042,GASKET),(2.72,.035,.038,WINDOW)]:
        w=width*.5-inset
        panel(g,a-w,a+w,h+height,k-height,offset,colour)
    bead(g,a-width*.5+1.5,a+width*.5-1.5,h+.013,k-.013,.046,SILVER,.012)
    panel(g,a-width*.5+2.7,a+width*.5-2.7,k-.096,k-.038,.044,SEA)
    panel(g,a-width*.5+2.7,a+width*.5-2.7,h+.036,h+.061,.045,STORM)
    for d in (-1,1):
        for z in [h+.015,k-.015]:screw(g,a+d*(width*.5-.34),z,.041,.009)


def grab(g,a,h,k,c):
    lower,upper=skin(a,h,.012),skin(a,k,.012)
    n=normal(a)
    for p in (lower,upper):
        g.tube(p,p+n*.035,.039,STEEL,10)
        g.tube(p+n*.034,p+n*.108,.018,DARK,10)
    g.tube(lower+n*.105,upper+n*.105,.019,c,10)
    g.tube(lower+n*.105+Z*.02,upper+n*.105-Z*.02,.0205,c,10)


def shoulders(g):
    g.section("Upper housing and collar")
    ring(g,[(.522,.79),(.53,.81,SILVER),(.514,.846,INDIGO),(.504,.861,STEEL),
            (.54,.882,COBALT),(.546,1.102,BLUE),(.553,1.11,DARK),(.554,1.142,SILVER),
            (.537,1.153,GASKET),(.537,1.212,WHITE),(.532,1.237,DARK),
            (.496,1.25,STEEL),(.414,1.25,SILVER),(.398,1.235,DARK),(0,1.235,INDIGO)])
    for i in range(24):
        a=i*15
        f=Matrix.Rotation(a*RADS,3,'Z')
        g.plate(radial(a)*.544+Z*.979,(.013,.115,.203),COBALT if i%6!=0 else INDIGO,f)
        if not i%3:
            q=radial(a)*.527+Z*.982
            g.spin(q,[(.043,.014),(.044,.033,INDIGO),(.038,.044,STEEL),
                      (.03,.046,DARK),(.024,.043,WHITE),(0,.049,AQUA)],12,radial(a))
        if not i%2:g.tube(radial(a)*.508+Z*1.229,radial(a)*.508+Z*1.249,.017,STEEL,6)


def base(g):
    g.section("Rim")
    ring(g,[(0,-1.25),(.78,-1.25,GASKET),(.916,-1.214,TILE),(.981,-1.17,CARBON),
            (.997,-1.147,STEEL),(.997,-1.06,WEAVE),(.99,-1.059,STEEL),(.99,-1.031,CARBON),
            (.998,-1.026,SILVER),(.998,-.955,STEEL),(.982,-.948,SILVER),(.982,-.926,CARBON),
            (.993,-.916,GOLD),(.993,-.884,AMBER),(.981,-.877,DARK)],80)
    for i in range(40):
        a=9*i
        f=Matrix.Rotation(a*RADS,3,'Z')
        g.plate(radial(a)*1.0-Z*1.11,(.015,.137,.071),TILES[(i*2)%5],f)
        if i%2:continue
        g.plate(radial(a)*1.0-Z*.992,(.014,.098,.053),CARBON,f)
        g.tube(radial(a)*1.005-Z*.992,radial(a)*1.02-Z*.992,.019,SILVER,6)
    ring(g,[(0,-.851),(.917,-.851,INDIGO),(.929,-.815,STEEL),(.918,-.781,INK),(0,-.781,CARBON)])
    ring(g,[(0,.785),(.464,.785,CARBON),(.503,.802,DARK),(.522,.815,DARK)])


def lamp(g,a,z):
    p=skin(a,z,.022)
    n=normal(a)
    g.spin(p,[(0,-.012),(.087,-.012,WEAVE),(.089,.026,SILVER),(.077,.037,INDIGO),
              (.06,.043,BLACK),(.051,.037,AQUA),(.035,.05,AQUA),(0,.052,AQUA)],16,n)

def wall(g):
    g.section("Zarya")
    # Leave an actual opening through the pressure hull, even with no door.
    for a,b,z,t in ((HATCH,360-HATCH,-.89,.81),(-HATCH,HATCH,-.89,BASE),(-HATCH,HATCH,LINTEL,.81)):
        panel(g,a,b,z,t,-.001,WEAVE)
        panel(g,a,b,z,t,-.077,INK,wall=True)
    outside(g,-HATCH,HATCH,BASE,LINTEL)
    # Thin dark gaps between independently curved ablative tiles.
    for j in range(10):
        z=-.879+j*.1307
        a,b=(-180,180) if z+.1307<=BASE else (HATCH,360-HATCH)
        spread=12 if j%2==0 else 15
        c=a
        i=0
        while c<b-.5:
            stop=min(b,c+spread)
            panel(g,c+.16,stop-.16,z+.002,z+.127,.008,TILES[(j*3+i*7)%len(TILES)])
            c=stop
            i+=1
    panel(g,HATCH,360-HATCH,.43,LINTEL,.009,CARBON)
    panel(g,HATCH,360-HATCH,.547,.79,.008,CHALK)
    panel(g,-HATCH,HATCH,.547,.79,.008,WHITE)
    panel(g,0,360,.74,.767,.016,AMBER)
    panel(g,0,360,.547,.581,.014,BLUE)
    for i in range(12):
        u=i*30
        for a in (u-12,u+12):screw(g,a,.708,.02,.012)
    for a in (57,303,145,215):
        glass(g,a,-.015,.475,26 if a in (57,303) else 21)
    # Mark plates are parametric rather than mapped lettering on the hull.
    for a in (94,180,266):
        panel(g,a-16,a+16,-.199,.285,.015,WEAVE)
        panel(g,a-15,a+15,-.172,.25,.021,CARBON)
        panel(g,a-14,a+14,-.152,.218,.028,MARK,mark=True)
        for t in (a-13,a+13):
            for z in (-.162,.24):screw(g,t,z,.029,.008)
        panel(g,a-10,a+6,-.19,-.177,.032,AMBER)

    # Recessed service doors, mirrored short vents and rescue rails.
    for i in range(6):
        a=30+i*60
        if a<48 or a>312:continue
        panel(g,a-10,a+10,-.732,-.366,.021,GASKET)
        panel(g,a-9.2,a+9.2,-.719,-.381,.031,STEEL)
        panel(g,a-8.3,a+8.3,-.699,-.401,.037,TILE)
        for j in range(5):
            q=-.66+j*.045
            panel(g,a-6.7,a+6.7,q,q+.021,.044,INK)
        panel(g,a-5,a-2,-.45,-.427,.046,AMBER)
        panel(g,a-1,a+5,-.45,-.427,.046,SILVER)
    for a in (37,323):
        grab(g,a,-.329,.268,AMBER)
        panel(g,a-1,a+1,-.563,-.452,.023,WHITE)
    for a in (45,135,225,315):
        lamp(g,a,-.515)
    for a in (120,240):
        grab(g,a,-.102,.304,SILVER)
    for a in (0,90,180,270):
        for i in range(5):
            panel(g,a-7+i*2.85,a-5+i*2.85,.615,.686,.019,STORM if i!=4 else AMBER)

    # Pressure frame on the body. Handrail centres are known points to EVA.
    bead(g,-34,34,BASE-.018,LINTEL+.017,.035,SILVER,.019)
    for a in (-34,34):
        for i in range(7):screw(g,a,BASE+.054+.168*i,.053,.011)
    for z in (BASE-.072,BASE-.205):
        a=skin(0,z,.006)
        g.plate(a+X*.063,(.186,.421,.032),DARK)
        for i in range(7):g.plate(a+X*.113+Y*(i-3)*.056+Z*.018,(.074,.042,.011),SILVER)
        g.plate(a+X*.157,(.016,.428,.035),RYE)
    g.section("Interior")
    # Tread plate and seat remain visible through the hatch.
    g.spin((0,0,BASE-.025),[(0,-.021),(.73,-.021,CARBON),(.73,.005,TILE),(0,.005,DARK)],40)
    g.box((-.168,0,-.416),(.497,.555,.266),DARK,.048)
    g.box((-.162,0,-.264),(.499,.528,.09),BLUE,.036)
    g.box((-.379,0,.029),(.119,.51,.629),INDIGO,.036)
    for t in (-1,1):
        g.box((-.138,t*.269,-.17),(.442,.072,.164),DARK,.027)
        g.plate((.02,t*.269,-.084),(.094,.071,.016),AMBER)
        g.tube((-.429,t*.22,-.258),(-.429,t*.22,.349),.035,SILVER)
    g.box((-.374,0,.373),(.134,.347,.19),CARBON,.046)
    for j in range(7):
        g.plate((-.311,0,-.211+j*.075),(.045,.393,.061),SEA)
    for a in (40,320):
        g.tube(skin(a,BASE+.03,-.101),skin(a,LINTEL-.03,-.101),.022,AQUA)


def hatch(g):
    g.section("Hatch")
    # Side-hinged pressure door. Hinge at the left when viewed from outside.
    for offset,c in ((-.058,INK),(.021,WEAVE)):
        panel(g,-32.84,32.84,BASE+.006,LINTEL-.006,offset,c,wall=offset<0)
    outside(g,-32.84,32.84,BASE+.006,LINTEL-.006)
    panel(g,-32,32,BASE+.016,LINTEL-.016,.028,CHALK)
    panel(g,-30.68,30.68,BASE+.035,LINTEL-.035,.034,DARK)
    panel(g,-29.4,29.4,BASE+.056,LINTEL-.056,.039,TILE)
    bead(g,-28.6,28.6,BASE+.062,LINTEL-.062,.052,SILVER,.008)
    # Deep stepped trapezoidal viewport.
    for w,h,k,d,c in ((19.2,-.028,.418,.051,GASKET),(18.3,-.013,.406,.06,STEEL),
                      (17.2,.006,.392,.067,INDIUM),(16,.024,.371,.069,INK),(14.6,.044,.351,.07,GLASS)):
        panel(g,-w,w,h,k,d,c)
    panel(g,-14.5,14.5,.278,.349,.075,STORM)
    for a in (-18,18):
        for z in (.016,.205,.384):screw(g,a,z,.073,.012)
    for a in (-32.4,32.4):
        for z in (-.411,.304):
            p=skin(a,z,.046)
            axis=(Z-radial(a)*.265).normalized()
            g.tube(p-axis*.083,p+axis*.083,.028,SILVER,12)
            g.tube(p-axis*.058,p+axis*.058,.033,BLUE if a<0 else RYE,12)
    panel(g,-25,25,-.469,-.414,.044,AMBER)
    for j in range(8):
        panel(g,-24+j*6.2,-21+j*6.2,-.46,-.418,.049,WEAVE)
    p=skin(0,-.24,.037)
    n=normal(0)
    g.spin(p,[(0,0),(.108,0,DARK),(.108,.025,SILVER),(.091,.027,GASKET),(.061,.047,RUBY),
              (.035,.052,AMBER),(0,.055,GOLD)],24,n)
    g.tube(p+n*.068-Y*.125,p+n*.068+Y*.125,.023,AMBER,10)
    for i in (-1,1):
        a=i*20
        panel(g,a-3.3,a+3.3,-.279,-.148,.051,INK)
        for j in range(3):
            h=-.261+.037*j
            panel(g,a-2.4,a+2.4,h,h+.021,.056,AQUA if j==2 else STEEL)
    for a in (-21,21):
        g.tube(skin(a,-.42,-.084),skin(a,.41,-.084),.025,SILVER)


hull=Body('C1')
base(hull)
shoulders(hull)
wall(hull)
cap=hull.build('Hardware')
door=Body('DoorC1')
hatch(door)
lid=door.build('Hardware')
for m in (cap,lid):
    assert all(abs(q.co.z)<=1.2501 and q.co.x**2+q.co.y**2<1.17**2 for q in m.data.vertices)
save_workbench([cap,lid],"Venets • Zarya",'Aurelis-Zarya.blend',4.4,(2.3,.96,-.417))
