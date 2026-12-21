"""Orbital Apes • Venets capital projects. Metres, Z up.

From the project root, blender --background --factory-startup --threads 1
--python Art/Venets/Works.py. Outputs are staged in Build/SCUI/VenetsWorks,
so rerunning the art source cannot silently reimport or overwrite the campus.
Sites and paint follow Campus.py. Each extension is local to its host.
"""
from pathlib import Path
import sys
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Optics'))
import Hardware
from Hardware import Body, V, Matrix, X, Y, Z, pi, tau, cos, sin, WORK
Hardware.FBX=WORK/'VenetsWorks'
Hardware.FBX.mkdir(exist_ok=True)

shell,trim,shade,navy='E8E9E400','C7D0D200','40556700','192D4200'
orange,gold,glass,reflection='E1772300','FFAB3000','21547501','508DAD01'
alloy,steel,slate,lamp,red='98A7AC02','60788702','33475502','FFD69A03','FF382104'
sides=(-1,1)


def beam(g,a,b,width,c,depth=None):
    a,b=V(a),V(b)
    arm=b-a
    g.plate((a+b)*.5,(width,depth or width,arm.length),c,
            Z.rotation_difference(arm.normalized()).to_matrix())


def cap(g,x,y,h):
    g.spin((x,y,h),[(.38,0),(.18,.84,steel),(.23,.89,navy),
                     (.23,1.42,red),(0,1.49,red)],10)


def dish(g,point,slant,heading):
    p=V(point)
    g.spin(p,[(2.4,0),(2.4,.4,slate),(1.6,.6,trim),(1.12,3,steel),
              (1.52,3.2,navy),(1.53,3.6,orange),(1.3,4,shell),(0,4.3,alloy)],20)
    n=V((sin(slant)*cos(heading),sin(slant)*sin(heading),cos(slant)))
    rim=p+Z*4.6
    g.spin(rim,[(0,-.8),(1.6,-.52,slate),(3.68,.22,alloy),(4.34,.66,shell),
                (4.38,.83,orange),(4.3,.96,shell),(3.2,.53,shell),
                (2,.24,trim),(1,.1,shell),(0,.03,trim)],24,n)
    g.tube(rim+4.05*n,rim+4.58*n,.46,orange,12)
    g.tube(rim+4.52*n,rim+4.83*n,.24,glass,10)
    r=n.cross(Z).normalized()
    t=n.cross(r)
    for i in range(4):
        axis=r*cos(i*pi/2)+t*sin(i*pi/2)
        g.tube(rim+axis*4.19+n*.86,rim+4.15*n,.084,steel,6)


def tracking(g):
    g.section("Phased receiving cluster • three additional dishes")
    for x,y,z in [(-26,12,17.41),(-10,11,17.41),(21,3.5,13.43)]:
        g.box((x,y,z+.48),(6,6,1.41),trim,.21)
        dish(g,(x,y,z+1.12),.65,-1.45)


def assembly(g):
    g.section("Twin rails • crown service crane")
    for side in sides:
        x=14.26*side
        g.plate((x,1.4,66.1),(2.47,44,2.4),slate)
        g.plate((x,1.4,67.33),(1.45,44,.37),gold)
        g.box((x,-8,68.11),(2.45,8,1.32),navy,.14)
        for j in sides:
            a=(x,-8+3*j,68.21)
            beam(g,a,(x,-8+1.12*j,73.27),1.01,orange)
        g.plate((x,-8,73.21),(2.36,5.81,.68),steel)
        cap(g,x,-8,76.26)
    for j in sides:
        y=-8+2.18*j
        for z in [73.69,76.36]:
            g.plate((0,y,z),(37,.66,.57),orange)
        for k in range(16):
            u,v=-18+k*2.25,-15.75+k*2.25
            h=73.73 if k%2==0 else 76.34
            beam(g,(u,y,h),(v,y,150.07-h),.27,gold)
    g.section("Motor carriage • lookout")
    g.box((-7,-8,76.58),(6.37,5.88,1.31),shade,.11)
    g.box((-6.18,-10.65,78.33),(3.94,2.1,2.52),shell,.15)
    g.plate((-6.18,-10.7,78.52),(4,2.15,1.09),glass)
    g.plate((-6.18,-10.69,79.8),(4.1,2.31,.27),orange)
    for x in (-8.32,-4.17):
        g.tube((x,-9.6,76.68),(x,-6.11,76.68),.61,steel,16)


