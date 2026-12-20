"""Orbital Apes • Venets on Araveya. Exterior architecture, metres, +Z up.

From project root, blender --background --factory-startup --threads 1
--python Art/Venets/Campus.py. The buildings use the live port shader and
the survey axes of Venets.cs. Each FBX is local to its interactive site.
Animated gates, tracking antenna and transporter live in the scene.
"""
from pathlib import Path
import sys
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Optics'))
from Hardware import Body, V, Matrix, X, Y, Z, O, pi, tau, cos, sin, bpy, WORK

# sRGB. Alpha is a surface index in Venets.shader.
SHELL='E8E9E400'
PORCELAIN='F3F4EC00'
BONE='DDDCD300'
TRIM='C7D0D200'
CERAMIC='A7B7C000'
DUSK='7E96A400'
SHADE='40556700'
NIGHT='192D4200'
GASKET='16223100'
BAY='14212A00'
PUMPKIN='E1772300'
RUST='A7441600'
OCHRE='FFAB3000'
RED='AF413300'
INK='18395200'
GLASS='21547501'
PANES='427E9801'
REFLECT='508DAD01'
CAB='294D5D01'
ALLOY='98A7AC02'
STEEL='60788702'
ZINC='B1B9B602'
SLATE='33475502'
LAMP='FFD69A03'
BEACON='FF382104'
ASPHALT='484F5606'
APRON='B3B3A807'
SHADOW='5D626207'
AXES=(-1,1)

def beam(g,a,b,width,c,deep=None):
    a,b=V(a),V(b)
    arm=b-a
    rot=Z.rotation_difference(arm.normalized()).to_matrix()
    g.plate((a+b)*.5,(width,deep or width,arm.length),c,rot)

def rect(g,p,u,v,c):
    p,u,v=V(p),V(u)*.5,V(v)*.5
    g.face([p-u-v,p+u-v,p+u+v,p-u+v],c)

def screen(g,x,y,h,sx,sy,sz,c):
    # Upright cladding. Positive sx faces -Y, positive sy faces +X.
    rect(g,(x,y,h),(sx,sy,0),(0,0,sz),c)

def fence(g,start,stop,n,c=ALLOY):
    a,b=V(start),V(stop)
    for i in range(n+1):
        g.plate(a.lerp(b,i/n)+Z*.515,(.072,.072,1.03),c)
    for h in (.48,1.02):
        beam(g,a+Z*h,b+Z*h,.067,c)

def step(g,p,w,h,n):
    x,y,z=p
    g.plate((x,y,z+h*.5),(w,2.4,h),APRON)
    for i in range(n):
        k=h*(i+1)/n
        at=y-1.34-(n-i-1)*.34
        g.plate((x,at,z+k*.5),(w,.35,k),TRIM)
        if i in (0,n-1):g.plate((x,at-.12,z+k+.01),(w-.15,.05,.024),OCHRE)
    for s in AXES:
        q=x+s*(w/2-.16)
        lo=V((q,y-1.24-n*.34,z+.96))
        hi=V((q,y-1.22,z+.96+h))
        beam(g,lo,hi,.085,STEEL)
        beam(g,hi,(q,y+1,z+.96+h),.085,STEEL)
        for t in (lo,hi,V((q,y+1,z+.96+h))):
            g.plate(t-Z*.45,(.089,.089,.985),STEEL)

def mech(g,p,angle=0):
    # Side inlets, unpainted weather hood, two louvred fans.
    x,y,z=p
    g.plate((x,y,z+.13),(4.9,2.52,.26),SLATE)
    g.plate((x,y,z+.82),(4.64,2.42,1.31),TRIM)
    g.plate((x,y,z+1.49),(4.77,2.51,.1),PORCELAIN)
    for s in AXES:
        screen(g,x,y+1.217*s,z+.85,-3.93*s,0,.91,SHADE)
        for k in (-1,0,1):screen(g,x,y+1.236*s,z+.9+k*.216,-4.04*s,0,.067,ALLOY)
        g.spin((x+1.1*s,y,z+1.55),[(.94,0),(.94,.12,ALLOY),(.795,.132,STEEL),(0,.14,NIGHT)],12)
        g.plate((x+1.1*s,y,z+1.72),(.099,1.66,.08),ZINC)
        g.plate((x+1.1*s,y,z+1.736),(1.66,.098,.066),ZINC)

def weatherpole(g,p,h,colour=ZINC):
    g.spin(p,[(.36,0),(.26,.9,SHADE),(.085,h-.34,colour),(.18,h-.32,GASKET),
              (.18,h,BEACON),(0,h+.075,BEACON)],8)

def complete(g):
    faces=set()
    for f in g.polys:
        key=tuple(sorted(f))
        if key in faces:
            raise ValueError(f"{g.code} duplicate face at {g.v[key[0]]}")
        faces.add(key)
    return g.build('')

