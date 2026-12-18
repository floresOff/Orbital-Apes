"""Orbital Apes • Venets vertical integration hall, Blender, metres, +Z up.

Run Blender in background mode with one worker. The three vertex-paint meshes share
the Venets hall material (alpha = finish id). The master file holds editable mesh
groups at an illustrative layout. Unity repeats the service level and moves the
top and piston groups of the lift in the hall mesh. No part or collider geometry.
"""
from pathlib import Path
import sys
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Optics'))
from Hardware import Body, V, Matrix, X, Y, Z, O, pi, tau, cos, sin, bpy, WORK

# RGB in sRGB, low two bits of alpha match VenetsMesh. The lift uses the
# next two high bits for the stationary base, extending rods and moving rim.
FRAME='33425300'
PLATE='47546600'
DARK='202C3A00'
RUBBER='141D2600'
GUN='52627802'
BRUSH='8B9AA802'
PALE='CBC9BE00'
OCHRE='BF772700'
SAFETY='E1A44900'
TREAD='70523900'
LAMP='FFD79003'
BLUE='2C587600'
RED='AD4C3100'
WIRE='24283300'

def strut(g,start,end,w,c,depth=None):
    a,b=V(start),V(end)
    rot=Z.rotation_difference((b-a).normalized()).to_matrix()
    g.plate((a+b)*.5,(w,depth or w,(a-b).length),c,rot)

def board(g,position,size,c):
    # A thin steel pressing and a rolled edge on the illuminated side.
    g.plate(position,size,c)
    x,y,z=position
    w,d,h=size
    g.plate((x,y-d*.5-.015,z+h*.5-.024),(w,.03,.048),BRUSH)

def landing():
    g=Body("LiftLanding")
    g.section("Twin box girder and guide shoes")
    for x in (-1.13,1.13):
        for y in (-1.12,1.12):
            g.plate((x,y,3.75),(.19,.20,7.50),OCHRE)
            g.plate((x,y-.11,3.75),(.31,.041,7.50),SAFETY)
            g.plate((x,y+.11,3.75),(.31,.041,7.50),TREAD)
            g.plate((x,y,.42),(.35,.34,.21),GUN)
        # Compressed Warren bracing around the stair core.
        for i in range(3):
            y=(1 if i%2 else -1)*1.10
            strut(g,(x,y,.16+i*2.35),(x,-y,.16+(i+1)*2.35),.118,OCHRE)
        g.plate((x,0,3.69),(.2,2.4,.15),PLATE)
    for i in (0,1):
        a,b=.28+i*3.48,3.66+i*3.48
        x=1.04 if i else -1.04
        strut(g,(x,1.05,a),(-x,1.05,b),.14,GUN)
        strut(g,(x,-1.02,a),(-x,-1.02,b),.10,OCHRE)
    g.section("Lift shaft")
    g.plate((2.12,.1,3.75),(1.24,2.9,7.5),TREAD)
    board(g,(2.21,-1.39,3.75),(1.06,.105,7.47),OCHRE)
    for x in (1.55,2.81):
        g.plate((x,-1.49,3.75),(.103,.13,7.5),GUN)
        g.plate((x,-1.57,3.75),(.045,.044,7.5),BRUSH)
    for x in (1.79,1.98,2.62):
        g.plate((x,-1.46,3.75),(.058,.034,7.5),TREAD)
    g.plate((2.89,0,3.75),(.15,2.85,7.49),OCHRE)
    for i in range(5):
        g.plate((2.12,-1.565,.87+1.5*i),(1.29,.064,.083),TREAD)
    g.section("Fluid and control lines")
    for i,x in enumerate((-.69,-.47,.74)):
        g.tube((x,-.65,.0),(x,-.65,7.5),.064 if i else .09,[BRUSH,GUN,RED][i],7,False)
    for i in range(3):
        g.plate((-.57,-.65,1.1+i*2.5),(.53,.24,.086),PLATE)
    g.section("Maintenance ladder")
    for x in (0,.58):
        g.plate((x,-1.27,3.75),(.058,.067,7.5),GUN)
    for i in range(24):
        g.plate((.29,-1.27,i*.3125+.135),(.6,.063,.041),BRUSH)
    g.section("Suspended platform")
    board(g,(-.08,-1.58,7.18),(5.15,2.18,.19),PLATE)
    g.plate((-.08,-2.698,7.12),(5.15,.095,.126),DARK)
    g.plate((-.08,-2.755,7.17),(5.15,.022,.054),SAFETY)
    for x in (-2.32,-1.13,1.13,2.25):
        g.plate((x,-1.46,6.99),(.119,2.24,.19),DARK)
        strut(g,(max(-1.14,min(x,2.13)),-1.27,5.63),(x,-2.39,6.94),.134,GUN)
    for x in (-2.58,-1.36,-.14,1.08,2.37):
        g.plate((x,-2.59,7.8),(.046,.05,1.06),SAFETY)
    for h in (7.82,8.34):
        g.plate((-.1,-2.59,h),(5.05,.049,.048),SAFETY)
        g.plate((-2.58,-1.55,h),(.05,2.11,.048),SAFETY)
    for y in (-1.55,-.52):
        g.plate((-2.58,y,7.81),(.05,.05,1.06),SAFETY)
    g.section("Conduit and work lights")
    g.plate((-.42,-2.4,6.896),(2.5,.19,.12),DARK)
    for x in (-1.77,.16):
        g.plate((x,-2.63,6.97),(.43,.34,.168),GUN)
        g.plate((x,-2.672,6.87),(.356,.31,.095),LAMP)
        g.plate((x,-2.813,6.982),(.24,.02,.046),LAMP)
    return g.build('')