def pad(g):
    g.section("Water deluge • twin pressure columns")
    for i in sides:
        x,y=i*18,23
        p=V((x,y,.04))
        g.box(p+Z*.46,(11.83,12.72,1.38),slate,.24)
        g.spin(p,[(4.9,1.04),(4.85,2.51,steel),(4.54,2.63,navy),(4.54,6.41,shell),
                  (4.54,7.53,orange),(4.54,18.79,shell),(4.54,20.18,orange),
                  (4.58,20.42,alloy),(4.58,21.08,steel),(4.51,21.44,trim),
                  (4.01,22.17,shell),(2.03,22.98,shell),(0,23.12,trim)],28)
        cap(g,x,y,23.06)
        for h in (4,10,14,18):
            g.belt(4.62,h,.15,alloy,28,p)
        g.tube((x,y-4.74,2),(x,y-4.74,21.14),.32,steel)
        for a in range(12):
            q=p+4.25*V((cos(tau*a/12),sin(tau*a/12),0))
            g.tube(q+Z*21,q+Z*22.87,.066,alloy,6)
        g.belt(4.3,22.87,.12,alloy,24,p)
        for j in sides:
            g.tube((x+.62*j,y-2,1.97),(x+.62*j,y-9+j*.63,1.97),.43,trim)
            g.tube((x+.62*j,y-9+j*.63,1.97),(i*(4+j*.61),y-9+j*.63,1.97),.45,steel)
            g.tube((i*(4+j*.61),y-9+j*.63,1.97),(i*(4+j*.61),5,1.97),.45,alloy)
        for k in range(3):
            g.plate((x-i*(3.25+4*k),y-9,1.18),(1.17,2.76,1.93),orange)


def science(g):
    g.section("Instruments • two clean analysis suites")
    for side in sides:
        x=side*19.51
        for s in sides:
            for t in sides:
                g.plate((x+s*4.86,6.3+t*8.01,10.43),(.93,.88,2.4),trim)
        g.box((x,6.3,12.22),(11.81,18.24,2.5),slate,.29)
        g.plate((x,6.3,13.5),(12.48,18.83,.41),shell)
        g.box((x,6.3,15.4),(11.6,17.49,3.45),shell,.44)
        g.plate((x,6.3,15.4),(11.72,17.6,1.48),glass)
        g.plate((x,6.3,17.04),(12.09,18,.52),orange)
        g.plate((x,6.3,17.39),(12.58,18.38,.3),shell)
        for i in range(6):
            g.plate((x+side*5.91,-2.16+i*3.35,15.54),(.29,.18,2.97),trim)
        for j in range(5):
            g.plate((x-5.01+j*2.47,-2.55,15.63),(.15,.16,2.6),trim)
        for k in range(8):
            g.plate((x,1.1+k*1.72,18.04),(9.46,1.51,.19),glass,Matrix.Rotation(.4,3,'X'))
        g.plate((x,7.1,17.81),(1.32,14.18,.73),steel)
        for k in range(3):
            yy=-1.24+k*1.04
            g.plate((x+side*5.64,yy,10.19),(1.1,.55,6.4),steel)
        cap(g,x,-1.85,17.45)