def annex(g,name,p,w,d,levels,mark=PUMPKIN,entry=True,plant=True):
    """Sunshades, recessed strip glazing, services and a ventilated roof."""
    x,y,z=p
    g.section(name+' • plinth and screens')
    f=3.92
    h=levels*f+1.6
    g.plate((x,y,z+.48),(w+.11,d+.14,1.08),SHADE)
    g.plate((x,y,z+h*.5+.5),(w-.34,d-.36,h-1),GLASS)
    for k in range(levels):
        v=z+1.67+f*k
        g.plate((x,y,v),(w,d,1.48),SHELL if k else BONE)
        g.plate((x,y,v+.8),(w+.18,d+.18,.135),PORCELAIN)
        g.plate((x,y,v-.82),(w+.055,d+.06,.167),SHADE)
        for side in AXES:
            # Slim reflected areas of sky, with warm lit offices at night.
            screen(g,x,y+side*(d*.5-.16),v+1.695,-(w-.59)*side,0,.135,REFLECT)
            for column in range(1,int(w/3.3)):
                a=x-w*.5+w*column/int(w/3.3)
                if (column+3*k+int(x))%11==0:
                    screen(g,a+1.37,y+side*(d*.5-.159),v+2.01,-2.14*side,0,.39,LAMP)
    g.plate((x,y,z+h-.768),(w+.2,d+.2,1.37),BONE)
    g.plate((x,y,z+h-.171),(w+.35,d+.35,.35),SHELL)
    g.plate((x,y,z+h-1.42),(w+.59,d+.59,.19),SLATE)
    g.plate((x,y,z+h-1.81),(w+.63,d+.63,.631),mark)
    g.plate((x,y,z+h-2.27),(w+1,d+1,.32),PORCELAIN)
    g.plate((x,y,z+h+.035),(w-1.6,d-1.55,.14),CERAMIC)
    for side in AXES:
        for i in range(1,int(w/3.3)):
            a=x-w*.5+w*i/int(w/3.3)
            g.plate((a,y+side*(d*.5-.094),z+h*.5),(.132,.162,h-1),INK)
        for i in range(1,int(d/3.5)):
            b=y-d*.5+d*i/int(d/3.5)
            g.plate((x+side*(w*.5-.11),b,z+h*.5),(.14,.14,h-1),SHADE)
        for s in AXES:
            g.plate((x+side*(w*.5-.73),y+s*(d*.5-.71),z+h*.5+.13),(1.43,1.39,h-.11),SHELL)
        g.plate((x+side*(w*.5-.18),y,z+h+.27),(.29,d,.55),SHELL)
        g.plate((x,y+side*(d*.5-.18),z+h+.26),(w-.36,.28,.53),SHELL)
    if plant:
        g.section(name+' • roof')
        for side in AXES:
            mech(g,(x+side*2.83,y+d*.208,z+h+.11))
        g.plate((x,y-d*.129,z+h+.41),(1.02,d*.46,.61),ALLOY)
        g.plate((x,y-d*.129,z+h+.71),(1.08,d*.47,.11),ZINC)
    if entry:
        g.section(name+' • entrance')
        door=y-d*.5
        g.plate((x,door-.31,z+2.97),(7.22,1.18,4.52),NIGHT)
        for sign in AXES:
            g.plate((x+sign*1.04,door-.94,z+2.61),(1.97,.145,3.34),PANES)
            g.plate((x+sign*.17,door-1.08,z+2.45),(.057,.12,1),ZINC)
            g.plate((x+sign*3.33,door-3.71,z+2.29),(.34,.34,4.49),SHELL)
        g.plate((x,door-1.909,z+4.545),(8.64,4.61,.327),SLATE)
        g.plate((x,door-1.941,z+4.81),(8.81,4.74,.35),SHELL)
        g.plate((x,door-4.28,z+4.658),(8.31,.2,.29),mark)
        g.plate((x,door-3.4,z+4.314),(5.95,.389,.15),LAMP)
        step(g,(x,door-2.06,z),6.34,.83,5)
    return z+h

def stile(g,x,y,z,w,h,top,side):
    # A battered abutment on the front of the assembly tower.
    ring=[]
    for level,scale,shift in ((z,1.,0.),(z+h*.16,.78,.26),(z+h,.39,1.14)):
        q=V((x-side*scale*.72,y+shift,level))
        r=[q+V((a*w*scale,b*scale*top,0)) for a,b in ((-1,-1),(1,-1),(1,1),(-1,1))]
        if ring:
            for j in range(4):
                k=(j+1)%4
                g.face([ring[j],ring[k],r[k],r[j]],PORCELAIN if j==0 else TRIM)
        ring=r
    g.face(r,SHELL)

