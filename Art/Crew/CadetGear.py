"""Orbital Apes • soft headsets and optical frames for the crew.
Run Blender --background --factory-startup --threads 1 --python Art/Crew/CadetGear.py
from the repository root. Coordinates are metres in the *untransformed*
ChipBody mesh. Match the helmet socket on Head, never reskin the suit.
"""
import math
import os
from pathlib import Path
import sys
sys.dont_write_bytecode=True
src=Path(__file__).resolve().parent
sys.path.insert(0,str(src.parent/'Optics'))
import Hardware as h
from Hardware import Body, V, Matrix, X, Y, Z, O, pi, tau, cos, sin, bpy, WORK
from mathutils.bvhtree import BVHTree

h.coords=Matrix.Identity(3)
navy='17223900'
trim='37476200'
alloy='8293A700'
ice='C9DDED00'
gold='E5A85800'
brass='76431E00'
red='A3323600'
cotton='84253300'
amber='FCA23D00'
black='0F162300'
glass='17394800'
sky='5FD3F100'
led='BDF2FFF0'

# Build the band around the actual skull, including the raised tuft.
with bpy.data.libraries.load(str(src/'Chip.blend'),link=False) as (available,objects):
    objects.meshes=['ChipBody']
body=objects.meshes[0]
head=BVHTree.FromPolygons([v.co for v in body.vertices],[p.vertices[:] for p in body.polygons])

def emit(g):
    mesh=bpy.data.meshes.new(g.code)
    mesh.from_pydata(g.v,[],g.polys)
    mesh.update()
    assert not mesh.validate(),g.code
    colours=mesh.color_attributes.new(name='Surface',type='BYTE_COLOR',domain='CORNER')
    for d,c in zip(colours.data,g.paint):d.color_srgb=c
    mesh.color_attributes.active_color=colours
    for p in mesh.polygons:p.use_smooth=True
    mesh.normals_split_custom_set(g.norms)
    obj=bpy.data.objects.new(g.code,mesh)
    h.sc.collection.objects.link(obj)
    obj.select_set(True)
    mesh.calc_loop_triangles()
    print('Kit',g.code,len(mesh.loop_triangles),'triangles')

def wire(g,nodes,r,paint):
    for a,b in zip(nodes,nodes[1:]):g.tube(a,b,r,paint,8,False)

def hoop(g,s,mid,z,radius,thick,width,c,metal,power):
    def point(a,k,d):
        v=lambda x:math.copysign(abs(x)**power,x)
        x=mid+v(cos(a))*(radius+k)
        height=z+(radius*(.89 if power>.7 else .74)+k)*v(sin(a))
        return V((s*x,-.186+.020*x/.1+d,height))
    rows=[]
    for inset,offset,paint in [(0,0,c),(-.0009,-.002,metal),(-thick+.001,-.002,c),
            (-thick,0,metal),(-thick,width,c),(0,width,metal),(0,0,c)]:
        row=[point(k*tau/32,inset,offset) for k in range(32)]
        if rows:
            for j in range(len(row)):
                p=[rows[-1][j-1],row[j-1],row[j],rows[-1][j]]
                g.face(p if s>0 else p[::-1],paint)
        rows.append(row)
    return rows

def frame(rect):
    g=Body('Brow' if rect else 'Orbit')
    main,metal=(navy,trim) if rect else (brass,gold)
    for s in (-1,1):
        hoop(g,s,.052,.811,.045,.009 if rect else .006,.010,main,metal,.43 if rect else 1)
        g.box((s*.098,-.161,.819),(.014,.019,.014),main,.002)
        g.plate((s*.098,-.171,.819),(.009,.002,.003),amber if rect else ice)
        wire(g,[(s*.098,-.156,.819),(s*.149,-.072,.824),(s*.163,-.009,.832)],.005,main)
        g.tube((s*.121,-.12,.821),(s*.130,-.105,.822),.0058,metal,12)
        g.tube((s*.163,-.009,.832),(s*.149,.035,.812),.007,navy)
    g.box((0,-.183,.819),(.023,.011,.009),main,.002)
    g.plate((0,-.189,.821),(.016,.001,.002),metal)
    emit(g)

