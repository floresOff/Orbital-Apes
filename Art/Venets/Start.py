"""Orbital Apes • Venets launch site A, Blender 5, metres, +Z up.

Run from the root with blender --background --factory-startup --threads 1
--python Art/Venets/Start.py . Four rigid modules share a single finish in
the game. The master has linked landings, two umbilicals and the supply yard.
Unity fits those pieces around the actual craft. No collision or flight data.
"""
from pathlib import Path
import sys
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Optics'))
from Hardware import Body, V, Matrix, X, Y, Z, O, pi, tau, cos, sin, bpy, WORK

# RGB in sRGB. Alpha 0..6 selects the finish in PadSteel.
BLUE='294A6200'
FRAME='34465700'
SEAM='17263300'
SHOE='202E3C02'
PEARL='D6D9D100'
CERAMIC='B2BCBE00'
RED='B34B2900'
OCHRE='C97D2200'
GOLD='F3B34500'
STEEL='7A899402'
ZINC='A4B3BE02'
BARE='50627302'
CEMENT='93999801'
WHITE='F1F1E800'
LAMP='FFDDA103'
ALARM='FF422604'
PORT='19406005'
GO='45EBD006'
STEP=4.75
X0=-10.64
HINGE=-7.65

def beam(g,a,b,width,c,deep=None):
    a,b=V(a),V(b)
    rot=Z.rotation_difference((b-a).normalized()).to_matrix()
    g.plate((a+b)*.5,(width,deep or width,(b-a).length),c,rot)

def handrail(g,a,b,n,c=GOLD):
    a,b=V(a),V(b)
    for i in range(n+1):
        p=a.lerp(b,i/n)
        g.plate(p+Z*.48,(.046,.046,.99),c)
    for h in (.46,.974):
        beam(g,a+Z*h,b+Z*h,.046,c)

def elbow(g,p,u,v,radius,bore,c):
    # A bent length of pipe with socket collars at each end.
    p=V(p)
    g.tube(p-radius*u,p-radius*.43*u,bore,c,caps=False)
    g.tube(p-radius*.43*u,p+radius*.43*v,bore,c,caps=False)
    g.tube(p+radius*.43*v,p+radius*v,bore,c,caps=False)
    for axis in (-u,v):
        g.tube(p+axis*radius*.82,p+axis*radius*1.03,bore*1.16,BARE)

def checked(g):
    faces=set()
    for f in g.polys:
        key=tuple(sorted(f))
        if key in faces:
            raise ValueError(f"{g.code} duplicate face at {g.v[key[0]]}")
        faces.add(key)
    return g.build('')

