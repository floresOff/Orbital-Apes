"""Orbital Apes | Vehicle hardware. Run in Blender 5.3 with --background --factory-startup.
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

    def build(self, prefix='Optic'):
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
        filepath=str(FBX/(prefix+self.code+'.fbx'))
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


def save_workbench(parts, label, name, distance, direction=(1.,1.4,-1.)):
    for o in parts:
        o['oa_role']=label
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
                        space.region_3d.view_distance=distance
                        space.region_3d.view_rotation=V(direction).to_track_quat('-Z','Y')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(WORK/name),compress=True)