def highbay():
    g=Body("PortHighBay")
    g.section("01 • primary insulated envelope")
    g.plate((0,1.15,31.11),(44.7,46.6,62.12),BONE)
    g.plate((0,1.3,1.67),(45.49,47.02,3.29),SHADE)
    g.plate((0,.63,58.74),(45.62,48.43,4.17),SHELL)
    g.plate((0,.89,61.08),(45.79,48.86,1.83),PORCELAIN)
    g.plate((0,1.12,57.04),(45.07,47.93,1.28),PUMPKIN)
    g.plate((0,1.17,56.15),(45.16,47.96,.28),RUST)
    g.plate((0,1.18,55.78),(45.62,48.11,.42),PORCELAIN)
    # Back of the gate is almost black. The doors themselves run in Unity.
    g.section("01 • gate throat")
    g.plate((0,-23.32,28.28),(24.01,2.77,56.54),BAY)
    g.plate((0,-23.69,58.42),(30.75,2.07,3.4),BONE)
    g.plate((0,-24.86,56.61),(25.93,2.68,.64),INK)
    g.plate((0,-25.17,60.288),(27.12,1.94,.37),PORCELAIN)
    for i in range(-3,4):
        g.plate((i*3.34,-26.015,56.241),(1.054,.62,.31),LAMP)
    for sign in AXES:
        x=sign
        g.plate((12.3*x,-23.61,28.72),(1.73,2.38,57.39),SHADE)
        g.plate((13.73*x,-23.23,31.09),(1.43,3.7,62.17),SHELL)
        g.plate((16.52*x,-22.79,27.61),(4.05,1.33,55.16),PUMPKIN)
        g.plate((18.94*x,-22.7,27.63),(.68,1.16,55.16),OCHRE)
        for i in range(13):
            screen(g,16.56*x,-23.472,4.28*i+2.14,3.98,0,.046,RUST)
        g.plate((12.34*x,-26.24,29.03),(.41,.394,58.1),ZINC)
        stile(g,14.3*x,-25.19,.01,1.28,19.1,2.385,x)
        g.plate((21.1*x,-22.33,30.834),(1.73,.975,61.549),SHELL)
        g.plate((20.88*x,-22.966,10.37),(2.32,1.461,20.648),BONE)
        # Rear transporter access with a top-hung rain hood.
        g.plate((13.4*x,24.7,27.99),(3.36,2.27,55.91),PORCELAIN)
        g.plate((13.55*x,25.88,27.99),(1.44,.32,55.7),PUMPKIN)
    g.plate((0,24.98,27.95),(23.43,1.03,55.76),SLATE)
    for i in range(26):
        screen(g,0,25.524,i*2.094+1.21,-23.41,0,.16,GASKET)
    g.plate((0,25.43,56.41),(31.53,4.44,.63),SLATE)
    g.plate((0,25.61,56.71),(31.74,4.72,.24),PORCELAIN)

    g.section("01 • clerestory and wind baffles")
    for s in AXES:
        for j in range(9):
            b=-18.801+j*4.82
            tint=SHELL if j%2==0 else PORCELAIN
            g.plate((s*22.47,b,38.38),(.48,4.63,34.21),tint)
            g.plate((s*22.83,b+2.312,38.31),(.951,.185,34.88),TRIM)
            if j in (0,1,6,7,8):
                g.plate((s*22.83,b,41.49),(.52,1.89,27.31),GLASS)
                for k in range(9):
                    screen(g,23.108*s,b,29.81+k*2.96,0,1.91*s,.102,ZINC)
        for j in range(10):
            screen(g,s*22.746,.49,23.27+j*3.41,0,42.01*s,.035,CERAMIC)
        g.plate((22.89*s,0,52.05),(.25,44.82,1.42),PUMPKIN)
        g.plate((22.7*s,0,60.81),(1.03,47.94,.13),STEEL)
    g.section("01 • upper gallery, roof and vents")
    g.box((0,1.28,63.26),(43.41,47.28,3.24),GLASS,.445)
    g.box((0,1.28,65.13),(45.53,49.12,.747),PORCELAIN,.135)
    for i in range(-7,8):
        g.plate((i*2.786,-22.57,63.42),(.18,.65,2.76),TRIM)
    g.box((-1.4,1.97,67.011),(29.716,37.61,3.216),TRIM,.382)
    g.plate((-1.4,1.97,68.54),(30.1,38.06,.24),SHELL)
    for i in AXES:
        g.plate((i*21.66,1.26,65.81),(.31,47.42,.755),BONE)
        for j in range(-2,3):
            g.plate((i*18.71,j*8,65.82),(3.453,6.918,.713),STEEL)
            g.plate((i*18.71,j*8,66.21),(3.24,6.58,.11),CERAMIC)
            for m in (-1,0,1):
                rect(g,(i*18.71+m*.72,j*8,66.29),X*.41,Y*6.14,SLATE)
        weatherpole(g,(21.1*i,-21.72,65.51),5.08)
        weatherpole(g,(21.1*i,24,65.51),4.88)
    g.plate((-.8,4,70.23),(11.3,26.29,3.172),PORCELAIN)
    g.plate((-.8,4,71.5),(11.78,26.62,.49),STEEL)
    for j in range(4):mech(g,(5.97,-11.1+8.07*j,68.68))
    fence(g,(-13.8,-15.99,68.66),(11.77,-15.99,68.66),8)
    annex(g,"01W • instrumentation",(-32.8,1.82,.14),21.63,33.85,5,entry=True)
    annex(g,"01E • integration",(32.87,.42,.14),21.31,36.16,4,entry=False)
    g.section('01E • rolling doors')
    for s in AXES:
        x=32.78+s*4.44
        g.plate((x,-17.74,3.85),(7.2,.37,7.53),SHADE)
        g.plate((x,-18.04,3.59),(6.32,.37,6.86),CERAMIC)
        for k in range(8):
            screen(g,x,-18.242,.64+.78*k,6.21,0,.06,STEEL)
        g.plate((x,-19.45,7.02),(7.81,3.71,.31),STEEL)
        g.plate((x,-21.29,7.009),(7.94,.23,.42),PUMPKIN)
        g.plate((x,-18.67,6.777),(5.01,.31,.16),LAMP)
    return complete(g)