def storey():
    g=Body("PadStorey")
    g.section("Portal frame and heavy bearing plates")
    for x in (-1.84,1.84):
        for y in (-1.82,1.82):
            g.plate((x,y,STEP*.5),(.27,.29,STEP),FRAME)
            g.plate((x,y*1.092,STEP*.5),(.33,.062,STEP),CERAMIC)
            g.plate((x,y,.27),(.414,.43,.28),BARE)
        for i in range(2):
            s=(-1)**i
            if x<0 or i:
                beam(g,(x,-s*1.74,.35+i*2.15),(x,s*1.74,2.50+i*2.15),.13,STEEL)
    # Room to pass from the stair tower to the hinged arm at +X.
    for y in (-1.82,1.82):
        beam(g,(-1.77,y,.2),(1.77,y,4.62),.205,FRAME)
        beam(g,(1.77,y,.2),(-1.77,y,4.62),.163,BARE)
        g.plate((0,y,2.41),(.42,.28,.45),STEEL)
        g.plate((0,y*1.075,4.37),(3.74,.084,.26),BLUE)
    g.section("Landing and exchange head")
    for s in (-1,1):
        g.plate((1.66*s,0,-.116),(1.15,4.64,.232),FRAME)
        g.plate((0,1.87*s,-.116),(2.17,.9,.232),FRAME)
        g.plate((1.64*s,0,-.276),(.95,4.37,.096),SEAM)
    g.plate((2.44,0,-.12),(.94,1.87,.24),STEEL)
    g.tube((2.99,0,-.7),(2.99,0,.61),.259,SHOE,12)
    g.tube((2.99,0,-.33),(2.99,0,-.19),.316,OCHRE,12)
    for y in (-2.32,2.32):
        g.plate((0,y,-.101),(4.46,.11,.25),RED)
        g.plate((0,y*1.024,-.042),(4.42,.06,.085),GOLD)
        handrail(g,(-2.16,y,0),(2.16,y,0),4)
        g.plate((1.21,y*.87,-.264),(1.06,.25,.081),LAMP)
    g.section("Switchback stairs")
    for i in range(2):
        s=(-1)**i
        x=-.55+i*1.04
        h=STEP*i*.5
        a,b=V((x,-1.36*s,h)),V((x,1.36*s,h+STEP*.5))
        for k in range(12):
            g.plate(a.lerp(b,(k+.65)/12),(.926,.253,.061),ZINC)
        for side in (-.375,.375):
            beam(g,a+X*side-Z*.09,b+X*side-Z*.09,.114,BARE)
        handrail(g,a-X*(s*.46),b-X*(s*.46),3)
    g.plate((0,1.505,2.32),(2.28,.615,.108),STEEL)
    g.section("Insulated lines and lift rails")
    for i,x in enumerate((-1.4,-.78,-.32)):
        p=V((x,-2.61,0))
        r=(.217,.142,.094)[i]
        g.tube(p,p+Z*STEP,r,PEARL if i!=1 else ZINC,10,False)
        for z in (.32,3.54):
            g.tube(p+Z*z,p+Z*(z+.108),r+.052,BARE if i else OCHRE,10,False)
    for y in (-.87,.87):
        g.plate((-2.28,y,STEP*.5),(.37,.121,STEP),OCHRE)
        g.plate((-2.48,y,STEP*.5),(.043,.18,STEP),ZINC)
    for z in (.25,3.5):
        g.plate((-.8,-2.39,z),(1.94,.39,.148),SEAM)
        g.plate((1.19,-2.08,z),(.960,.25,.15),BARE)
    g.plate((1.19,-2.22,STEP*.5),(.58,.184,STEP),OCHRE)
    g.plate((1.19,-2.324,STEP*.5),(.284,.036,STEP),GOLD)
    return checked(g)

def crown():
    g=Body("PadControl")
    g.section("Weatherproof hoist head")
    g.plate((0,0,-.235),(4.68,4.96,.47),BLUE)
    g.plate((0,0,-.07),(4.82,5.08,.12),GOLD)
    g.box((-.36,.16,1.161),(3.38,3.54,2.32),PEARL,.14)
    g.box((-.36,.16,1.42),(3.446,3.605,.89),SEAM,.12)
    g.box((-.36,.16,1.415),(3.47,3.63,.686),PORT,.12)
    for i in range(-1,2):
        for s in (-1,1):
            g.plate((-.36+i*.756,.16+s*1.82,1.45),(.057,.067,.856),FRAME)
            g.plate((-.36+s*1.745,.16+i*.817,1.45),(.061,.087,.856),FRAME)
    g.box((-.36,.16,2.29),(3.85,4.04,.215),BLUE,.083)
    g.plate((-.36,.16,2.414),(3.12,3.76,.04),STEEL)
    # A vertical identifier and a wall of filters face the launch camera.
    g.plate((-.65,-1.62,.50),(2.28,.074,.63),BLUE)
    for i in range(9):
        g.plate((-1.54+i*.144,-1.694,.488),(.047,.101,.46),ZINC)
    for i in range(2):
        g.plate((.86-i*.228,-1.679,.51),(.127,.047,.55),RED,Matrix.Rotation(-.38,3,'Y'))
    for sign in (-1,1):
        handrail(g,(-2.31,sign*2.39,0),(2.29,sign*2.39,0),4)
        head=V((2.02,sign*1.8,.20))
        g.tube(head-Z*.18,head+Z*2.71,.095,BARE)
        for i in (-1,0,1):
            p=head+Y*(.306*i)+Z*2.46
            g.plate(p,(.29,.29,.432),SEAM)
            g.plate(p+X*.175-Z*.058,(.1,.24,.315),LAMP,Matrix.Rotation(.25,3,'Y'))
        # Lightning finials and obstruction markers
        p=V((-.89,sign*1.27,2.39))
        g.spin(p,[(.24,0),(.24,.42,FRAME),(.099,.46,ZINC),(.084,1.82,RED),
                  (.068,3.32,WHITE),(.129,3.36,BARE),(.129,3.59,ALARM),
                  (.034,3.65,STEEL),(.016,4.44,ZINC),(0,4.44,ZINC)],10)
    handrail(g,(2.25,-2.36,0),(2.25,2.36,0),4)
    g.section("Rack elevator car")
    g.box((-2.856,0,-1.7),(1.72,2.28,2.661),OCHRE,.102)
    g.plate((-2.866,0,-.388),(1.86,2.36,.196),FRAME)
    g.plate((-2.866,0,-3.04),(1.88,2.36,.187),SEAM)
    for y in (-1.162,1.162):
        g.plate((-2.883,y,-1.34),(1.37,.05,.844),PORT)
        for x in (-3.61,-2.873,-2.146):
            g.plate((x,y,-1.62),(.088,.09,2.50),GOLD)
    for i in range(2):
        g.plate((-3.731,-.519+i*1.04,-1.78),(.062,.99,2.17),RED)
        g.plate((-3.772,-.519+i*1.04,-1.36),(.038,.72,.69),PORT)
        g.plate((-3.839,-.519+i*1.04,-2.29),(.046,.76,.14),WHITE)
    g.tube((-1.31,-2.63,-.54),(-1.31,-2.63,.78),.20,PEARL)
    g.tube((-1.31,-2.63,.74),(-1.31,-2.63,.994),.213,ALARM)
    return checked(g)