def control(g):
    g.section("Upper air radar • digital tracking")
    p=V((-8.46,1,9.52))
    g.box(p+Z*.63,(12.54,11.44,1.75),slate,.116)
    for side in sides:
        for i in sides:
            beam(g,p+X*(side*4.4)+Y*(i*4.32),p+Z*7+X*side*3.06+Y*i*3.06,.72,trim)
        beam(g,p+X*side*4.28-Y*4.2,p-X*side*3.22-Y*3.19+Z*6.49,.31,orange)
    path=[(0,5.87),(5.07,5.87,steel),(5.07,6.23,shell),(5.04,7.12,orange),(4.86,7.41,slate)]
    for i in range(1,11):
        t=i*pi/20
        path.append((0 if i==10 else 4.86*cos(t),7.41+4.86*sin(t),shell if i%2 else trim))
    g.spin(p,path,24,smooth=False)
    cap(g,p.x,p.y,p.z+12.22)

def production(g):
    g.section("Precision workshop • sawtooth glazing")
    p=V((-41.54,1,.06))
    g.box(p+Z*.13,(15.47,39,.63),slate,.21)
    g.plate(p+Z*5.27,(14.24,36,9.89),shell)
    g.plate(p+Z*6.61,(14.42,36.03,1.31),glass)
    g.plate(p+Z*8.36,(14.31,36.08,.82),orange)
    for k in range(6):
        y=-13.92+k*6
        g.plate((p.x,y,11.76),(14.6,6.16,.41),alloy,Matrix.Rotation(.47,3,'X'))
        g.plate((p.x,y+2.81,11.58),(14.4,.31,3.05),glass)
        for t in sides:
            g.plate((p.x+t*7.11,y,.46+4.71),(.68,.56,10.11),trim)
            g.face([V((p.x+7.13*t,y-3,10.08)),V((p.x+7.13*t,y+2.91,10.08)),
                    V((p.x+7.13*t,y+2.91,13.16))][::t],shell)
    for s in sides:
        x=p.x+s*3.1
        g.plate((x,-17.07,3.4),(5.09,.48,6.26),shade)
        for k in range(6):
            g.plate((x,-17.34,1.1+k*.91),(4.71,.19,.82),steel)
        g.plate((x,-17.62,6.19),(2.38,.26,.23),lamp)
    g.plate((p.x,-18.52,6.66),(14.43,4.27,.68),slate)


def training(g):
    g.section("Centrifuge training hall • striped drum")
    p=V((43.4,-5,.04))
    g.box(p+Z*.13,(19.9,22.58,.64),steel,.18)
    g.spin(p,[(9,.34),(9,2.16,slate),(8.82,2.24,alloy),(8.8,5.8,shell),
              (9.24,5.92,orange),(9.24,6.48,orange),(8.63,6.52,shell),
              (8.64,9.45,glass),(9.21,9.67,shade),(9.21,10.11,trim),
              (8.64,10.38,shell),(6.1,12.71,shell),(4,13.14,alloy),
              (1,13.52,glass),(0,13.51,trim)],36)
    for i in range(24):
        t=tau*i/24
        v=X*cos(t)+Y*sin(t)
        g.tube(p+v*8.64+Z*6.41,p+v*8.64+Z*9.67,.113,trim,6)
    g.plate(p+Z*4.46+Y*11.37,(10,6.2,8.52),shell)
    g.plate(p+Z*5.84+Y*11.65,(10.13,6.21,1.64),glass)
    g.plate(p+Z*2.88-Y*9.18,(6.52,2.26,4.99),navy)
    g.plate(p+Z*5.14-Y*10.54,(8,4.43,.46),orange)
    for side in sides:
        g.plate(p+Z*2.71+X*(side*3.6)-Y*11.01,(.29,.29,5.04),shell)
        g.plate(p+Z*2.66+X*(side*1.14)-Y*10.4,(2.11,.29,3.74),glass)
    cap(g,p.x,p.y,13.51)


def build():
    for model in [assembly,pad,production,tracking,science,control,training]:
        g=Body("Works"+model.__name__.capitalize())
        model(g)
        assert len(set(tuple(sorted(f)) for f in g.polys))==len(g.polys),g.code
        g.build('')


if __name__=="__main__":
    build()
