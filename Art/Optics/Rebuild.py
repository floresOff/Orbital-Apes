"""Orbital Apes | Optical bench. Run in Blender 5.3 with --background --factory-startup.
Units are metres. +Z points towards the nose. +X in the authoring helpers points outboard.
The runtime shader reads sRGB paint from RGB and metalness from alpha.
"""
import bpy
import math
from math import cos, sin, tau, pi
from mathutils import Vector as V, Matrix
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
FBX = ROOT / 'Assets/OrbitalApes/Demo/Resources'
WORK = ROOT / 'Build/SCUI'
WORK.mkdir(parents=True, exist_ok=True)
assert bpy.app.background and (FBX / 'Vehicle.shader').is_file()
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.unit_settings.system = 'METRIC'
sc.render.threads_mode = 'FIXED'
sc.render.threads = 1

WHITE='E2EAF21B'
CREAM='F5F6F226'
SILVER='A6B6CAE4'
STEEL='6C8093D8'
DARK='293345B8'
BLACK='10182513'
BLUE='23478B46'
COBALT='2868A94D'
AMBER='FF942D44'
GOLD='D59740BF'
FOIL='FFCE699F'
COPPER='C67F51D7'
GLASS='143B59DE'
INDIGO='14274A93'
CYAN='54C7CC36'
RUBY='C3443230'
X,Y,Z=[V(v) for v in [(1,0,0),(0,1,0),(0,0,1)]]
O=V((0,0,0))
R=Matrix.Rotation(pi/2,3,'Y')
coords=Matrix.Diagonal((-1.,-1.,1.))
def rad(a):
    return V((cos(a),sin(a),0))

def rgba(c):
    return tuple(int(c[i:i+2],16)/255 for i in range(0,8,2))