def arm():
    g=Body("PadArm")
    g.section("Powered knuckle and walkway")
    g.spin(O,[(0,-.85),(.36,-.85,SHOE),(.36,-.688,SHOE),(.315,-.64,STEEL),
              (.315,.6,OCHRE),(.398,.67,FRAME),(.398,.796,STEEL),(0,.796,STEEL)],12)
    g.plate((3.22,0,-.11),(6.31,1.10,.236),BLUE)
    g.plate((3.27,0,.013),(6.28,1.068,.042),STEEL)
    for s in (-1,1):
        y=s*.536
        handrail(g,(.31,y,.02),(5.56,y,.02),5)
        g.plate((3.0,y,-.09),(5.83,.078,.206),ZINC)
        g.plate((3.0,y,-.162),(5.77,.087,.074),GOLD)
        beam(g,(.27,y,-.965),(5.568,y,-.27),.182,OCHRE)
        for k in range(7):
            a=.342+.744*k
            v=V((a,y,-.935+.096*k))
            beam(g,v,(a+.67,y,-.19),.084,FRAME)
            beam(g,v,(a,y,-.19),.071,FRAME)
        g.tube((0,s*.49,-.295),(5.89,s*.49,-.295),.089,PEARL,10)
        g.tube((.37,s*.48,.18),(.37,s*.48,.49),.079,GO,8)
    g.section("Insulated transfer shroud")
    g.box((5.782,0,.396),(.95,1.33,1.212),PEARL,.077)
    g.plate((5.92,0,.675),(.45,1.36,.181),BLUE)
    for s in (-1,1):
        g.plate((5.69,.706*s,.086),(.571,.078,.16),RED)
        g.tube((6.24,.217*s,.38),(6.638,.217*s,.38),.184,BARE)
        g.tube((6.492,.217*s,.38),(6.651,.217*s,.38),.231,SHOE)
    g.plate((5.78,0,1.052),(.54,.65,.116),SEAM)
    g.plate((5.8,0,1.173),(.289,.463,.122),LAMP)
    return checked(g)