def surveyor(g):
    """Parked uncrewed lifting body. The geometry lives in the hangar only."""
    p=V((1,-17.15,2.77))
    g.section("03 • surveyor lifting body")
    g.spin(p,[(0,-11.1),(.41,-10.8,NIGHT),(.59,-10.41,GASKET),(.69,-10.07,SLATE),(.995,-8.762,PUMPKIN),
        (1.13,-8.19,OCHRE),(1.36,-6.14,PORCELAIN),(1.41,-5.7,INK),(1.61,-2.16,PORCELAIN),
        (1.64,4.85,PORCELAIN),(1.59,6.12,TRIM),(1.42,6.61,PUMPKIN),
        (1.29,7.04,SLATE),(.98,7.25,GASKET),(0,7.21,NIGHT)],20,Y)
    g.spin(p+Z*.976,[(0,-8.6),(.605,-7.28,SLATE),(.95,-5.17,CAB),
        (.95,-4.88,TRIM),(.72,-2.98,PANES),(0,-.8,SHELL)],16,Y)
    g.tube(p+Y*7.13,p+Y*7.67,.875,STEEL,16)
    g.tube(p+Y*7.64,p+Y*7.76,.81,NIGHT,16)
    for s in AXES:
        f=V((s,0,0))
        root=p+f*1.12-Z*.41
        # The lower skin tapers up towards a pair of winglets.
        for a,b,col in ((0,.84,PORCELAIN),(.84,.9,NIGHT),(.9,1,PUMPKIN)):
            def edge(t,back,h):
                return root+f*(12.67*t)+Y*((5.86+1.06*t) if back else (-4.65+9.1*t))+Z*(t*1.29+h)
            top=[edge(a,False,.21),edge(b,False,.026),edge(b,True,.02),edge(a,True,.112)]
            bottom=[edge(a,False,-.17),edge(b,False,-.033),edge(b,True,-.056),edge(a,True,-.095)]
            g.face(top[::s],col)
            g.face(bottom[::-s],TRIM)
            for i in [0,2]:
                j=i+1
                g.face([top[i],bottom[i],bottom[j],top[j]][::s],SLATE)
        q=root+f*12.67+Y*5.01+Z*1.314
        beam(g,q,q+Z*1.67+f*.43+Y*.88,.18,PUMPKIN,1.66)
        g.plate(q+Z*1.68+f*.46+Y*.9,(.14,.72,.127),BEACON if s<0 else LAMP)
        q=p+f*2.9+Y*1.52
        g.spin(q,[(0,-2.39),(.77,-2.46,NIGHT),(.82,-2.68,STEEL),(.96,-2.4,TRIM),(.96,.67,SHELL),
            (.815,3.8,TRIM),(.67,4.03,NIGHT),(.72,4.43,STEEL),(0,4.46,GASKET)],12,Y)
        base=q+Y
        for offset in (-.11,.11):
            a=base+X*offset
            g.face([a,a+Y*3.84,a+Y*4.44+f*1.92+Z*4.67,a+Y*3.289+f*1.92+Z*4.67][::s],DUSK)
            beam(g,a+Y*4.44+f*1.92+Z*4.67,a+Y*3.3+f*1.92+Z*4.67,.21,OCHRE)
        t=q+f*1.17
        foot=V((t.x,t.y,.77))
        beam(g,foot,t,.211,ALLOY)
        for outer in AXES:
            axle=foot+X*.296*outer
            g.tube(axle-X*.199,axle+X*.199,.542,BAY,14)
            g.tube(axle-X*.212,axle+X*.212,.276,ALLOY,10)
        beam(g,foot+Z*.38,t+Y*1.35,.116,ZINC)
        beam(g,foot+Z*.58,q-X*s*.36,.131,STEEL)
    foot=V((p.x,p.y-7.4,.683))
    beam(g,foot,p-Y*7.4,.23,ALLOY)
    beam(g,foot+Z*.35,p-Y*6.124,.113,STEEL)
    g.plate(foot+Z*.75-Y*.158,(.49,.21,.191),LAMP)
    g.tube(foot-X*.18,foot+X*.18,.51,BAY,14)
    g.tube(foot-X*.206,foot+X*.206,.227,ZINC,12)