class Body:
    def __init__(self,code):
        self.code=code
        self.v=[]
        self.idx={}
        self.polys=[]
        self.paint=[]
        self.norms=[]
        self.uv=[]
        self.groups={}
        self.section('Mount')
    def section(self, name):
        self.group=self.groups.setdefault(name,set())
    def vert(self,p):
        key=tuple(round(q,7) for q in (coords @ p))
        if key not in self.idx:
            self.idx[key]=len(self.v)
            self.v.append(key)
        i=self.idx[key]
        self.group.add(i)
        return i
    def face(self,points,c,n=None):
        ids=[self.vert(v) for v in points]
        if len(set(ids))!=len(ids):raise ValueError((self.code,ids))
        self.polys.append(ids)
        self.paint.extend([rgba(c)]*len(points))
        a,b,d=points[0],points[1],points[-1]
        u=(b-a).normalized()
        normal=u.cross(d-a).normalized()
        v=normal.cross(u)
        assert normal.length>.99
        for i,p in enumerate(points):
            self.uv.append(((p-a).dot(u),(p-a).dot(v)))
            self.norms.append(tuple((coords @ (normal if n is None else n[i])).normalized()))

    def box(self,p,size,c,edge=.003,rot=None):
        # Eight-sided pressings and small turned bevels.
        u,v,w=(s*.5 for s in size)
        e=min(edge,u*.53,v*.53,w*.67)
        ring=[]
        matrix=rot or Matrix.Identity(3)
        for z,inset in ((-w,e*.6),(-w+e,0),(w-e,0),(w,e*.6)):
            x,y=u-inset,v-inset
            f=max(e-inset,e*.13)
            pts=[(x-f,-y),(x,-y+f),(x,y-f),(x-f,y),(-x+f,y),(-x,y-f),(-x,-y+f),(-x+f,-y)]
            r=[V(p)+matrix@V((a,b,z)) for a,b in pts]
            if ring:
                for j in range(8):
                    k=(j+1)%8
                    self.face([ring[j],ring[k],r[k],r[j]],c)
            else:self.face(r[::-1],c)
            ring=r
        self.face(ring,c)
    def plate(self,p,size,c,rot=None):
        # Unbevelled ribs, fasteners and markings.
        pos=V(p)
        ax=[(rot@a if rot is not None else a)*(s/2) for a,s in zip((X,Y,Z),size)]
        for i in range(3):
            for sign in (-1,1):
                q=pos+ax[i]*sign
                b,d=ax[(i+1)%3]*sign,ax[(i+2)%3]
                self.face([q-b-d,q+b-d,q+b+d,q-b+d],c)

    def spin(self,p,path,sides=32,axis=Z,phase=0,smooth=True):
        # Each new (radius,z,paint) paints the travelling strip.
        axis=axis.normalized()
        a=(X if abs(axis.x)<.75 else Y)
        a=(a-axis*axis.dot(a)).normalized()
        b=axis.cross(a)
        dirs=[a*cos(phase+i*tau/sides)+b*sin(phase+i*tau/sides) for i in range(sides)]
        r,z=path[0][:2]
        p=V(p)
        for radius,dist,c in path[1:]:
            q=p+axis*z
            t=p+axis*dist
            normal=[(d*(dist-z)-axis*(radius-r)).normalized() for d in dirs]
            for i,f in enumerate(dirs):
                j=(i+1)%sides
                g=dirs[j]
                if r==0:self.face([q,t+g*radius,t+f*radius],c)
                elif radius==0:self.face([q+f*r,q+g*r,t],c)
                else:self.face([q+f*r,q+g*r,t+g*radius,t+f*radius],c,
                            [normal[i],normal[j],normal[j],normal[i]] if smooth else None)
            r,z=radius,dist
    def tube(self,a,b,r,c,sides=10,caps=True):
        a,b=V(a),V(b)
        path=[(r,0),(r,(b-a).length,c)]
        if caps:path=[(0,0),(r,0,c),path[1],(0,path[1][1],c)]
        self.spin(a,path,sides,b-a)
    def belt(self,r,z,h,c,sides=32,p=O):
        self.spin(p,[(r*.93,z-h/2),(r,z-h/2,c),(r,z+h/2,c),(r*.93,z+h/2,c)],sides)

    def build(self):
        mesh=bpy.data.meshes.new('OA_'+self.code)
        mesh.from_pydata(self.v,[],self.polys)
        mesh.update()
        if mesh.validate():raise ValueError('Invalid geometry')
        colors=mesh.color_attributes.new(name='Surface',type='BYTE_COLOR',domain='CORNER')
        for d,c in zip(colors.data,self.paint):d.color_srgb=c
        mesh.color_attributes.active_color=colors
        uv=mesh.uv_layers.new(name='Sheet')
        for d,t in zip(uv.uv,self.uv):d.vector=t
        for poly in mesh.polygons:poly.use_smooth=True
        mesh.normals_split_custom_set(self.norms)
        obj=bpy.data.objects.new(self.code,mesh)
        sc.collection.objects.link(obj)
        for name,ids in self.groups.items():
            obj.vertex_groups.new(name=name).add(sorted(ids),1.0,'REPLACE')
        sc.view_layers[0].objects.active=obj
        obj.select_set(True)
        filepath=str(FBX/('Optic'+self.code+'.fbx'))
        bpy.ops.export_scene.fbx(filepath=filepath,use_selection=True,object_types={'MESH'},
            colors_type='SRGB',bake_anim=False,axis_forward='-Z',axis_up='Y',use_mesh_modifiers=False,
            apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,
            use_tspace=False,add_leaf_bones=False,mesh_smooth_type='OFF')
        obj.select_set(False)
        mesh.calc_loop_triangles()
        print(self.code,'triangles',len(mesh.loop_triangles),'FBX bytes',Path(filepath).stat().st_size)
        return obj

def mount(g,r,h):
    g.section('Quick release')
    g.box((-r*.84,0,0),(.29*r,.81*r,.55*h),DARK,r*.041)
    g.box((-r*.945,0,0),(.11*r,.98*r,.65*h),STEEL,r*.022)
    for sign in (-1,1):
        p=V((-r*.70,0,sign*.227*h))
        g.box(p,(.39*r,.95*r,.09*h),SILVER,r*.029)
        g.plate(p+X*.20*r,(.032*r,.78*r,.053*h),AMBER)
        for t in (-1,1):
            v=p+X*.03*r+t*Y*.484*r
            g.tube(v,v+t*Y*r*.041,r*.078,BLACK,6)

def glass(g,center,axis,r,sides=40):
    g.section('Objective')
    c=V(center)
    g.spin(c,[(r,0),(r*.92,.012*r,STEEL),(r*.90,.014*r,BLACK),
              (r*.853,.02*r,CYAN),(r*.823,.025*r,GLASS),(r*.64,.049*r,GLASS),
              (r*.44,.069*r,INDIGO),(r*.22,.08*r,'0B163378'),(0,.084*r,'09112A65')],sides,axis)