def yard():
    g=Body("PadYard")
    ground=-2.068
    g.section("Caisson and trench feeds")
    g.box((X0,0,-1.195),(5.49,5.97,1.79),CEMENT,.162)
    g.plate((X0,0,-.337),(5.53,6.01,.188),FRAME)
    for x in (-1.84,1.84):
        for y in (-1.82,1.82):
            g.plate((X0+x,y,-.217),(.76,.71,.42),BARE)
    for j in range(3):
        x=X0+(-1.4,-.78,-.32)[j]
        g.tube((x,-2.61,-.47),(x,-2.61,.12),(.219,.145,.096)[j],PEARL)
    for s in (-1,1):
        for y in (-1.26,1.26):
            g.plate((s*5.12,y,-1.71),(3.15,.42,.71),SEAM)
        for i in range(-4,5):
            g.plate((s*6.265,i*1.14,-1.13),(.136,.134,1.717),STEEL)
            g.plate((s*6.355,i*1.14,-.33),(.081,.184,.131),LAMP if i%2==0 else ZINC)
        # Recessed water manifolds inside both lips of the flame trench.
        g.tube((s*2.983,-15.08,-1.40),(s*2.983,4.59,-1.40),.127,ZINC)
        for i in range(16):
            p=V((s*2.983,-14+i*1.19,-1.40))
            g.tube(p,p-X*(s*.244)+Z*.184,.096,BARE,7)
        g.plate((s*4.74,5.98,-.19),(2.93,.117,.274),OCHRE)
        handrail(g,(s*6.28,5.64,-.07),(s*6.28,1.50,-.07),4)
        handrail(g,(s*6.28,-1.50,-.07),(s*6.28,-5.64,-.07),4)
    for i in range(3):
        x=6.776+i*.489
        r=(.134,.191,.083)[i]
        c=(STEEL,PEARL,OCHRE)[i]
        feed=.33-i*.571
        drain=10.72-i*.567
        g.tube((x,feed+.39,-1.02),(x,drain-.39,-1.02),r,c)
        elbow(g,(x,feed,-1.02),-Y,-X,.39,r,c)
        g.tube((x-.39,feed,-1.02),(6.13,feed,-1.02),r,c)
        elbow(g,(x,drain,-1.02),Y,X,.39,r,c)
        g.tube((x+.39,drain,-1.02),(9.61,drain,-1.02),r,c)
        g.tube((9.6,drain,-1.02),(9.6,drain,-2.085),r,BARE)
    for y in (1,4,7):
        g.plate((7.23,y,-1.666),(1.57,.246,.84),BARE)
        g.plate((7.23,y,-1.202),(1.57,.32,.11),BLUE)
    g.section("Access staircase")
    for t in range(11):
        g.plate((5.038,-6.14-.284*t,-.204-.173*t),(1.65,.29,.097),ZINC)
    for x in (4.248,5.828):
        beam(g,(x,-5.93,-.19),(x,-9.24,ground),.187,FRAME)
        handrail(g,(x,-5.96,-.14),(x,-9.17,ground),3)
    g.section("Surge vessel and overflow parapet")
    c=V((9.48,12.6,ground-.04))
    g.spin(c,[(3,0),(3,.334,CEMENT),(2.68,.388,BARE),(2.56,.63,BLUE),
          (2.408,.84,BLUE),(2.408,1.41,FRAME),(2.414,1.57,OCHRE),
          (2.414,5.57,PEARL),(2.425,6.94,BLUE),(2.437,7.13,GOLD),(2.437,7.49,WHITE),
          (2.388,7.73,PEARL),(2.26,7.95,PEARL),(1.90,8.22,ZINC),
          (1.22,8.426,ZINC),(.48,8.525,ZINC),(.45,8.81,FRAME),(0,8.81,BARE)],32)
    for h in (1.63,3.54,5.56,7.392):
        g.belt(2.462,h,.062,BARE,32,c)
    for i in range(20):
        d=X*cos(i*tau/20)+Y*sin(i*tau/20)
        p=c+d*2.41
        q=c+(X*cos((i+1)*tau/20)+Y*sin((i+1)*tau/20))*2.41
        g.plate(p+Z*8.01,(.055,.055,1.234),OCHRE)
        beam(g,p+Z*8.6,q+Z*8.6,.049,GOLD)
        if i%4==0:
            g.plate(p+Z*8.72,(.15,.15,.22),ALARM)
            beam(g,p+Z*.39,p+Z*1.5,.154,STEEL)
    # Large die-cut identification letter on a tangent to the white tank.
    rotation=Matrix.Rotation(.376,3,'Z')
    a=c-rotation@Y*2.46+Z*4.503
    for s in (-1,1):
        beam(g,a+rotation@X*(s*.529)-Z*.823,a+rotation@X*(s*.068)+Z*.823,.198,BLUE)
    g.plate(a-Z*.221,(.76,.062,.157),BLUE,rotation)
    for i in (-1,1):
        g.tube(c+V((i*.25,-2.638,.13)),c+V((i*.25,-2.638,8.57)),.042,GOLD)
        g.plate(c+V((.762*i,-2.57,1.27)),(.80,.51,.73),BLUE)
    for i in range(26):
        g.plate(c+V((0,-2.65,.274+i*.317)),(.483,.057,.048),STEEL)
    g.plate(c+V((0,-2.062,8.56)),(.92,1.23,.128),FRAME)
    g.section("Pumping skid")
    g.box((14.61,12.23,-.33),(4.25,8.99,3.48),CERAMIC,.125)
    g.box((14.61,12.23,1.41),(4.46,9.22,.31),BLUE,.098)
    for i in range(10):
        g.plate((12.48,8.23+i*.887,-.32),(.174,.089,3.15),STEEL)
    for i in (-1,1):
        p=V((14.61+i*.938,7.744,-.245))
        g.plate(p,(1.59,.182,2.52),BLUE)
        for z in range(8):
            g.plate(p+V((0,-.124,-1+z*.257)),(1.46,.085,.131),BARE)
        g.plate(p+Z*1.302,(.76,.225,.083),LAMP)
        g.tube((14.61,12.42+i*2.12,1.56),(14.61,12.42+i*2.12,1.96),1.32,BARE,20)
        g.tube((14.61,12.42+i*2.12,1.951),(14.61,12.42+i*2.12,1.993),1.12,SEAM,20)
    g.section("Ducts and service lights")
    for j in range(3):
        y=2.49-j*.57
        g.tube((X0-2.37,y,-1.164),(X0-6.836,y,-1.164),.161,PEARL)
        g.tube((X0-6.836,y,-1.164),(X0-6.836,y,-2.074),.174,BARE)
    for s in (-1,1):
        p=V((s*16.576,17.42,ground-.046))
        g.spin(p,[(.57,0),(.57,.53,CEMENT),(.22,.598,RED),
            (.111,9.57,ZINC),(.101,10.72,RED),(0,10.72,RED)],10)
        g.plate(p+Z*9.669,(2.27,.28,.785),FRAME)
        for i in range(-2,3):
            g.plate(p+V((i*.44,-.15,9.63)),(.34,.302,.556),LAMP,Matrix.Rotation(-.49,3,'X'))
        g.plate(p+Z*10.807,(.147,.169,.288),ALARM)
    return checked(g)

def place(mesh,position,copy=False):
    part=mesh
    if copy:
        part=mesh.copy()
        bpy.context.scene.collection.objects.link(part)
    part.location=(-position[0],-position[1],position[2])
    part["system"]="Venets • Pad A"
    part["vertex paint"]="sRGB, alpha = PadSteel finish"
    part.data.update()

bed,level,service,head=yard(),storey(),arm(),crown()
place(bed,(0,0,0))
for i in range(5):
    place(level,(X0,0,STEP*i),i>0)
for i in (1,4):
    place(service,(HINGE,0,STEP*i),i>1)
place(head,(X0,0,STEP*5))

bpy.context.view_layer.update()
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            for space in area.spaces:
                if space.type=='VIEW_3D':
                    space.shading.color_type='VERTEX'
                    space.shading.show_cavity=True
                    space.overlay.show_overlays=False
                    space.region_3d.view_distance=46
                    space.region_3d.view_location=(1,-5,9)
                    space.region_3d.view_rotation=V((.78,-1.28,-.48)).to_track_quat('-Z','Y')
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(WORK/'Aurelis-Start.blend'),compress=True)