def hangar():
    g=Body("PortHangar")
    g.section("03 • runway annex and structure")
    g.plate((0,.03,.067),(72,50,.213),APRON)
    g.plate((0,2,.148),(65,43,.155),SHADOW)
    for s in AXES:
        g.plate((s*33.3,0,4.58),(2.47,44,9.3),SHELL)
        g.plate((s*34.54,0,6.83),(.2,43.98,1.62),PUMPKIN)
        g.plate((s*34.57,0,4.73),(.25,43.98,1.83),GLASS)
        g.plate((s*34.66,0,.81),(.27,43.94,1.22),SHADE)
        for j in range(-4,5):g.plate((s*34.63,j*5,4.48),(.47,.37,8.94),TRIM)
    g.plate((0,21.82,5.67),(65.65,1.27,11.19),SHADE)
    g.plate((0,21.08,4.422),(59.87,.52,8.68),DUSK)
    for k in range(-5,6):
        g.plate((k*5.96,20.78,4.55),(.41,.21,8.6),SLATE)
    g.section("03 • standing seam vaulted roof")
    def curve(i,y,bonus=0):
        u=i*pi/32
        return V(((34+bonus)*cos(u),y,9.22+(12.46+bonus)*sin(u)))
    for i in range(32):
        r=i+1
        g.face([curve(r,-22.12),curve(r,22.12),curve(i,22.12),curve(i,-22.12)][::-1],'44729000' if i%2 else '4E789500')
        g.face([curve(i,-22.09,-.76),curve(i,22.12,-.76),curve(r,22.12,-.76),curve(r,-22.09,-.76)][::-1],SHADE)
        for side in AXES:
            y=side*22.28
            g.face([curve(r,y,.71),curve(r,y,-1.19),curve(i,y,-1.19),curve(i,y,.71)][::-side],SHELL)
            beam(g,curve(i,y,.11),curve(r,y,.11),1.59,PORCELAIN)
            for k in range(2):
                start=curve(i,y,-1.07-k*1.473)
                end=curve(r,y,-1.07-k*1.473)
                beam(g,start,end,.24,SLATE)
        beam(g,curve(i,-22.28,.051),curve(i,22.28,.051),.081,CERAMIC)
        for side in AXES:
            y=side*21.66
            # The upper fascia runs all the way to the sill.
            a=curve(i,y,-1.02)
            b=curve(r,y,-1.02)
            c=V((a.x,y,9.02))
            d=V((b.x,y,9.02))
            g.face([c,d,b,a][::side],GLASS if i%4 else PANES)
            if i%2==0:
                beam(g,c-Y*.29,a-Y*.29,.139,ZINC)
        if i in (15,16):
            for j in range(-3,4):
                z=.199
                g.face([curve(r,j*5.76-2.606,z),curve(r,j*5.76+2.606,z),
                        curve(i,j*5.76+2.606,z),curve(i,j*5.76-2.606,z)][::-1],REFLECT)
    for j in range(-2,3):
        for i in range(32):
            y=j*8.2
            beam(g,curve(i,y,.16),curve(i+1,y,.16),.351,TRIM)
            if j in (-2,0,2):
                beam(g,curve(i,y,-1.09),curve(i+1,y,-1.09),.32,STEEL)
        for x in (-19,-12,0,12,19):
            g.plate((x,j*8.2,15.77-abs(x)*.114),(3.2,.381,.13),LAMP)
    g.section("03 • stacked door panels")
    for s in AXES:
        for i in range(4):
            q=s*(19.74+i*3.81)
            yy=-20.99-.37*i
            g.plate((q,yy,4.711),(4.13,.636,8.971),TRIM)
            g.plate((q,yy-.41,7.53),(3.77,.29,1.824),GLASS)
            for j in range(4):
                screen(g,q,yy-.347,1.06+j*1.29,3.83,0,.089,STEEL)
            g.plate((q-1.94*s,yy-.37,4.73),(.13,.153,9.01),SLATE)
        g.box((s*33.72,-21.99,4.788),(2.26,3.52,9.402),SHELL,.263)
        g.plate((s*33.72,-22.13,7.98),(2.33,3.64,1.58),PUMPKIN)
        g.plate((s*34.014,-23.99,9.57),(.896,.65,.36),LAMP)
    g.plate((0,-22.09,9.47),(65.45,1.51,.893),SLATE)
    g.plate((0,-22.92,9.58),(65.42,.19,.64),PORCELAIN)
    g.plate((0,-22.52,13.69),(23.16,.41,3.62),NIGHT)
    for i in range(-3,4):
        g.plate((i*4.18,-22.16,8.962),(2.48,1.408,.22),LAMP)
    surveyor(g)
    return complete(g)

def mast(g,p,h):
    p=V(p)
    ring=[V((cos(t*tau/3),sin(t*tau/3),0)) for t in range(3)]
    def corner(i,j):
        return p+ring[(i+3)%3]*(1.41-.157*j)+Z*(h*j/7)
    for i in range(3):
        beam(g,corner(i,0),corner(i,7),.214,RUST)
        for j in range(7):
            a=corner(i,j)
            b=corner(i+1,j)
            beam(g,a,b,.141,SHELL if j%2 else RED)
            beam(g,a,corner(i+1,j+1),.115,RED if j%2 else SHELL)
            beam(g,b,corner(i,j+1),.08,SHELL if j%2 else RED)
    g.plate(p+Z*h,(1.13,1.1,.19),ALLOY)
    weatherpole(g,p+Z*h,2.1,PORCELAIN)