def band(code,tech):
    g=Body(code)
    n=64
    ring=[]
    for i in range(n):
        d=V((sin(tau*i/n),-cos(tau*i/n),0))
        v=V((0,0,.888))
        r=max((head.ray_cast(v+Z*z+d*.25,-d,.25)[0]-v-Z*z).length for z in (-.016,-.009,0,.012,.017))
        ring.append(r)
    def row(height,offset):
        for i in range(n):
            angle=tau*i/n
            d=V((sin(angle),-cos(angle),0))
            r=max(ring[i],(ring[(i+1)%n]+ring[i-1]+2*ring[i])*.25)
            yield V((0,0,.888+height+.003*sin(2*angle)))+d*(r+offset)
    last=None
    for z,o,paint in [(-.019,-.008,navy),(-.019,.005,trim if tech else cotton),(-.016,.008,trim if tech else red),
                      (-.012,.008,navy if tech else red),(-.009,.008,alloy if tech else amber),
                      (.011,.008,navy if tech else red),(.015,.008,trim if tech else red),
                      (.017,.005,navy if tech else cotton),(.017,-.01,navy if tech else cotton)]:
        pts=list(row(z,o))
        if last:
            for i in range(n):
                g.face([last[i-1],last[i],pts[i],pts[i-1]],paint)
        last=pts
    if not tech:
        rot=Matrix.Rotation(.47,3,'Z')
        p=V((.076,-.122,.891))
        g.box(p,(.036,.01,.026),cotton,.003,rot)
        for k in range(3):g.box(p+rot@V((.009*(k-1),-.006,0)),(.005,.003,.018),ice,.001,rot)
    else:
        g.box((0,-.146,.885),(.082,.036,.052),black,.007)
        g.box((0,-.16,.885),(.074,.023,.044),trim,.005)
        g.spin((0,-.166,.885),[(0,0),(.022,0,navy),(.022,.008,alloy),(.019,.011,ice),
            (.015,.011,navy),(.015,.009,black),(0,.009,led)],24,-Y)
        for s in (-1,1):
            g.box((s*.030,-.171,.885),(.007,.005,.021),amber,.002)
    emit(g)

def radio():
    g=Body('Headset')
    for s in (-1,1):
        anchor=(s*.181,-.039,.786)
        g.spin(anchor,[(0,0),(.037,0,navy),(.047,.011,black),(.047,.030,black),
                      (.042,.035,trim),(.042,.043,ice),(.038,.054,ice),(.032,.054,navy),
                      (.031,.057,navy),(.026,.058,amber),(.023,.058,trim),(0,.058,trim)],24,X*s)
        g.box((s*.218,-.044,.823),(.026,.031,.040),trim,.006)
        g.tube((s*.218,-.035,.837),(s*.144,.007,.893),.010,navy)
        g.tube((s*.144,.007,.893),(s*.081,.034,.947),.009,navy)
        g.tube((s*.082,.033,.946),(0,.037,.969),.009,navy)
        g.box((s*.216,-.079,.789),(.014,.018,.009),led,.002)
    wire(g,[(.222,-.059,.784),(.196,-.116,.733),(.121,-.172,.718),(.083,-.194,.717)],.005,trim)
    g.box((.078,-.196,.717),(.046,.029,.026),black,.009,Matrix.Rotation(.30,3,'Z'))
    emit(g)

def visor():
    g=Body('Ski')
    for s in (-1,1):
        for i in range(4):
            x0=.006+.027*i
            x1=x0+.027
            y=lambda x:-.158+.045*(x/.114)**2
            def pane(z1,z2,c,r=0):
                g.face([V((s*x,y(x)+r,z)) for x,z in [(x0,z1),(x1,z1),(x1,z2),(x0,z2)]],c)
            pane(.864,.918,navy)
            pane(.87,.912,glass,-.001)
            pane(.901,.907,sky,-.0015)
            if i==1:pane(.876,.88,alloy,-.0015)
        g.box((s*.113,-.104,.89),(.017,.029,.052),trim,.005)
        g.box((s*.12,-.1,.89),(.016,.036,.012),amber,.002)
        g.tube((s*.118,-.098,.893),(s*.149,.02,.858),.009,navy)
    g.box((0,-.157,.899),(.028,.014,.028),navy,.005)
    emit(g)