def slots(g,r,z,n,w,h,c,phase=0):
    for i in range(n):
        a=phase+tau*i/n
        g.plate(rad(a)*r+Z*z,(.003,w,h),c,Matrix.Rotation(a,3,'Z'))

def plugs(g,p,width):
    g.section('Data link')
    p=V(p)
    g.box(p,(.031,width,.051),DARK)
    for i in (-1,1):
        q=p+Y*width*.26*i+X*.0155
        g.tube(q,q+X*.008,.016,GOLD,8)
        g.tube(q+X*.008,q+X*.009,.011,BLACK,10)

def wide():
    g=Body('O2')
    mount(g,.155,.34)
    g.section('Two axis gimbal')
    g.box((-.039,0,-.116),(.162,.233,.07),SILVER,.011)
    g.box((-.039,0,-.151),(.144,.237,.013),BLUE,.003)
    g.tube((0,0,-.099),(0,0,-.067),.068,BLACK,24)
    g.spin((0,0,-.069),[(.066,0),(.077,.002,STEEL),(.077,.014,AMBER),(.07,.016,STEEL)],24)
    for i in (-1,1):
        g.box((-.002,i*.112,-.001),(.076,.031,.16),CREAM,.01)
        g.tube((0,i*.083,.044),(0,i*.134,.044),.037,DARK,24)
        g.tube((0,i*.134,.044),(0,i*.14,.044),.027,COBALT,24)
        g.tube((0,i*.14,.044),(0,i*.142,.044),.013,SILVER,10)
    g.section('Panoramic sensor')
    g.box((-.014,0,.043),(.154,.187,.18),CREAM,.018)
    g.box((.046,0,.043),(.045,.191,.181),BLUE,.016)
    g.box((.067,0,.043),(.023,.18,.174),DARK,.012)
    # Lens stack and cyan antireflection ring.
    g.spin((0,0,.043),[(.075,.075),(.075,.085,STEEL),(.065,.092,BLACK),
         (.065,.098,AMBER),(.062,.101,BLACK),(.064,.113,DARK),(.07,.129,STEEL),
         (.07,.137,BLACK),(.065,.139,STEEL),(.053,.139,BLACK),(.051,.122,BLACK)],36,X)
    glass(g,(.122,0,.043),X,.051,36)
    for i in (-1,1):
        for j in (-1,1):
            t=V((.078,i*.068,.043+j*.064))
            g.tube(t,t+X*.003,.006,SILVER,8)
    for i in range(-3,4):
        g.plate((-.025,i*.018,.133),(.057,.01,.004),DARK)
    plugs(g,(.051,0,-.119),.095)
    return g.build()

def camera():
    g=Body('O3')
    mount(g,.26,.89)
    g.section('Dual thermal backplane')
    g.box((-.006,0,-.234),(.333,.342,.342),CREAM,.019)
    g.box((-.006,0,-.373),(.355,.36,.078),COBALT,.012)
    g.box((-.006,0,-.417),(.312,.33,.041),STEEL,.008)
    for t in (-1,1):
        g.box((-.01,t*.173,-.207),(.229,.017,.194),DARK,.006)
        for i in range(-4,5):
            g.plate((-.01,t*.196,-.207+i*.02),(.225,.037,.006),SILVER)
        g.plate((.130,t*.175,-.232),(.009,.009,.181),AMBER)
    g.section('Rotary zoom barrel')
    g.spin(O,[(0,-.07),(.176,-.07,DARK),(.176,-.021,BLUE),(.151,.003,STEEL),
        (.149,.098,BLACK),(.165,.109,GOLD),(.165,.182,CREAM),(.129,.22,SILVER),
        (.127,.297,BLACK),(.145,.318,STEEL),(.168,.414,DARK),
        (.168,.434,COBALT),(.157,.444,SILVER),(.142,.444,DARK),
        (.112,.343,BLACK),(.107,.327,STEEL),(.099,.321,BLACK)],32)
    for z in (.017,.041,.065,.089,.242,.292):
        g.belt(.158 if z<.1 else .131,z,.009,STEEL,32)
    g.belt(.172,.127,.013,AMBER)
    g.belt(.171,.158,.021,BLUE)
    slots(g,.129,.266,24,.009,.041,STEEL)
    # A compact channel for the focus motor and gold flex.
    g.box((.161,0,.039),(.057,.095,.244),WHITE,.01)
    g.box((.19,0,.052),(.017,.077,.136),COBALT,.004)
    for i in range(3):g.plate((.2,0,.034+i*.024),(.005,.05,.009),CREAM)
    g.box((.158,0,-.201),(.047,.285,.18),GOLD,.008)
    g.box((.182,0,-.207),(.026,.251,.129),FOIL,.005)
    for t in (-1,1):g.plate((.199,t*.077,-.207),(.01,.012,.128),COPPER)
    glass(g,(0,0,.321),Z,.10)
    plugs(g,(.174,0,-.37),.138)
    return g.build()