def control():
    g=Body("PortControl")
    top=annex(g,"02 • flight dynamics",(-11.83,6.51,.13),40.94,28.22,4)
    rear=annex(g,"02 • simulator",(20.61,8.94,.13),21.84,20.41,3,entry=False,mark=INK)
    g.section("02 • antenna farm")
    mast(g,(-24.,.39,top+.13),10.58)
    for x in (-30,-16.3,25.17):
        height=top if x<0 else rear
        weatherpole(g,(x,16,height),4.77)
    for k in range(6):
        g.plate((16.12+k*1.63,5.56,rear+.926),(1.404,7.89,.23),GLASS,Matrix.Rotation(-.16,3,'X'))
    g.section("02 • curved tracking room")
    p=V((3,-10,.12))
    g.spin(p,[(0,0),(13.7,0,SHADOW),(13.7,.78,STEEL),(12.48,1.18,SHADE),
        (12.48,15.77,GLASS),(14.59,16.18,PUMPKIN),(14.59,16.89,PORCELAIN),
        (13.19,16.99,SHELL),(0,16.99,ALLOY)],40)
    for i in range(4):
        h=i*3.86+1.16
        g.spin(p,[(12.38,h),(13.42,h+.2,SLATE),(13.49,h+.76,PORCELAIN),
            (13.42,h+.88,SHELL),(12.41,h+1.03,TRIM)],40)
        g.spin(p,[(12.512,h+1.24),(12.512,h+1.46,REFLECT)],40)
    for i in range(40):
        a=i*tau/40
        g.plate(p+V((12.57*cos(a),12.57*sin(a),8.43)),(.24,.124,14.78),
                ALLOY,Matrix.Rotation(a,3,'Z'))
    g.section("02 • main canopy and lift")
    g.plate((3,-22.59,2.94),(11.87,2.19,4.06),INK)
    g.plate((3,-23.78,2.81),(6.09,.5,3.54),PANES)
    for k in range(-2,3):
        g.plate((3+k*1.51,-24.03,2.69),(.104,.25,3.5),STEEL)
    g.box((3,-24.79,4.96),(16.68,6.23,.73),SHELL,.151)
    g.plate((3,-27.9,4.871),(16.21,.23,.49),PUMPKIN)
    g.plate((3,-27.2,4.53),(12.27,.39,.2),LAMP)
    step(g,(3,-25.1,.12),10.7,.94,5)
    for s in AXES:g.plate((3+7.13*s,-26.91,2.41),(.45,.45,4.57),STEEL)
    return complete(g)

def lab():
    g=Body("PortScience")
    for s in AXES:
        height=annex(g,"04 • sample wing "+str(s),(s*18.77,6.44,.14),15.08,23.18,2,
                     mark=INK,plant=False,entry=True)
        for j in range(3):
            g.plate((s*(15.6+3.1*j),10.62,height+1.16),(2.84,9.133,.272),GLASS,Matrix.Rotation(-.199,3,'X'))
        g.plate((s*18.9,10.44,height+.629),(8.44,.56,1.08),STEEL)
        mech(g,(s*18.62,1.26,height+.12))
    g.section("04 • optical drum")
    p=V((0,-5,0))
    g.spin(p,[(0,.08),(15.37,.08,SHADE),(15.37,1.23,BONE),(13.17,1.34,TRIM),
              (13.17,5.32,SHELL),(14.44,5.44,SLATE),(14.44,6.23,PUMPKIN),
              (13.2,6.4,TRIM),(13.2,9.88,GLASS),(14.05,9.985,CERAMIC),
              (14.02,10.735,PORCELAIN),(12.35,10.75,STEEL),(12.35,13.87,SHELL),
              (13.11,14.01,SHADE),(13.11,14.95,ALLOY),(13.79,15.07,SLATE),
              (13.79,15.51,PORCELAIN),(13.14,15.64,STEEL),(0,15.68,INK)],48)
    for i in range(36):
        a=i*tau/36
        r=V((cos(a),sin(a),0))
        g.plate(p+13.22*r+Z*8.01,(.38,.16,3.6),TRIM,Matrix.Rotation(a,3,'Z'))
        if i%2==0:
            g.plate(p+12.42*r+Z*12.18,(.24,2.36,1.14),DUSK,Matrix.Rotation(a,3,'Z'))
        if i%6==0:
            g.plate(p+13.39*r+Z*3.52,(1.72,.63,5.43),PORCELAIN,Matrix.Rotation(a,3,'Z'))
    g.section("04 • shutter tracks and segmented dome")
    # Stationary dome and tracks for the shutter. Slit facing the sea.
    q=p+Z*15.61
    def point(a,t,r=13):
        return q+V((r*cos(a)*cos(t),r*sin(a)*cos(t),r*sin(t)))
    for i in range(40):
        a=pi*.05*i
        b=pi*.05*(i+1)
        for j in range(10):
            t=j*pi/20
            u=t+pi/20
            pts=[point(a,t),point(b,t),point(b,u)]
            if j<9:pts.append(point(a,u))
            ns=[(pt-q).normalized() for pt in pts]
            g.face(pts,BONE if i%2 else PORCELAIN,ns)
            if i%2==0 and j<9:
                beam(g,point(a,t,13.017),point(a,u,13.017),.053,TRIM)
    for k in range(24):
        t=k*pi/24
        u=t+pi/24
        def slot(angle,x,radius):
            return q+V((x,radius*cos(angle),radius*sin(angle)))
        for x in (-2.03,2.03):
            beam(g,slot(t,x,13.41),slot(u,x,13.41),.644,SLATE)
        g.face([slot(t,-2.,13.25),slot(t,2.,13.25),slot(u,2.,13.25),slot(u,-2.,13.25)][::-1],INK)
        beam(g,slot(t,-.69,13.33),slot(u,-.69,13.33),.19,CERAMIC)
    g.plate((0,-18.48,2.83),(7.13,1.98,3.99),GLASS)
    g.plate((0,-20.47,4.69),(11,4.63,.43),SHELL)
    g.plate((0,-22.76,4.51),(10.67,.27,.273),STEEL)
    g.plate((0,-22.36,4.39),(7.74,.22,.21),LAMP)
    for x in (-3.72,0,3.72):
        g.plate((x,-19.511,2.87),(.21,.32,4.18),STEEL)
    step(g,(0,-20.34,.12),7.21,1.08,6)
    return complete(g)