def reader():
    # Mechanical datum is the sampler's grip, under the right glove. The
    # instrument is a second rigid tool on that socket, not part of the skin.
    g=Body('Reader')
    g.spin((-.32,.007,.505),[(0,0),(.024,0,trim),(.024,.121,black),
        (.029,.127,alloy),(.029,.143,trim),(0,.143,trim)],12,-X)
    g.box((-.502,.007,.505),(.133,.097,.069),navy,.014)
    g.box((-.509,.007,.507),(.117,.102,.057),trim,.008)
    g.box((-.510,.007,.510),(.11,.103,.049),amber,.009)
    g.box((-.508,.007,.538),(.111,.094,.018),ice,.006)
    g.box((-.498,.007,.548),(.078,.073,.008),glass,.003)
    for i,depth in enumerate((.019,.033,.022,.038,.043)):
        g.box((-.473-i*.012,.029-depth*.5,.5525),(.006,depth,.001),sky if i<4 else gold,.0002)
    for i in range(3):
        g.box((-.55,-.012+.019*i,.549),(.011,.013,.008),red if i==2 else navy,.002)
    g.spin((-.563,.007,.506),[(0,0),(.024,0,black),(.024,.015,navy),
        (.018,.021,alloy),(.014,.028,navy),(.01,.028,led),(0,.03,sky)],16,-X)
    for s in (-1,1):
        g.box((-.483,.007+s*.052,.510),(.032,.004,.014),navy,.002)
        g.box((-.482,.007+s*.055,.510),(.022,.002,.006),led,.001)
    emit(g)

def apron():
    # The lift, hatch ladder and both ramps are rigged only during service at
    # Venets A. Datum is the plane of the nozzles, Z points up the rocket.
    g=Body('Apron')
    steel='53657800'
    iron='293E5000'
    g.spin(O,[(1.215,-.088),(1.215,.010,navy),(1.26,.020,trim),(1.31,.021,amber),
        (1.38,.021,trim),(1.75,.021,alloy),(1.75,-.088,navy),(1.215,-.088,navy)],48,Z)
    for i in range(12):
        turn=Matrix.Rotation(i*pi/6,3,'Z')
        g.plate(turn@V((1.53,0,.022)),(.26,.061,.003),trim,turn)
        g.plate(turn@V((1.52,0,.024)),(.17,.028,.002),ice if i%3 else amber,turn)
    for s in (-1,1):
        g.plate((2.265*s,0,-.071),(2.07,6.6,.142),iron)
        g.plate((0,2.265*s,-.071),(2.46,2.07,.142),iron)
        for i in range(6):
            y=(i-2.5)*1.1
            g.plate((2.265*s,y,.005),(2.018,1.076,.015),steel)
            for x in (2,2.8):
                g.plate((x*s,y,.014),(.045,1.076,.006),trim)
            g.plate((3.167*s,y,.014),(.117,1.07,.007),amber)
            g.plate((3.023*s,y,.014),(.061,.29,.007),led if i in (0,5) else ice)
        for x in (-.615,.615):
            g.plate((x,2.265*s,.005),(1.194,2.011,.016),steel)
        g.plate((0,3.239*s,.015),(2.29,.040,.006),ice)
        for sign in (-1,1):
            g.plate((2.28*sign,3.241*s,.014),(1.94,.054,.006),amber)
            # Direction arrows at the top of each inclined section.
            for j in range(2):
                g.plate((.36*sign,(2.25+.32*j)*s,.014),
                    (.77,.113,.005),ice,Matrix.Rotation(-sign*s*.37,3,'Z'))
        angle=-s*math.atan2(1.97,5.3)
        slope=Matrix.Rotation(angle,3,'X')
        joint=V((0,3.3*s,.020))
        length=math.hypot(1.97,5.3)
        def rung(x,y,z,dx,dy,dz,color):
            g.plate(joint+slope@V((x,y*s,z)),(dx,dy,dz),color,slope)
        rung(0,length*.5,-.075,2.32,length,.14,iron)
        for sign in (-1,1):
            rung(sign*1.082,length*.5,0,.104,length,.017,amber)
            rung(sign*.93,length*.5,0,.054,length,.01,ice)
        for j in range(15):
            rung(0,(j+.5)*length/15,0,1.68,.083,.012,alloy)
        for sign in (-1,1):
            for m in (-1,1):
                g.plate((1.94*sign,1.94*s+m*.043,.014),(.105,.029,.005),ice)
    emit(g)

reader()
apron()
frame(False)
frame(True)
band('Tape',False)
band('Scout',True)
radio()
visor()
os.chdir(WORK)
bpy.ops.export_scene.fbx(filepath='CadetGear.fbx',use_selection=True,
    global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Z',axis_up='Y',object_types={'MESH'},mesh_smooth_type='OFF',
    colors_type='SRGB',bake_space_transform=False,use_custom_props=False,add_leaf_bones=False,
    use_mesh_modifiers=False,bake_anim=False,path_mode='STRIP',embed_textures=False)