def compact():
    g=Body('O1')
    mount(g,.235,.74)
    g.section('Service cartridge')
    g.spin(O,[(0,-.358),(.127,-.358,DARK),(.144,-.334,SILVER),
         (.144,-.312,STEEL),(.168,-.312,BLUE),(.168,-.254,COBALT),
         (.174,-.234,AMBER),(.177,-.219,WHITE),(.177,.116,CREAM),
         (.189,.135,STEEL),(.189,.173,DARK),(.181,.184,BLUE),(.185,.222,BLUE),
         (.199,.242,SILVER),(.20,.33,DARK),(.198,.351,STEEL),(.192,.357,WHITE),
         (.178,.357,BLACK),(.168,.28,BLACK),(.144,.219,'17233D20')],36)
    g.belt(.181,-.126,.013,SILVER,36)
    g.belt(.181,.064,.012,SILVER,36)
    g.belt(.19,.206,.009,AMBER,36)
    g.belt(.202,.265,.008,AMBER,36)
    slots(g,.19,.151,32,.008,.032,SILVER)
    for z in (.245,.267,.288,.311):
        g.belt(.164+(z-.245)*.17,z,.004,BLACK,36)
    for j in range(4):
        a=(j-1.5)*.81
        g.plate(rad(a)*.177+Z*(-.03),(.005,.018,.174),BLUE,Matrix.Rotation(a,3,'Z'))
    g.box((.174,0,-.046),(.054,.14,.302),COBALT,.009)
    g.box((.202,0,-.046),(.014,.108,.223),DARK,.003)
    for j in range(-4,5):g.plate((.214,0,-.046+j*.023),(.012,.11,.008),SILVER)
    g.section('Guide finder')
    g.tube((0,.19,-.165),(0,.19,.126),.034,STEEL,18)
    g.tube((0,.19,.126),(0,.19,.184),.041,DARK,18)
    g.tube((0,.19,.184),(0,.19,.186),.031,CYAN,16)
    glass(g,(0,0,.219),Z,.144)
    plugs(g,(.169,0,-.276),.122)
    return g.build()

def reflector():
    g=Body('O4')
    mount(g,.42,1.56)
    g.section('Focal package')
    g.spin(O,[(0,-.766),(.226,-.766,DARK),(.243,-.734,STEEL),(.248,-.63,BLUE),
        (.332,-.608,GOLD),(.347,-.59,SILVER),(.347,-.386,WHITE),
        (.369,-.363,COBALT),(.369,-.314,BLUE),(.348,-.303,AMBER),
        (.343,-.257,STEEL),(.328,-.248,BLACK),(.291,-.248,SILVER),(.285,-.294,DARK)],32)
    g.belt(.352,-.505,.025,AMBER)
    slots(g,.249,-.691,20,.027,.071,SILVER)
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
    return g.build()

parts=[wide(),camera(),compact(),reflector()]
for i,o in enumerate(parts):
    o.location.x=(-1.5,-.65,.32,1.49)[i]
    o['oa_role']='Optical bench'
    o['oa_paint']='Surface / sRGB + metallic'
    o.data.update()
bpy.context.view_layer.update()
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            for space in area.spaces:
                if space.type=='VIEW_3D':
                    space.shading.color_type='VERTEX'
                    space.shading.show_cavity=True
                    space.overlay.show_overlays=False
                    space.region_3d.view_distance=4.8
                    space.region_3d.view_rotation=V((1.,1.4,-1.)).to_track_quat('-Z','Y')
# Display colours belong to the geometry. Leave one editable joined mesh per instrument.
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(WORK/'Aurelis-OpticalBench.blend'),compress=True)
