"""Orbital Apes • parametric solar arrays and batteries in Blender, metres, +Z to nose."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Optics'))
sys.dont_write_bytecode=True
from Hardware import *


# Author in metres. The solar face of the radial tiles is +X. The S8
# carriers hinge about local Z, normal to the deployed spar along X.
A='1D356D76'
B='253D8071'
C='1930608C'
D='2647808E'
BUS='A4B5CBBD'
CERAMIC='DEE2DB29'
INLAY='121B2D57'

def silicon(g,centre,n,width,height,nx,ny):
    g.section('Cut cells and printed collection rails')
    u=Z.cross(n)
    v=Z
    p=V(centre)
    dx,dy=width/nx,height/ny
    for i in range(nx):
        for j in range(ny):
            x=(i+.5-nx*.5)*dx
            y=(j+.5-ny*.5)*dy
            a=dx*.5-.0013
            b=dy*.5-.0017
            t=min(a,b)*.16
            tile=p+u*x+v*y
            color=[A,B,A,D,C,B,C,A][(i*5+j*3+(i*j%7))%8]
            g.face([tile+u*m+v*w for m,w in ((-a+t,-b),(a-t,-b),(a,-b+t),(a,b-t),
                   (a-t,b),(-a+t,b),(-a,b-t),(-a,-b+t))],color)
            # One printed contact on each cell with a pair of solder pads.
            k=tile+n*.00048
            g.face([k+u*m+v*w for m,w in ((-.00088,-b),(.00088,-b),(.00088,b),(-.00088,b))],BUS)
        p0=p+u*((i+.5-nx*.5)*dx)+n*.00052
        for sign in (-1,1):
            t=p0+Z*sign*(height*.5+.002)
            g.face([t+u*m+v*w for m,w in ((-.003,-.003),(.003,-.003),(.003,.003),(-.003,.003))],GOLD)

def static(code,r,h,w,hc,nx,ny):
    g=Body(code)
    mount(g,r,h)
    g.section('Bipod and ceramic insulators')
    for s in (-1,1):
        for k in (-1,1):
            lo=(-.58*r,s*r*.27,k*h*.23)
            hi=(-.028,s*w*.415,k*h*.39)
            g.tube(lo,hi,.014,STEEL,8)
            g.tube((-.049,s*w*.415,k*h*.39),hi,.019,GOLD,8)
        g.box((-.037,0,s*h*.27),(.023,w*.88,.04),STEEL,.005)
    g.box((-.071,0,0),(.108,w*.38,h*.19),WHITE,.01)
    plugs(g,(-.072,0,-h*.1),w*.29)
    g.section('Thermally isolated edge')
    g.box((-.008,0,0),(.036,w+.034,hc+.034),SILVER,.007)
    g.plate((.012,0,0),(.005,w+.017,hc+.02),BLACK)
    silicon(g,(.0157,0,0),X,w,hc,nx,ny)
    for k in (-1,1):
        for s in (-1,1):
            g.plate((.009,k*(w*.5+.014),s*hc*.421),(.019,.011,.061),AMBER)
        g.plate((.011,0,k*(hc*.5+.015)),(.012,w*.48,.009),BLUE)
        g.plate((-.029,k*w*.38,0),(.006,.011,hc*.91),DARK)
    return g.build('Hardware')

def hub():
    g=Body('S8')
    g.section('Clamp to launcher')
    g.box((-.267,0,0),(.044,.193,.652),STEEL,.013)
    g.box((-.23,0,0),(.046,.22,.599),DARK,.012)
    for s in (-1,1):
        g.box((-.234,0,s*.269),(.087,.245,.093),WHITE,.009)
        g.plate((-.185,0,s*.269),(.012,.194,.038),AMBER)
        for k in (-1,1):
            t=V((-.192,k*.103,s*.269))
            g.tube(t,t+X*.017,.013,BLACK,6)
    g.section('Dual axis housing')
    g.spin(O,[(0,-.249),(.143,-.249,SILVER),(.157,-.235,WHITE),
        (.157,-.198,CREAM),(.151,-.192,STEEL),(.151,-.189,INDIGO),
        (.128,-.18,SILVER),(.096,-.18,BLACK),(.085,-.176,GOLD),
        (.078,-.157,STEEL),(.034,-.157,BLACK),(0,-.157,DARK)],28,X)
    for j in range(12):
        n=Y*cos(tau*j/12)+Z*sin(tau*j/12)
        p=n*.138-X*.19
        g.tube(p,p+X*.007,.0065,COBALT if j%3 else AMBER,6)
    return g.build('Hardware')

def rotor():
    g=Body('S8Rotor')
    g.section('Rotary yoke')
    g.spin(O,[(0,-.197),(.042,-.197,DARK),(.062,-.171,STEEL),
        (.072,-.167,AMBER),(.072,-.155,GOLD),(.066,-.15,SILVER),(0,-.15,DARK)],20,X)
    g.box((-.16,0,0),(.026,.092,1.31),DARK,.005)
    for i in (-1,1):
        g.plate((-.143,0,i*.356),(.008,.066,.585),STEEL)
        g.plate((-.139,0,i*.415),(.004,.031,.311),CREAM)
        g.box((-.138,-.114,i*.665),(.04,.31,.033),STEEL,.004)
        g.plate((-.116,-.114,i*.665),(.006,.279,.019),BLACK)
        g.plate((-.111,-.114,i*.665),(.005,.277,.005),FOIL)
    return g.build('Hardware')

# Wing panels have alternating hinge offsets. At 90 degrees the pairs
# form an accordion with 32 mm pitch along X, with no scaling of parts.
# Opposite edges carry complementary pairs of knuckles at each pivot.
def leaf(sign):
    g=Body('S8A' if sign==1 else 'S8B')
    g.section('Carbon honeycomb')
    g.box((0,0,0),(.485,.012,1.278),STEEL,.0035)
    g.plate((0,.0063,0),(.482,.0018,1.274),INLAY)
    silicon(g,(0,.0078,0),Y,.476,1.26,4,10)
    g.section('Backing tray and return circuit')
    g.plate((0,-.0067,0),(.466,.002,1.247),DARK)
    for k in (-1,1):
        for j in range(5):
            g.plate((k*.121,-.0085,.245*(j-2)),(.216,.0012,.237),C if (j+k)%3 else A)
        g.plate((k*.222,-.009,0),(.006,.0017,1.22),COPPER)
        g.plate((0,-.009,k*.608),(.41,.0017,.009),GOLD)
        g.plate((0,0,k*.634),(.466,.020,.008),SILVER)
    g.plate((0,-.009,0),(.011,.002,1.196),STEEL)
    g.plate((0,-.0103,-.438*sign),(.094,.002,.078),SILVER)
    g.plate((0,-.0116,-.442*sign),(.075,.001,.038),BLUE)
    g.section('Interleaved hinges')
    for edge in (-1,1):
        x=edge*.252
        y=-edge*sign*.016
        for k in (-1,1):
            # Two sockets on the left, single eye and pin on the right.
            z=k*.566
            ends=((-0.076,-.023),(.023,.076)) if edge<0 else ((-.021,.021),)
            for a,b in ends:
                m=(a+b)*.5
                g.plate((edge*.237,y*.47,z+m),(.026,.015,(b-a)*.85),STEEL)
                g.tube((x,y,z+a),(x,y,z+b),.0105,AMBER if edge>0 else SILVER,10)
            if edge>0:
                g.tube((x,y,z-.084),(x,y,z+.084),.0058,GOLD,8)
            else:
                g.plate((edge*.235,.006,k*.40),(.012,.008,.072),BLUE)
        g.plate((edge*.239,0,0),(.006,.019,.911),DARK)
        for k in (-1,1):
            g.plate((edge*.24,0,k*.244),(.0068,.0196,.113),AMBER if k==sign else STEEL)
    return g.build('Hardware')

def shoe():
    g=Body('S8Guide')
    # Moves across the yoke as the first hinge is drawn towards centre.
    for k in (-1,1):
        g.box((-.128,0,k*.653),(.038,.037,.017),AMBER,.005)
        g.tube((-.128,0,k*.651),(-.128,0,k*.479),.006,GOLD,10)
        g.tube((-.128,0,k*.586),(-.128,0,k*.545),.010,BLACK,10)
    return g.build('Hardware')

def battery():
    g=Body('B1')
    mount(g,.18,.54)
    g.section('Sealed case and interlock')
    g.box((-.013,0,0),(.167,.255,.514),BLUE,.012)
    g.box((.063,0,0),(.064,.269,.532),SILVER,.011)
    g.box((.098,0,0),(.016,.257,.518),CERAMIC,.005)
    g.box((.108,0,.052),(.017,.218,.314),STEEL,.004)
    for i in range(9):
        z=.052+(i-4)*.032
        g.plate((.118,0,z),(.011,.197,.025),DARK)
        g.plate((.124,0,z+.003),(.005,.182,.008),INDIGO)
    g.plate((.11,0,-.157),(.011,.166,.057),DARK)
    for j in range(4):
        g.plate((.117,.027*(j-1.5),-.157),(.005,.018,.026),CYAN)
    plugs(g,(.111,0,-.219),.142)
    for k in (-1,1):
        g.plate((.066,k*.132,0),(.029,.012,.384),DARK)
        g.plate((.065,k*.14,.151),(.03,.005,.057),AMBER)
        for i in (-1,1):
            p=V((.098,i*.109,k*.233))
            g.tube(p,p+.017*X,.009,STEEL,6)
            g.tube(p+.017*X,p+.02*X,.004,BLACK,6)
    return g.build('Hardware')

def bank():
    g=Body('B8')
    g.section('Load path and end caps')
    g.spin(O,[(0,-.195),(.58,-.195,DARK),(.66,-.195,SILVER),(.715,-.183,STEEL),
        (.718,-.152,WHITE),(.695,-.143,COBALT),(.671,-.129,BLACK),
        (.671,.129,DARK),(.695,.14,STEEL),(.719,.153,BLUE),(.719,.178,WHITE),
        (.702,.19,SILVER),(.665,.195,STEEL),(.66,.195,BLACK),(.65,.186,DARK),
        (.586,.186,STEEL),(.57,.177,BLACK),(.345,.177,INDIGO),(.32,.186,DARK),
        (.26,.193,SILVER),(.25,.19,BLUE),(.228,.161,STEEL),(0,.161,BLACK)],48)
    g.section('Eight replaceable cassettes')
    for i in range(8):
        a=tau*i/8+pi/8
        m=Matrix.Rotation(a,3,'Z')
        def item(p,d,c,bevel=None):
            if bevel is None:g.plate(m@V(p),d,c,m)
            else:g.box(m@V(p),d,c,bevel,m)
        item((.668,0,0),(.043,.39,.255),BLACK,.005)
        item((.694,0,0),(.015,.373,.237),CREAM,.004)
        item((.702,0,0),(.012,.225,.21),BLUE)
        for j in range(5):
            item((.711,0,j*.036),(.006,.193,.018),INDIGO)
        item((.434,0,.18),(.139,.052,.016),DARK)
        for k in (-1,1):
            item((.705,.147*k,0),(.012,.042,.156),STEEL)
            item((.712,.147*k,.05),(.003,.028,.023),CYAN if k>0 else AMBER)
            p=m@V((.62,k*.135,.183))
            g.tube(p,p+.008*Z,.012,GOLD,8)
    return g.build('Hardware')

# The FBX files only contain the reusable, undeformed rigid parts.
# The same hinge positions and offsets are used by the C# flight model.
def pose(i,t):
    theta=(1-t)*pi*.5
    pitch=.504*cos(theta)+.032*sin(theta)
    return ((-.128+(i+.5)*pitch,0,0),theta if i%2==0 else -theta)
def root_offset(t):
    theta=(1-t)*pi*.5
    return -.252*sin(theta)+.016*cos(theta)
def place(obj,v,a=0):
    obj.location=coords@V(v)
    obj.rotation_euler=(0,0,a)
    return obj
def make():
    tile=static('S1',.22,.92,.376,.852,3,7)
    strip=static('S3',.32,2.32,.548,2.19,5,20)
    pack=battery()
    pack8=bank()
    base=hub()
    pivot=rotor()
    guide=shoe()
    templates=[leaf(1),leaf(-1)]
    parts=[base,pivot,guide]
    for i in range(8):
        if i<2:obj=templates[i]
        else:
            obj=templates[i%2].copy()
            obj.data=templates[i%2].data
            obj.name='S8 panel '+str(i+1)
            sc.collection.objects.link(obj)
        parts.append(obj)
    for i in range(45):
        t=i/44
        # Both sockets agree on the pivot within floating point error.
        for j in range(7):
            a,x=pose(j,t)
            b,y=pose(j+1,t)
            sign=1 if j%2==0 else -1
            q=V(a)+Matrix.Rotation(x,3,'Z')@V((.252,-sign*.016,0))
            r=V(b)+Matrix.Rotation(y,3,'Z')@V((-.252,-sign*.016,0))
            assert (q-r).length<.000002
    # Editable stages of deployment when the .blend is opened.
    for i in range(49):
        time=i/48
        t=time*time*(3-2*time)
        sc.frame_set(i+1)
        place(guide,(0,root_offset(t),0))
        guide.keyframe_insert(data_path='location',frame=i+1)
        for j,obj in enumerate(parts[3:]):
            place(obj,*pose(j,t))
            obj.keyframe_insert(data_path='location',frame=i+1)
            obj.keyframe_insert(data_path='rotation_euler',frame=i+1)
    sc.frame_start=1
    sc.frame_end=49
    sc.frame_set(49)
    place(tile,(-1.2,.35,.3))
    place(strip,(-1.9,.35,0))
    place(pack,(-1.2,.35,-.67))
    place(pack8,(-.84,1.8,-.4))
    return parts+[tile,strip,pack,pack8]

if __name__=='__main__':
    save_workbench(make(),'Solar arrays and batteries','Aurelis-Power.blend',7.9,(.37,1.,-.51))