def rangehouse():
    g=Body("PortRange")
    roof=annex(g,"05 • range control",(0,0,.12),33.82,18.19,2,mark=PUMPKIN,plant=False,entry=True)
    g.section("05 • tower")
    p=V((8,0,roof))
    g.spin(p,[(3.45,0),(3.61,6.38,TRIM),(4.17,6.65,PUMPKIN),(4.45,7.22,SHELL),
              (6.74,7.91,SHADE),(6.74,8.66,SHELL),(5.15,8.67,ALLOY),(6.12,12.77,GLASS),
              (6.61,12.81,SLATE),(6.75,13.58,PORCELAIN),(5.69,13.785,TRIM),(0,13.79,CERAMIC)],12,smooth=False)
    for k in range(12):
        t=k*pi/6
        v=V((cos(t),sin(t),0))
        beam(g,p+5.161*v+8.64*Z,p+6.127*v+12.813*Z,.141,ZINC)
        u=t+pi/6
        r=V((cos(u),sin(u),0))
        beam(g,p+6.663*v+Z*9.64,p+6.663*r+Z*9.64,.075,ALLOY)
        g.plate(p+6.667*v+Z*9.014,(.074,.074,1.322),STEEL)
    g.tube(p+13.65*Z,p+15.97*Z,1.743,SHADE,12)
    g.plate(p+15.977*Z,(7.21,.89,1.22),SHELL)
    weatherpole(g,(-10,-5,roof),6.91)
    mast(g,(-13,5,roof),10)
    mech(g,(-5,.61,roof+.13))
    return complete(g)

def fuelpark():
    g=Body("PortService")
    # Bits 4..7 name the whole obstacle, bits 0..3 retain its surface.
    # The camera can look past one mast without clipping the others or
    # the apron. Order matches Venets.ClearPadView in the game.
    count=0
    def obstacle(start):
        nonlocal count
        count+=1
        assert start<len(g.paint) and count<=8
        for k in range(start,len(g.paint)):
            r,gc,b,a=g.paint[k]
            assert 0<=a*255<16
            g.paint[k]=(r,gc,b,a+16*count/255)

    g.section("06 • perimeter reservoirs")
    for x,y,r in ((-40,20,6.11),(-38,-27,4.43),(39,18,4.85)):
        p=V((x,y,.17))
        g.box(p-Z*.49,(r*3.25,r*3.23,1.66),APRON,.394)
        g.plate(p+Z*.38,(r*3.03,r*3.025,.112),SHADOW)
        first=len(g.paint)
        a=p+Z*(r+.708)
        for k in range(8):
            t=tau*k/8
            f=V((cos(t),sin(t),0))
            b=a+f*r*.79
            g.plate((b.x,b.y,.79),(.91,1.1,.61),BONE)
            g.plate((b.x,b.y,(a.z+1.)*.5),(.43,.64,a.z-.94),STEEL,Matrix.Rotation(t,3,'Z'))
            g.plate((b.x,b.y,1.35),(.46,.69,.76),PUMPKIN,Matrix.Rotation(t,3,'Z'))
        rings=[(0,-r)]+[(r*sin(k*pi/16),-r*cos(k*pi/16),SHELL if k<9 else PORCELAIN) for k in range(1,16)]
        g.spin(a,rings+[(0,r,BONE)],24)
        g.belt(r*1.012,a.z,.232,STEEL,24,p=V((x,y,0)))
        g.belt(r*1.008,a.z+.476,.427,PUMPKIN,24,p=V((x,y,0)))
        g.tube(a+Z*(r-.04),a+Z*(r+.57),1.01,STEEL,12)
        g.tube(a+Z*(r+.57),a+Z*(r+1.51),.31,TRIM,8)
        g.plate(a+Z*(r+1.618),(.36,.34,.31),BEACON)
        side=1 if x<0 else -1
        g.plate(a-X*side*(r+.43)+Z*.06,(1.637,2.831,.36),SLATE)
        for j in AXES:
            g.plate(a-X*side*(r+.86)+Y*j*.49-Z*(a.z*.48),(.155,.151,a.z),ALLOY)
        for k in range(int(r/.416)+1):
            g.plate(a-X*side*(r+.86)-Z*(.46+k*.414),(.141,1.14,.083),OCHRE)
        for j in range(2):
            b=V((x+side*(r+1.2),y+j*.61,1.19))
            g.tube(b,V((b.x,b.y,a.z)),.206,ZINC,8)
            g.tube(b+Z*(a.z-b.z),a+.1*Z+Y*(j*.61),.22,STEEL,8)
        obstacle(first)
    # Separate servicing and electrical plant, on the south-east service lot.
    g.section("06 • pump house and roll-up doors")
    x,y=37.42,-27.69
    g.plate((x,y,.41),(10.95,8.48,.67),APRON)
    first=len(g.paint)
    g.plate((x,y,3.54),(10.56,8.15,5.74),BONE)
    g.plate((x,y,5.442),(10.67,8.26,.81),PUMPKIN)
    g.plate((x,y,6.42),(11.3,8.72,.24),SLATE)
    g.plate((x,y,6.63),(11.24,8.69,.2),SHELL)
    for s in AXES:
        gate=x+s*2.53
        g.plate((gate,y+4.13,2.52),(4.13,.37,4.56),NIGHT)
        g.plate((gate,y+4.34,2.42),(3.68,.09,4.038),STEEL)
        for k in range(6):
            g.plate((gate,y+4.4,1.14+.59*k),(3.69,.082,.061),ALLOY)
        g.plate((gate,y+4.68,4.87),(4.36,1.239,.199),SLATE)
        g.plate((gate,y+4.88,4.752),(2.39,.21,.08),LAMP)
        g.plate((gate+s*2.22,y+5.012,1.12),(.28,.28,1.84),OCHRE)
        for k in range(3):
            g.plate((x+s*5.31,y+2.18*k-2.44,2.54),(.24,1.54,2.67),SHADE)
            for j in range(3):
                g.plate((x+s*5.46,y+2.18*k-2.44,1.95+j*.691),(.138,1.44,.14),ALLOY)
        mech(g,(x+s*2.4,y+.63,6.731))
    weatherpole(g,(x+4.16,y-3.17,6.72),4.13)
    obstacle(first)
    g.section("06 • launch enclosure")
    # Keep a clear front approach. Protection poles stay outside the channel.
    for i in AXES:
        for j in AXES:
            x=i*27.74
            y=j*31.61
            g.plate((x,y,.73),(4.34,4.31,1.32),APRON)
            first=len(g.paint)
            mast(g,(x,y,1.4),20.31)
            g.tube((x,y,21.6),(x,y,35.61),.137,ZINC,8)
            g.tube((x,y,35.37),(x,y,35.89),.292,BEACON,8)
            g.plate((x-i*1.32,y,18.43),(2.93,2.75,.34),ALLOY)
            g.plate((x-i*2.67,y,18.95),(.41,2.89,1.25),NIGHT)
            for k in range(5):
                g.plate((x-i*2.95,y+1.1-.55*k,18.94),(.28,.432,.987),LAMP,Matrix.Rotation(.66*i,3,'Y'))
            obstacle(first)
    assert count==8
    return complete(g)

