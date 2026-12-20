"""Orbital Apes • seat and capsule liner seen by the crew camera.
Run from the project root using Blender in background mode, one thread.
The vehicle hardware exporter uses metres with +Z up and +Y towards the lens.
"""
from pathlib import Path
import sys
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Optics'))
from Hardware import Body, V, Matrix, X, Y, Z, O, pi, tau, cos, sin, bpy, WORK

# The suit shader reads the last channel as a lamp tag (240/255).
steel='687F9900'
stone='50668200'
seat='26354D00'
foam='34455B00'
rim='18243800'
seal='0D162500'
blue='30549800'
inlay='1B344F00'
cap='AAB8C800'
stitch='BE6A3000'
amber='FF9C37F0'
ice='76DDFFF0'
ivory='D6EEFFF0'

def bar(a,b,width,depth,paint):
    a,b=V(a),V(b)
    d=b-a
    turn=Z.rotation_difference(d.normalized()).to_matrix()
    g.box((a+b)*.5,(width,depth,d.length),paint,.002,turn)

g=Body('ChipSeat')
# A structural ring sits behind the padded cradle. Deep shadows stay
# clear of the face and the only bright patches are the two reading lights.
g.box((0,-.55,.65),(1.44,.15,1.30),inlay,.05)
g.box((0,-.37,.68),(.59,.12,.76),seal,.049)
g.box((0,-.30,.681),(.565,.079,.715),rim,.032)
g.box((0,-.246,.797),(.519,.082,.393),seat,.036)
g.box((0,-.227,.737),(.483,.099,.436),foam,.031)
g.box((0,-.221,.954),(.36,.055,.048),seat,.012)
g.box((0,-.182,.452),(.412,.102,.280),foam,.037)
g.box((0,.014,.225),(.418,.412,.092),seat,.034)
for h in (.766,.68,.593):
    g.box((0,-.171,h),(.474,.014,.009),seat,.002)
for s in (-1,1):
    for i in range(10):
        a,b=i*.156,(i+1)*.156
        for radius,depth,thick,c in ((.42,-.408,.065,stone),(.385,-.38,.009,steel),
                                     (.462,-.404,.014,seal)):
            bar((s*radius*sin(a),depth,.635+radius*cos(a)),
                (s*radius*sin(b),depth,.635+radius*cos(b)),thick,.038,c)
    g.box((s*.378,-.275,.700),(.117,.115,.417),rim,.024)
    g.box((s*.387,-.21,.724),(.105,.026,.354),stone,.01)
    g.box((s*.378,-.188,.703),(.075,.023,.24),seal,.01)
    g.plate((s*.378,-.174,.717),(.048,.008,.147),inlay)
    for j in range(8):
        g.plate((s*.379,-.167,.66+.016*j),(.030 if j%3 else .042,.003,.006),
                steel if j>4 else blue if j>2 else ice)
    g.box((s*.378,-.172,.595),(.036,.015,.013),amber,.002)
    for j in range(3):
        g.plate((s*.380,-.185,.842+.012*j),(.058,.008,.005),rim)
    bar((s*.366,-.229,.881),(s*.261,-.229,1.002),.067,.073,rim)
    bar((s*.368,-.188,.889),(s*.271,-.188,.992),.032,.024,steel)
    bar((s*.353,-.173,.902),(s*.285,-.173,.976),.017,.006,ivory)
    g.box((s*.278,-.201,.735),(.064,.142,.399),steel,.026)
    g.box((s*.268,-.149,.736),(.067,.119,.366),seal,.021)
    g.box((s*.275,-.139,.718),(.056,.118,.307),foam,.019)
    g.box((s*.275,-.073,.716),(.017,.011,.251),seat,.003)
    g.box((s*.275,-.07,.845),(.033,.016,.018),stitch,.004)
    g.box((s*.237,-.019,.351),(.116,.405,.196),rim,.029)
    g.box((s*.237,-.018,.433),(.109,.303,.065),seat,.022)
    g.box((s*.250,.153,.326),(.12,.17,.094),seal,.013)
    # A spring-loaded sidestick (tag 128). It sinks with the gloved palm.
    # Place the rubber grip against the inside of the fingers.
    g.tube((s*.222,.174,.360),(s*.218,.192,.468),.020,rim[:6]+'80',14)
    g.tube((s*.219,.187,.435),(s*.219,.192,.470),.022,seal[:6]+'80',14)
    g.tube((s*.219,.192,.470),(s*.219,.193,.475),.020,steel[:6]+'80',14)
    g.tube((s*.219,.193,.475),(s*.219,.194,.481),.013,stitch[:6]+'80',14)
    for j in range(5):
        g.plate((s*.269,.239,.332+.006*j),(.018,.004,.003),amber if j==3 else ice)

g.build('')
