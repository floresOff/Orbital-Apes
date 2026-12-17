"""Build the editable side-opening telescope bay in Blender 5.3 (background, factory defaults)."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.dont_write_bytecode=True
from Hardware import *

def reflector():
    g=Body('O4Tube')
    g.section('Focal package')
    g.spin(O,[(0,-.666),(.226,-.666,DARK),(.243,-.635,STEEL),(.248,-.599,BLUE),
        (.332,-.59,GOLD),(.347,-.578,SILVER),(.347,-.386,WHITE),
        (.369,-.363,COBALT),(.369,-.314,BLUE),(.348,-.303,AMBER),
        (.343,-.257,STEEL),(.328,-.248,BLACK),(.291,-.248,SILVER),(.285,-.294,DARK)],32)
    g.belt(.352,-.505,.025,AMBER)
    slots(g,.249,-.619,20,.027,.045,SILVER)
    for i in range(-2,3):
        a=i*pi/4
        rot=Matrix.Rotation(a,3,'Z')
        g.box(rad(a)*.35-Z*.44,(.014,.175,.064),DARK,.005,rot)
        for t in range(-3,4):
            g.plate(rad(a)*.361+V((-sin(a),cos(a),0))*t*.021-Z*.44,(.012,.013,.055),SILVER,rot)
    plugs(g,(.347,0,-.547),.167)
    g.section('Segmented primary')
    g.tube((0,0,-.30),(0,0,-.28),.291,BLACK,36)
    # Offsets on a triangular lattice. The central aperture feeds the folded path.
    s=.057
    for i in range(-2,3):
        for j in range(-2,3):
            if abs(i+j)>2 or (i==0 and j==0):continue
            u=V((1.5*s*i,math.sqrt(3)*s*(j+i*.5),0))*1.026
            u.z=-.279+.24*u.length_squared
            color=[GOLD,'ECA740CC',FOIL,'FFBB5578'][(i*3+j)%4]
            g.spin(u,[(s,-.009),(s,.001,COPPER),(s*.96,.004,AMBER),
                      (0,.004,color)],6,smooth=False)
    g.spin(O,[(.05,-.28),(.032,-.10,DARK),(.029,-.10,STEEL),
        (.028,-.22,BLACK),(0,-.22,INDIGO)],18)
    g.section('Open graphite truss')
    for j in range(8):
        a=j*tau/8
        u=rad(a)
        v=rad(a+tau/8)
        g.tube(u*.326-Z*.265,u*.315+Z*.483,.0125,STEEL,8,False)
        g.tube(u*.326-Z*.235,v*.315+Z*.425,.009,DARK,8,False)
        for z,r in ((-.254,.326),(.434,.315)):
            g.tube(u*r+Z*(z-.017),u*r+Z*(z+.028),.022,GOLD,8)
    for i in (-1,1):
        a=pi*.50*i
        rot=Matrix.Rotation(a,3,'Z')
        g.box(rad(a)*.345+Z*.096,(.042,.095,.749),WHITE,.01,rot)
        g.plate(rad(a)*.367+Z*.099,(.006,.052,.728),BLUE,rot)
        g.plate(rad(a)*.37+Z*.332,(.009,.042,.063),AMBER,rot)
    g.section('Secondary and stray light shield')
    g.spin(O,[(.292,.447),(.326,.447,SILVER),(.356,.475,BLUE),
        (.354,.497,DARK),(.366,.535,CREAM),(.369,.712,WHITE),
        (.371,.735,AMBER),(.358,.761,SILVER),(.332,.761,DARK),
        (.316,.723,BLACK),(.292,.447,BLACK)],36)
    g.belt(.371,.698,.016,BLUE,36)
    slots(g,.372,.61,18,.022,.104,STEEL)
    g.tube((0,0,.487),(0,0,.581),.067,BLACK,24)
    g.tube((0,0,.571),(0,0,.589),.061,SILVER,24)
    g.tube((0,0,.589),(0,0,.602),.048,BLUE,24)
    for j in range(3):
        a=j*tau/3+pi*.5
        g.plate(rad(a)*.19+Z*.534,(.258,.009,.041),DARK,Matrix.Rotation(a,3,'Z'))
        g.plate(rad(a)*.19+Z*.554,(.258,.01,.003),GOLD,Matrix.Rotation(a,3,'Z'))
    g.section("Altitude pivots")
    for d in (-1,1):
        v=d*Y
        g.tube(v*.351,v*.397,.069,STEEL,16)
        g.tube(v*.368,v*.394,.091,DARK,18)
        g.tube(v*.393,v*.397,.085,COPPER,18)
    return g.build()

# A closed curved panel with concentric smooth faces. All angles in degrees.
def arc(g,ri,ro,a,b,z0,z1,front,back=DARK,side=STEEL):
    n=max(1,math.ceil((b-a)/5))
    u,v=Z*z0,Z*z1
    prev=rad(a*pi/180)
    for i in range(1,n+1):
        f=prev
        prev=r=rad((a+(b-a)*i/n)*pi/180)
        g.face([f*ro+u,r*ro+u,r*ro+v,f*ro+v],front,[f,r,r,f])
        g.face([r*ri+u,f*ri+u,f*ri+v,r*ri+v],back,[-r,-f,-f,-r])
        g.face([f*ri+v,f*ro+v,r*ro+v,r*ri+v],side)
        g.face([f*ro+u,f*ri+u,r*ri+u,r*ro+u],side)
    for a,d in ((a,1),(b,-1)):
        f=rad(a*pi/180)
        g.face([f*ri+u,f*ro+u,f*ro+v,f*ri+v][::d],side)

def housing():
    g=Body("O4")
    g.section("Backbone")
    # Two load-bearing collars, both clear in the centre of the stack.
    g.spin(O,[(0,-1.23),(.389,-1.23,BLACK),(.415,-1.21,STEEL),(.52,-1.23,SILVER),(.698,-1.23,DARK),
             (.72,-1.217,SILVER),(.72,-1.176,STEEL),(.678,-1.162,INDIGO),(.678,-1.068,STEEL),
             (.711,-1.052,STEEL),(.711,-1.006,WHITE),(.696,-.982,SILVER),(.683,-.982,DARK),
             (.682,-1.017,BLACK),(.619,-1.017,BLACK),(.619,-.988,STEEL),(.588,-.965,SILVER),(0,-.965,BLACK)],64)
    g.spin(O,[(0,.936),(.596,.936,BLACK),(.621,.956,STEEL),(.621,.986,STEEL),
        (.682,.986,BLACK),(.682,.959,INDIGO),(.701,.959,STEEL),(.71,.972,SILVER),(.71,1.008,WHITE),
        (.697,1.023,COBALT),(.697,1.091,BLUE),(.708,1.105,AMBER),(.707,1.155,WHITE),
        (.683,1.173,STEEL),(.709,1.193,DARK),(.72,1.206,SILVER),(.72,1.226,STEEL),
        (.68,1.23,WHITE),(.576,1.23,WHITE),(.537,1.21,STEEL),(.472,1.201,DARK),(.466,1.225,SILVER),
        (.384,1.225,BLACK),(.345,1.22,COBALT),(0,1.22,INDIGO)],64)
    g.belt(.703,1.051,.019,COBALT,64)
    g.belt(.69,-1.116,.036,COBALT,64)
    slots(g,.712,-1.028,32,.062,.025,DARK)
    slots(g,.71,1.134,32,.026,.036,STEEL)
    arc(g,.664,.688,56,304,-1.001,.973,STEEL)
    arc(g,.544,.58,72,288,-.967,.939,DARK,INDIGO)
    g.section("External blankets")
    for j in range(10):
        a=58+23.95*j
        mid=a+11.41
        c=WHITE if j%2 else CREAM
        arc(g,.682,.701,a,a+22.9,-.939,.888,c)
        arc(g,.682,.711,a,a+22.9,-.969,-.91,SILVER)
        arc(g,.682,.711,a,a+22.9,.863,.944,SILVER)
        arc(g,.697,.705,a,a+22.9,.712,.795,COBALT)
        arc(g,.697,.706,a,a+22.9,.701,.714,AMBER)
        if j in (1,4,5,8):
            arc(g,.691,.712,a+.9,a+22,-.822,.566,DARK)
            for k in range(10):
                arc(g,.711,.716,a+2,a+20.9,-.777+k*.131,-.681+k*.131,STEEL)
        else:
            arc(g,.699,.705,a,a+22.9,-.56,-.543,SILVER)
            arc(g,.7,.711,a+3,a+19,-.791,-.646,STEEL)
            for k in range(3):arc(g,.71,.714,a+4,a+17,-.766+k*.04,-.749+k*.04,BLACK)
            for k in range(8):
                r=Matrix.Rotation(mid*pi/180,3,'Z')
                g.plate(rad(mid*pi/180)*.704+Z*(.304+k*.036),(.009,.051,.011),SILVER,r)
    g.section("Shutter tracks")
    for d in (-1,1):
        a=d*58*pi/180
        u=rad(a)
        r=Matrix.Rotation(a,3,'Z')
        g.box(u*.693,(.036,.058,1.941),WHITE,.01,r)
        g.plate(u*.713,(.006,.018,1.343),DARK,r)
        for z in (-.81,.81):
            g.plate(u*.714+Z*z,(.006,.049,.169),AMBER,r)
        for z in (-.673,-.49,.49,.673):
            g.plate(u*.716+Z*z,(.007,.034,.018),CYAN,r)
        # 0.53 m clear half-width at the inner lip.
        g.box(Y*d*.528,(.46,.035,1.878),STEEL,.013)
        for j in range(5):
            g.plate(Y*d*.512+Z*(j*.344-.682),(.416,.008,.308),DARK)
            g.plate(Y*d*.508+Z*(j*.344-.682),(.341,.006,.255),INDIGO)
        a=d*76*pi/180
        g.plate(rad(a)*.553,(.04,.062,1.862),GOLD,Matrix.Rotation(a,3,'Z'))
        for z in (-.916,.892):g.plate(rad(a)*.552+Z*z,(.054,.078,.063),BLACK,Matrix.Rotation(a,3,'Z'))
    for z in (-.985,.962):
        arc(g,.630,.659,-57,57,z-.012,z+.012,SILVER)
        arc(g,.659,.673,-57,57,z-.009,z+.009,BLACK)
    # stationary bottom runners
    for d in (-1,1):
        g.box(Y*d*.265-Z*.944+X*.033,(.880,.081,.055),STEEL,.012)
        g.plate(Y*d*.265-Z*.909+X*.033,(.881,.058,.012),BLACK)
    g.plate(-.43*X-Z*.935,(.081,.53,.064),AMBER)
    return g.build()

def shutter(side):
    g=Body("O4Lid" if side==1 else "O4LidB")
    g.section("Recessed sliding door")
    def layer(ri,ro,a,b,z0,z1,c):
        if side<0:a,b=-b,-a
        arc(g,ri,ro,a,b,z0,z1,c)
    layer(.606,.632,.28,60,-.954,.93,STEEL)
    layer(.631,.642,.91,58.8,-.941,.923,SILVER)
    layer(.64,.647,2,58,-.904,.885,WHITE)
    layer(.646,.65,2.1,57.9,.707,.792,COBALT)
    layer(.649,.651,2.1,57.9,.689,.706,AMBER)
    layer(.645,.65,2.1,57.9,-.574,-.558,SILVER)
    for a in [3.6,52.4]:layer(.646,.65,a,a+.63,-.501,.615,SILVER)
    layer(.647,.65,3.8,53,.604,.618,SILVER)
    layer(.647,.65,3.8,53,-.502,-.488,SILVER)
    layer(.649,.653,33,49,-.834,-.656,DARK)
    for k in range(4):layer(.652,.656,34,48,-.821+k*.041,-.797+k*.041,STEEL)
    layer(.647,.654,4.2,16,-.054,.156,DARK)
    layer(.653,.658,6,12.5,-.029,.13,BLACK)
    layer(.657,.66,7,10,-.021,.12,SILVER)
    layer(.648,.651,2.1,18,-.78,-.73,AMBER)
    for j in range(3):
        layer(.65,.653,5+j*3,7+j*3,-.699,-.678,STEEL)
    for z in [-.821,-.423,.45,.82]:
        layer(.634,.657,.42,3,z-.048,z+.048,STEEL)
        layer(.656,.660,.45,2.76,z-.024,z+.024,AMBER)
    # Outward arrows stamped into the curved face
    for j in range(2):
        a=23+j*7
        r=Matrix.Rotation((a+2)*side*pi/180,3,'Z')
        for d in (-1,1):
            t=r @ Matrix.Rotation(side*d*pi/4,3,'X')
            g.plate(rad((a+2)*side*pi/180)*.652+Z*(.38+.029*d),(.005,.028,.098),BLUE,t)
    return g.build()

def runner():
    g=Body("O4Slide")
    g.section("Extensible rails")
    for d in (-1,1):
        g.box(Y*d*.265-Z*.875+X*.107,(.818,.068,.052),DARK,.006)
        g.plate(Y*d*.265-Z*.846+X*.107,(.818,.039,.010),SILVER)
        g.plate(Y*d*.3-Z*.875+X*.114,(.796,.008,.021),COBALT)
        for k in range(6):
            g.plate(Y*d*.304-Z*.876+X*(k*.071-.247),(.032,.009,.023),AMBER)
    g.box(-X*.257-Z*.865,(.06,.53,.046),STEEL,.006)
    return g.build()

def shoe():
    g=Body("O4Shoe")
    g.section("Drive plate")
    for d in (-1,1):
        g.box(Y*d*.265-Z*.811-X*.117,(.624,.069,.056),STEEL,.006)
        g.plate(Y*d*.265-Z*.811-X*.117,(.62,.074,.027),FOIL)
    g.spin(O,[(0,-.833),(.227,-.833,DARK),(.25,-.825,SILVER),(.251,-.8,BLUE),
            (.236,-.793,AMBER),(.226,-.782,STEEL),(0,-.782,BLACK)],28)
    return g.build()

def cradle():
    g=Body("O4Fork")
    g.section("Azimuth fork")
    g.belt(.215,-.771,.020,DARK)
    g.box(-Z*.745,(.173,.936,.045),STEEL,.014)
    for d in (-1,1):
        v=d*Y
        g.box(v*.441-Z*.371,(.16,.071,.735),SILVER,.012)
        g.plate(v*.477-Z*.338,(.126,.008,.613),DARK)
        g.plate(v*.482-Z*.358,(.081,.008,.513),COBALT)
        for j in range(4):g.plate(v*.487-Z*(.58-j*.062),(.065,.007,.039),STEEL)
        g.tube(v*.399,v*.478,.139,DARK,24)
        g.tube(v*.475,v*.49,.122,WHITE,24)
        g.tube(v*.49,v*.495,.091,COBALT,24)
        g.tube(v*.495,v*.499,.061,SILVER,18)
        g.tube(v*.499,v*.5,.024,AMBER,12)
        g.box(v*.421-Z*.676,(.171,.116,.127),DARK,.014)
        g.plate(v*.481-Z*.676,(.138,.007,.057),AMBER)
    return g.build()

parts=[housing(),shutter(1),shutter(-1),runner(),shoe(),cradle(),reflector()]
for item in parts[1:]:
    item.parent=parts[0]
for item,angle in zip(parts[1:3],(63,-63)):
    item['oa_travel_deg']=angle
for item,length in zip(parts[3:],(.654,1.30,1.30,1.30)):
    item['oa_travel_m']=length
save_workbench(parts,"O4 side-opening telescope","Aurelis-DozorBay.blend",4.35, (1.7,-1.,-.78))