def trolley():
    g=Body("LiftService")
    g.section("Mobile pallet")
    g.box((0,0,.37),(3.68,2.23,.25),FRAME,.086)
    for x in (-1.32,1.32):
        for side in (-1,1):
            a=side*Y
            p=X*x+a*.93+Z*.238
            g.tube(p-a*.143,p+a*.16,.23,RUBBER,12)
            g.tube(p+a*.161,p+a*.18,.128,BRUSH,12)
            g.tube(p+a*.18,p+a*.20,.067,FRAME,8)
    g.plate((0,-1.126,.40),(3.38,.03,.118),OCHRE)
    g.section("Plug-in tool cabinets")
    for i in range(3):
        x=-1.145+i*1.14
        height=(1.61,1.16,1.16)[i]
        c=(PALE,BLUE,FRAME)[i]
        g.box((x,.08,height*.5+.49),(1.114,1.85,height),c,.035)
        board(g,(x,.08,height+.537),(1.136,1.912,.104),GUN)
        g.plate((x,-.86,.6),(1.02,.04,.16),RUBBER)
        for t in (-1,1):
            g.plate((x+.48*t,-.858,.48+height*.5),(.045,.038,height-.07),PLATE)
        for j in range(4):
            g.plate((x,-.862,.837+j*.096),(.69,.04,.042),DARK)
        g.plate((x,-.872,1.39),(.612,.066,.136),RUBBER)
        g.plate((x-.19,-.91,1.394),(.12,.021,.043),LAMP if i==0 else RED)
        g.plate((x+.092,-.923,1.39),(.29,.038,.061),BRUSH)
    g.section("Cable reel")
    p=V((.52,.11,2.002))
    g.tube(p-X*.58,p+X*.58,.284,WIRE,16)
    for side in (-1,1):
        end=p+X*(side*.57)
        g.tube(end,end+X*(side*.06),.309,SAFETY,16)
    for i in range(7):
        x=(i-3)*.131
        g.tube(p+X*x-X*.014,p+X*x+X*.014,.289,GUN,14,False)
    g.section("Tow bar")
    for x in (-1,1):
        g.plate((1.803*x,0,.52),(.068,1.76,.216),OCHRE)
        for y in (-.61,.61):
            g.plate((1.86*x,y,.47),(.19,.17,.4),DARK)
    return g.build('')

def lift():
    g=Body("LiftTable")
    # Section id occupies the top two bits of the finish byte. Template at
    # height 4 m with a 2 m deck radius. The shader never stretches the rims.
    def finish(mark,offset):
        for i in range(offset,len(g.paint)):
            rgb=g.paint[i]
            g.paint[i]=(*rgb[:3],rgb[3]+mark*64/255.)
    g.section("01 Footplate")
    g.spin(O,[(0,.0),(2.14,.0,DARK),(2.14,.14,DARK),
              (2.05,.20,GUN),(1.85,.20,FRAME),(1.85,.34,OCHRE),
              (1.79,.396,PLATE),(0,.396,DARK)],32,smooth=False)
    for i in range(8):
        rot=Matrix.Rotation(tau*i/8,3,'Z')
        g.plate(rot@X*1.98+Z*.22,(.198,.25,.079),BRUSH,rot)
    finish(1,0)
    offset=len(g.paint)
    g.section("02 Telescopic rams")
    g.spin(O,[(.97,.30),(.97,2.1,FRAME),(1.03,2.1,GUN),(1.03,2.29,OCHRE),
              (.84,2.29,BRUSH),(.84,3.019,GUN),(.94,3.019,DARK),(.94,3.085,GUN),
              (1.17,3.54,PLATE),(1.24,3.65,FRAME)],24,smooth=False)
    for i in range(6):
        rot=Matrix.Rotation(tau*i/6+pi/6,3,'Z')
        p=rot@X*1.487
        g.spin(p,[(.173,.30),(.173,1.94,GUN),(.214,1.94,BRUSH),
                  (.214,2.02,OCHRE),(.123,2.02,BRUSH),(.123,3.65,BRUSH)],10)
    finish(2,offset)
    offset=len(g.paint)
    g.section("03 Indexing head")
    g.spin(O,[(0,3.56),(1.89,3.56,FRAME),(1.99,3.64,GUN),(1.99,3.802,DARK),
              (2.00,3.802,BRUSH),(2,3.859,BRUSH),(1.94,3.94,FRAME),(1.53,3.94,PLATE),
              (1.53,4,RUBBER),(0,4,DARK)],40,smooth=False)
    for i in range(24):
        rot=Matrix.Rotation(tau*i/24,3,'Z')
        g.plate(rot@X*1.733+Z*3.955,(.32,.305,.031),OCHRE if i%2 else FRAME,rot)
        if i%3==0:
            g.plate(rot@X*1.988+Z*3.714,(.057,.30,.055),LAMP,rot)
    finish(3,offset)
    return g.build('')

parts=[landing(),trolley(),lift()]
parts[0].location=(-3,0,0)
parts[1].location=(-3,2.9,0)
parts[2].location=(3.6,.3,0)
for obj in parts:
    obj["system"]="Venets • assembly hall"
    obj["vertex paint"]="sRGB, alpha = finish + 64 x lift section"
    obj.data.update()
bpy.context.view_layer.update()
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            for space in area.spaces:
                if space.type=='VIEW_3D':
                    space.shading.color_type='VERTEX'
                    space.shading.show_cavity=True
                    space.overlay.show_overlays=False
                    space.region_3d.view_distance=14.6
                    space.region_3d.view_location=(0,0,3.5)
                    space.region_3d.view_rotation=V((.47,-1.5,-.4)).to_track_quat('-Z','Y')
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(WORK/'Aurelis-Gantry.blend'),compress=True)