def shuttle():
    g=Body("PortTug")
    g.section("07 • cryogenic tender")
    g.plate((0,.29,.61),(2.36,8.52,.47),SLATE)
    g.plate((0,-2.636,1.19),(2.61,2.41,.783),PUMPKIN)
    g.box((0,-2.604,2.107),(2.527,2.37,1.209),CAB,.156)
    g.plate((0,-2.603,2.789),(2.658,2.489,.254),BONE)
    g.plate((0,-2.871,2.971),(1.282,.391,.211),OCHRE)
    g.plate((0,-3.873,.806),(2.547,.421,.38),NIGHT)
    g.spin((0,-1.23,1.811),[(0,-.015),(.93,.05,STEEL),(1.132,.42,SHELL),
        (1.132,5.21,BONE),(1.04,5.37,ALLOY),(0,5.49,TRIM)],16,Y)
    for k in range(2):
        g.tube((0,.01+k*2.45,1.81),(0,.22+k*2.45,1.81),1.155,PUMPKIN,16,False)
    for i in AXES:
        g.plate((i*1.069,-4.063,1.231),(.38,.12,.19),LAMP)
        g.plate((i*1.18,-2.89,2.1),(.122,.129,1.167),SHELL)
        for y in (-2.506,2.258,3.519):
            g.tube((.88*i,y,.543),(1.365*i,y,.543),.544,GASKET,12)
            g.tube((1.36*i,y,.543),(1.393*i,y,.543),.32,ALLOY,10)
    return complete(g)

def arrange(obj,x,y,h,angle):
    obj.location=(-x,-y,h)
    obj.rotation_euler.z=-angle*pi/180
    obj["survey"]="Venets • local metres"
    obj["finish"]="vertex sRGB + Venets shader surface code"
    obj.data.update()

arrange(highbay(),0,0,0,18)
arrange(control(),-132,14,5,-24)
arrange(lab(),112,-93,-4,-28)
arrange(hangar(),-57,-126,-3,21)
arrange(rangehouse(),174,67,-3,-16)
arrange(fuelpark(),316,344,-8,0)
arrange(shuttle(),-32,-54,0,-90)
bpy.context.view_layer.update()
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            for space in area.spaces:
                if space.type=='VIEW_3D':
                    space.shading.color_type='VERTEX'
                    space.shading.show_cavity=True
                    space.overlay.show_overlays=False
                    space.region_3d.view_distance=323
                    space.region_3d.view_location=(10,20,15)
                    space.region_3d.view_rotation=V((.47,-1.41,-.64)).to_track_quat('-Z','Y')
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(WORK/'Aurelis-Campus.blend'),compress=True)
