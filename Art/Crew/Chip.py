"""Orbital Apes • Chip / Чип. Authoring source for Blender 5.3.

Run from repository root with --background --factory-startup --threads 1
--python Art/Crew/Chip.py -- <owner-fbx> <output-directory>.
With no FBX the packed Chip.blend is the editable source of the rig.
The importer sees ordinary Generic FBX clips. No Python in the Player.
"""
import bpy
import sys
import math
from math import sin, cos, pi, acos, atan2, radians as rad
from mathutils import Vector, Matrix, Quaternion
from pathlib import Path

args = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
root = Path(__file__).resolve().parent
output = Path(args[1]).resolve() if len(args)>1 else root
output.mkdir(parents=True,exist_ok=True)
if args and args[0]!='-':
    fbx=Path(args[0]).resolve()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(fbx),use_anim=False)
    arm=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
    suit=next(o for o in bpy.context.scene.objects if o.type=='MESH')
    arm.name='FlightSuit'
    arm.data.name='FlightSuit'
    suit.name=suit.data.name='ChipBody'
    for b in arm.data.bones:
        b.name=b.name.split(':')[-1]
    for group in suit.vertex_groups:group.name=group.name.split(':')[-1]
    img=next(i for i in bpy.data.images if i.size[0]>16)
    img.name='ChipColor'
    img.pack()
    suit.active_material.name='Suit'
    # Stable rest-space coordinates for lids, eyes and mouth on the
    # skinned surface. The original unwrap and painting stay untouched.
    plane=suit.data.uv_layers.new(name='Expression')
    depth=suit.data.uv_layers.new(name='Depth')
    for loop in suit.data.loops:
        x,y,z=suit.data.vertices[loop.vertex_index].co
        plane.data[loop.index].uv=(x+.5,z)
        depth.data[loop.index].uv=(y+.5,0)
    suit.data.uv_layers.active_index=0
    # A rigid face and visor should follow the same pivot. The original
    # auto-weights left small contributions from clavicles on the ears.
    head=suit.vertex_groups['Head']
    for v in suit.data.vertices:
        x,y,z=v.co
        if z>.645 or (z>.637 and abs(x)>.124):
            for g in [w.group for w in v.groups]:
                suit.vertex_groups[g].remove([v.index])
            head.add([v.index],1,'REPLACE')
else:
    bpy.ops.wm.open_mainfile(filepath=str(root/'Chip.blend'),load_ui=False)
    arm=bpy.data.objects['FlightSuit']
    suit=bpy.data.objects['ChipBody']
    img=bpy.data.images['ChipColor']
    for item in list(bpy.data.objects):
        if item not in (arm,suit):bpy.data.objects.remove(item,do_unlink=True)
    arm.hide_set(False)
    arm.animation_data_clear()
    for a in list(bpy.data.actions):bpy.data.actions.remove(a)

# Fit both digit chains to the gloves. On the supplied auto-rig several
# fingers converge inside the wrist, and both thumbs are on the little
# finger side. Keep the 65 original names, hierarchy and bind surface.
def fit_gloves():
    pairs=[('Left',1),('Right',-1)]
    digits={'Index':(-.039,.460),'Middle':(-.006,.474),
            'Ring':(.028,.471),'Pinky':(.059,.454)}
    bpy.context.view_layer.objects.active=arm
    bpy.ops.object.mode_set(mode='EDIT')
    eb=arm.data.edit_bones
    for side,s in pairs:
        for name,(y,tip) in [*digits.items(),('Thumb',(-.088,.402))]:
            if name=='Thumb':
                coords=[(.334,-.027,.548),(.358,-.054,.546),(.377,-.071,.547),
                        (.396,-.085,.55),(.402,-.091,.55)]
            else:
                coords=[(.391+(tip-.391)*u,y,.546) for u in (0,.39,.69,.94,1)]
            for j in range(4):
                b=eb[side+'Hand'+name+str(j+1)]
                b.use_connect=False
                x,y,z=coords[j]
                b.head=(x*s,y,z)
                x,y,z=coords[j+1]
                b.tail=(x*s,y,z)
    bpy.ops.object.mode_set(mode='OBJECT')
    for b in arm.data.bones:
        if 'Hand' in b.name and not suit.vertex_groups.get(b.name):
            suit.vertex_groups.new(name=b.name)
    def transition(a,b,x):return max(0,min(1,(x-a)/(b-a)))
    for v in suit.data.vertices:
        x,y,z=v.co
        k='Left' if x>0 else 'Right'
        x=abs(x)
        if x<.283 or z>.627:continue
        for g in [w.group for w in v.groups]:
            suit.vertex_groups[g].remove([v.index])
        def put(name,weight):
            if weight>.000001:suit.vertex_groups[k+name].add([v.index],weight,'REPLACE')
        wrist=transition(.289,.337,x)
        put('ForeArm',1-wrist)
        name=min(digits,key=lambda n:abs(digits[n][0]-y))
        u=(x-.391)/(digits[name][1]-.391)
        if y<-.053 and x<.41:
            name='Thumb'
            u=((x-.334)*.7+(-y-.027)*.77)/.09
        a=transition(-.24,.15,u)
        b=transition(.19,.57,u)
        c=transition(.56,.84,u)
        put('Hand',wrist*(1-a))
        for j,h in enumerate((a-b,b-c,c),1):
            put('Hand'+name+str(j),h*wrist)
    # Keep boot soles rigid during knee flexion and let the soft cuff
    # blend up to the shin. The digit chain still bends at toe-off.
    for v in suit.data.vertices:
        x,y,z=v.co
        if z>.175:continue
        side='Left' if x>0 else 'Right'
        for g in [w.group for w in v.groups]:
            suit.vertex_groups[g].remove([v.index])
        cuff=transition(.099,.173,z)
        toe=transition(.051,.114,-y)*(1-cuff)
        for group,value in [('ToeBase',toe),('Foot',1-cuff-toe),('Leg',cuff)]:
            if value>.000001:suit.vertex_groups[side+group].add([v.index],value,'REPLACE')
    suit.data.update()
fit_gloves()

scene=bpy.context.scene
scene.render.fps=24
bpy.context.preferences.filepaths.save_version=0
bpy.context.view_layer.objects.active=arm
TAU=math.tau
V=Vector
X,Y,Z=(V(a) for a in ((1,0,0),(0,1,0),(0,0,1)))
def rot(x=0,y=0,z=0):
    return Quaternion(Z,rad(z))@Quaternion(X,rad(x))@Quaternion(Y,rad(y))

def bound(x,a=0,b=1):return min(b,max(a,x))
def ease(t,a,b):
    v=bound((t-a)/(b-a))
    return v*v*(3-2*v)
def beat(t,a,b,c):return ease(t,a,b)*(1-ease(t,b,c))
def reach(t,a,b,c,d):return ease(t,a,b)*(1-ease(t,c,d))

# Directions in Blender space. The visor looks along -Y. Pose bones
# rotate in their own rolled bases, so solve here then change basis.
bones=arm.pose.bones
axes={b.name:b.bone.matrix_local.to_quaternion() for b in bones}
sides=[('Left',1),('Right',-1)]
for b in bones:b.rotation_mode='QUATERNION'
def joint(b,q):
    a=axes[b]
    bones[b].rotation_quaternion=a.inverted()@q@a

def limb(side,length):
    p,q,r=(arm.data.bones[side+n].head_local for n in length)
    return (p.copy(),q-p,r-q)
legs={k:limb(k,['UpLeg','Leg','Foot']) for k,_ in sides}
arms={k:limb(k,['Arm','ForeArm','Hand']) for k,_ in sides}

def solve(links,at,bend):
    a,b,c=links
    offset=at-a
    l=bound(offset.length,abs(b.length-c.length)+.006,b.length+c.length-.00003)
    axis=offset.normalized()
    d=(b.length_squared+l*l-c.length_squared)/(2*l)
    radial=(bend-axis*axis.dot(bend)).normalized()
    first=axis*d+radial*math.sqrt(max(0,b.length_squared-d*d))
    second=axis*l-first
    return b.rotation_difference(first),c.rotation_difference(second)

class Pose:
    def __init__(self):
        self.offset=V((0,0,-.009))
        self.legs={}
        self.arms={}
        self.centre=(0,0,0)
        self.look=(0,0,0)
        self.gaze=(0,0,0)
        self.clavicle=0
    def leg(self,k,s,fwd=0,lift=0,flex=0,side=0,toe=0,yaw=0):
        self.legs[k]=(V((.078*s+s*side,-.006-fwd,.10737+lift)),rot(flex,0,s*yaw),toe)
    def hand(self,k,s,drop=68,swing=0,fold=14,twist=0,wrist=0,grip=.21,elbow=0):
        # Rest arms point sideways. Independent shoulder, forearm and
        # wrist keep the gloves clear of the legs and the oxygen pack.
        up=rot(-swing,drop*s,elbow*s)
        low=rot(-fold)@up
        hand=rot(-wrist)@low@rot(-twist)
        self.arms[k]=(up,low,hand,grip)
    def reach(self,k,s,target,tip,palm,guide,weight,curl=.65):
        # Wrist and palm in character metres. The pole points the elbow
        # away from the torso through the whole throw of the gesture.
        if weight<=0:return
        pitch,lean,yaw=self.centre
        ori=Quaternion()
        shift=self.offset.copy()
        for b,w in zip(('Spine','Spine1','Spine2'),(.23,.43,.34)):
            pivot=arm.data.bones[b].head_local
            turn=rot(pitch*w,lean*w,yaw*w)
            shift+=ori@(pivot-turn@pivot)
            ori=ori@turn
        inverse=ori.inverted()
        a,b=solve(arms[k],inverse@(V(target)-shift),inverse@V(guide))
        direction=inverse@V(tip).normalized()
        palm_normal=inverse@V(palm).normalized()
        hand=(s*X).rotation_difference(direction)
        cross=direction.cross(hand@-Z)
        turn=atan2(cross.dot(palm_normal),(hand@-Z).dot(palm_normal))
        hand=Quaternion(direction,turn)@hand
        if k not in self.arms:self.hand(k,s)
        u,l,h,c=self.arms[k]
        self.arms[k]=(u.slerp(a,weight),l.slerp(b,weight),h.slerp(hand,weight),c+(curl-c)*weight)
    def build(self):
        bones['Hips'].location=axes['Hips'].inverted()@self.offset
        joint('Hips',Quaternion())
        pitch,lean,yaw=self.centre
        for b,w in zip(('Spine','Spine1','Spine2'),(.23,.43,.34)):
            joint(b,rot(pitch*w,lean*w,yaw*w))
        for b,w in zip(('Neck','Head'),(.32,.68)):
            joint(b,rot(self.look[0]*w,self.look[1]*w,self.look[2]*w))
        for k,s in sides:
            if k not in self.legs:self.leg(k,s)
            if k not in self.arms:self.hand(k,s)
            p,foot,toe=self.legs[k]
            thigh,shin=solve(legs[k],p-self.offset,V((s*.05,-1,0)))
            joint(k+'UpLeg',thigh)
            joint(k+'Leg',thigh.inverted()@shin)
            joint(k+'Foot',shin.inverted()@foot)
            joint(k+'ToeBase',rot(toe))
            joint(k+'Shoulder',rot(0,-s*self.clavicle,0))
            upper,lower,palm,curl=self.arms[k]
            joint(k+'Arm',upper)
            joint(k+'ForeArm',upper.inverted()@lower)
            joint(k+'Hand',lower.inverted()@palm)
            for digit,strength in (('Thumb',.38),('Index',.84),('Middle',1),('Ring',1),('Pinky',.8)):
                for j,angle in enumerate((32,42,19),1):
                    joint(k+'Hand'+digit+str(j),rot(0,s*angle*strength*curl,0))

def flight(kind,t):
    p=Pose()
    w=TAU*t
    breath=sin(w)
    p.centre=(-8+breath*.8,1.3*sin(w),-.6*cos(w))
    p.offset=V((0,0,-.061+.002*breath))
    p.look=(9-2*breath,1.9*sin(w),2.5*cos(w))
    reach_y=0
    clench=.55
    if kind=='Checklist':
        q=reach(t,.05,.22,.52,.78)
        p.look=(7+14*q,-4*q,-34*q)
        reach_y=q
    elif kind=='Lookout':
        q=reach(t,.05,.29,.72,1)
        p.look=(10-18*q,7*q,44*q)
        p.centre=(-7,4*q,10*q)
    elif kind=='Acceleration':
        p.centre=(-14+sin(4*w),0,1.3*sin(3*w))
        p.offset.z-=.026+.004*sin(3*w)
        p.look=(9+sin(3*w)*1.6,1.5*sin(2*w),2*cos(w))
        p.clavicle=6
        clench=.98
    elif kind=='Weightless':
        p.offset.z+=.028+.013*breath
        p.look=(1+6*sin(2*w),7*sin(w),17*cos(w))
        p.centre=(-8+breath*3,3*cos(w),3*sin(w))
        clench=.15
    elif kind=='Alarm':
        p.clavicle=8+2*sin(2*w)
        p.look=(12+4*cos(2*w),4*sin(3*w),19*sin(w))
        p.centre=(-13+3*sin(4*w),4*sin(2*w),3*cos(w))
        p.offset.z-=.008
    elif kind=='Touchdown':
        dip=beat(t,.0,.08,.28)
        cheer=reach(t,.21,.45,.73,.96)
        p.centre=(-8+20*dip-6*cheer,5*sin(w),0)
        p.look=(9+10*dip-18*cheer,6*cheer,7*sin(w))
        p.offset.z+=-.032*dip+.022*cheer
    for k,s in sides:
        p.leg(k,s,.137,.015,-14,.03,0,9)
        p.hand(k,s,64,16+2*breath,63,11,5,clench)
        if kind=='Checklist' and s<0:
            p.hand(k,s,65,21+39*reach_y,59-38*reach_y,16+28*reach_y,6,.35)
        if kind=='Alarm':
            p.hand(k,s,53,33+4*s*sin(w),80,26,-9,.45)
        if kind=='Touchdown':
            p.hand(k,s,64-32*cheer,16+91*cheer,63-18*cheer,18,-2,.78)
        if kind=='Weightless':
            p.hand(k,s,44+9*s*sin(w),37+12*s*cos(w),57+7*sin(w),26,9,.1)
    return p

def stroll(kind,t):
    p=Pose()
    w=TAU*t
    run=kind=='Run'
    sneak=kind=='CrouchWalk'
    climb=kind=='Climb'
    swing=sin(w)
    contact=.34 if run else .50
    stride=.77 if run else .39 if sneak else .49
    deep=.078 if sneak else .048 if run else .032
    side=.009 if run else .018
    osc=-cos((t-contact*.5)*2*TAU)
    p.offset=V((side*sin(TAU*(t+.25-contact*.5)),0,-deep+(-.018 if run else -.019)*osc))
    p.centre=(15 if run else 31 if sneak else 5,2.1*cos(w),(-9 if run else -6)*cos(w))
    p.look=(-10 if run else -14 if sneak else -4,-1.7*cos(w),3*cos(w))
    if climb:
        p.centre=(8,0,0)
        p.look=(-23,0,0)
        p.offset=V((.012*swing,0,-.06+.01*sin(2*w)))
    for k,s in sides:
        u=(t+(0 if s==1 else .5))%1
        half=contact*stride/2
        if u<contact:
            fwd=half-u*stride
            lift=0
            toe=0
        else:
            f=(u-contact)/(1-contact)
            fwd=half*(2*ease(f,0,1)-1)-.023*sin(TAU*f)
            lift=(.122 if run else .056)*sin(pi*f)**1.5
            toe=(40 if run else 23)*beat(f,.02,.34,.81)
        p.leg(k,s,fwd,lift,toe,.014,-.48*toe,4)
        drive=-s*cos(w-.13)
        p.hand(k,s,66,(42 if run else 26)*drive-8,43 if run else 21,10,3,.72 if run else .4)
        if climb:
            p.leg(k,s,.105-.045*max(0,s*cos(w)),.081+.070*swing*s,-7,.025)
            p.hand(k,s,71,68-s*26*swing,31,66,6,.83-.52*max(0,s*cos(w)))
    return p

def waiting(t):
    p=Pose()
    w=TAU*t
    p.offset=V((.008*sin(w),0,-.013+.003*sin(2*w)))
    p.centre=(1+1.4*sin(2*w),1.2*sin(w),2*cos(w))
    p.look=(-3+1.6*sin(2*w-.25),-3*sin(w),5*cos(w))
    for k,s in sides:
        p.leg(k,s,0,0,0,.012,0,6)
        p.hand(k,s,68+2*s*sin(w),-4,21+sin(w)*4,6,0,.42)
    return p

def expedition(kind,t):
    p=waiting(t)
    w=TAU*t
    if kind=='Wave':
        f=reach(t,.0,.24,.8,1)
        p.centre=(2,-6*f,-9*f)
        p.look=(-5,12*f,14*f)
        p.reach('Right',-1,(-.307,-.029,.58),(.21*sin(3*w)-.84,-.32,1),(0,-1,.1),(-1,.35,-1),f,.06)
    elif kind=='Salute':
        f=reach(t,.04,.27,.68,.94)
        p.centre=(-4*f,0,-6*f)
        p.look=(-8*f,3*f,8*f)
        p.reach('Right',-1,(-.222,-.166,.578),(-.09,-.78,1),(-1,0,.1),(-1,-.25,-1),f,.1)
    elif kind=='Survey':
        q=reach(t,.06,.24,.77,1)
        p.centre=(6*q,-4*q,17*q)
        p.look=(-9*q,-3*q,28*q*cos(w))
        p.hand('Left',1,68-7*q,16*q,22+55*q,15*q,3,.44,-28*q)
        p.hand('Right',-1,70-3*q,8*q,19+58*q,16*q,0,.33,-52*q)
    elif kind in ('Sample','Service','Flag'):
        f=reach(t,.04,.33,.68,.97)
        down=reach(t,.15,.41,.58,.84)
        collect=kind=='Sample'
        if collect:
            p.offset=V((-.016*f,-.011*f,-.011-.149*f))
            p.leg('Left',1,.098*f,0,0,.026+f*.036,0,8)
            p.leg('Right',-1,-.162*f,.064*f,42*f,.032,-18*f)
            p.centre=(36*f+13*down,-7*f,8*f)
            p.look=(15*f-10*down,8*f,-18*f)
            p.hand('Left',1,67,4*f,14+15*f,24,0,.44,0)
            p.reach('Right',-1,(-.177,-.256,.246-.079*down),(.09,-.42,-1),(1,-.25,.25),(-1,0,0),f,.12+.84*ease(t,.47,.56))
        elif kind=='Flag':
            press=beat(t,.28,.46,.74)
            p.offset.z-=.051*press
            p.centre=(2+7*press,3*f,8*f)
            p.look=(-4*f+6*press,-3*f,14*f)
            p.reach('Left',1,(.091,-.16,.401-.086*press),(-.68,-1,.29),(-1,.5,-.05),(.58,0,-1),f,.94)
            p.reach('Right',-1,(-.082,-.16,.474-.092*press),(.59,-1,-.11),(1,.25,.07),(-.62,0,-1),f,.92)
        else:
            p.centre=(15*f,2*sin(3*w),-11*f)
            p.look=(7*f,11*f,-6*f)
            p.hand('Right',-1,67+17*f,53*f+10*down,19+21*f,17+41*sin(3*w)*f,-5,.81*f,-6*f)
            p.hand('Left',1,67+16*f,40*f,21+23*f,13,3,.31,-27*f)
    elif kind in ('Jump','Airborne','Land'):
        if kind=='Jump':
            crouch=beat(t,0,.4,.92)
            spring=ease(t,.47,1)
        elif kind=='Land':
            crouch=beat(t,0,.24,.93)
            spring=1-ease(t,0,.37)
        else:
            crouch=0
            spring=1
        p.offset.z-=crouch*.09
        p.centre=(4+crouch*28,-3*spring,-6*spring)
        p.look=(5-16*spring,4*spring,0)
        for k,s in sides:
            p.leg(k,s,(.052*s-.022)*spring,(.056-.018*s)*spring,(9-7*s)*spring,.018)
            p.hand(k,s,70-48*spring,-34*crouch+(35-32*s)*spring,18,18,0,.2)
    elif kind in ('Grab','Egress','Board','PushOff'):
        latch=1
        if kind in ('Board','Egress'):
            u=t if kind=='Board' else 1-t
            door=ease(u,.02,.84)
            swing=sin(pi*door)
            p.offset.z-=.047*swing
            p.centre=(11-28*door,6*swing,28*swing)
            p.look=(-18+29*door,-7*swing,19*swing)
            for k,s in sides:
                p.leg(k,s,.078+.045*s*swing,.032+(.06+.047*s)*swing,-8,.03)
                p.hand(k,s,73-33*door,73-25*door+16*s*swing,32-17*swing,46,3,.92-.6*door)
        else:
            if kind=='PushOff':latch=1-ease(t,.28,.91)
            p.centre=(4-8*(1-latch),1,0)
            p.look=(-13,3,7*sin(w))
            for k,s in sides:
                p.leg(k,s,.051*s,.043+s*.016,9,.022)
                p.hand(k,s,38+36*latch,31+39*latch,24+14*latch,50*latch,0,.15+.81*latch)
    elif kind in ('Drift','Thrust','Brake','Swim'):
        boost=kind in ('Thrust','Brake')
        p.centre=(5+3*sin(w),3*cos(w),5*sin(w))
        p.look=(-11+7*sin(w),2*cos(w),9*sin(w))
        for k,s in sides:
            p.leg(k,s,.04+.037*s*cos(w),.05+.025*s*sin(w),9,.031)
            p.hand(k,s,63 if boost else 40+7*s*sin(w),15+14*s*cos(w),46 if boost else 23,18,0,.77 if boost else .19)
            if kind=='Brake':
                p.leg(k,s,.092,.057,-6,.032)
                p.hand(k,s,59,46,24,7,5,.79)
            if kind=='Swim':
                p.leg(k,s,.06*s*sin(w),.034+.016*s*cos(w),18,.021)
                p.hand(k,s,44-20*cos(w),39+61*sin(w),36-21*cos(w),60,0,.21)
    return p

# Lengths in intervals. One duplicated end key per loop for interpolation.
LOOPS={'Idle':108,'Walk':18,'Run':13,'CrouchWalk':24,'Climb':24,
       'Airborne':28,'Grab':55,'Drift':76,'Thrust':22,'Brake':24,'Swim':28,
       'InSeat':90,'Acceleration':24,'Weightless':92,'Alarm':31}
ONCE={'Wave':45,'Salute':39,'Survey':62,'Sample':65,'Service':46,
      'Flag':54,'Jump':9,'Land':11,'Egress':34,'Board':34,'PushOff':15,
      'Checklist':60,'Lookout':83,'Touchdown':52}
def perform(name,t):
    if name=='Idle':return waiting(t)
    if name in ('Walk','Run','CrouchWalk','Climb'):return stroll(name,t)
    if name in ('InSeat','Acceleration','Weightless','Alarm','Checklist','Lookout','Touchdown'):
        return flight(name,t)
    return expedition(name,t)

# Small EVA kit modelled on the axes of the supplied suit. Mesh colours
# survive FBX import. Hardware, pressure glass and jets stay detachable.
import bmesh
shell=(.885,.91,.934)
metal=(.38,.47,.59)
navy=(.046,.102,.22)
seal=(.037,.049,.081)
orange=(.96,.29,.092)
blue=(.089,.275,.72)
gold=(.98,.60,.155)
ice=(.17,.92,1.)
lens=(.839,.979,1.)
class Module:
    def __init__(self):
        self.v=[]
        self.faces=[]
        self.color=[]
        self.smooth=[]
    def patch(self,points,faces,tone,smooth=False):
        first=len(self.v)
        self.v.extend(points)
        for f in faces:
            self.faces.append(tuple(first+i for i in f))
            self.color.append(tone)
            self.smooth.append(smooth)
    def box(self,p,size,r,tone,tilt=0):
        m=bmesh.new()
        bmesh.ops.create_cube(m,size=1)
        for v in m.verts:v.co=V([v.co[i]*size[i] for i in range(3)])
        if r:
            bmesh.ops.bevel(m,geom=list(m.edges),offset=r,segments=2,affect='EDGES')
        m.verts.index_update()
        turn=rot(tilt)
        self.patch([V(p)+turn@v.co for v in m.verts],[[v.index for v in f.verts] for f in m.faces],tone)
        m.free()
    def tube(self,p,axis,r1,r2,material,n=20):
        d=V(axis).normalized()
        a=d.orthogonal().normalized()
        b=d.cross(a)
        circle=[a*cos(i*TAU/n)+b*sin(i*TAU/n) for i in range(n)]
        pts=[V(p)+v*r1 for v in circle]+[V(p)+V(axis)+v*r2 for v in circle]
        self.patch(pts,[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)],material,True)
        self.patch(pts,[list(reversed(range(n))),list(range(n,n*2))],material)
    def dome(self,t0,t1,k,material,steps=2):
        n=48
        def row(t):
            return [V((.294*sin(t)*sin(a),-.002-.285*cos(t),
                       .813+.227*sin(t)*cos(a))) for a in [TAU*i/n for i in range(n)]]
        for j in range(steps):
            def ring(t):
                centre=V((0,-.002,.813))
                return [centre+(x-centre)*k for x in row(t)]
            a=ring(t0+(t1-t0)*j/steps)
            b=ring(t0+(t1-t0)*(j+1)/steps)
            self.patch(a+b,[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)],material,True)
    def mount(self,name,bone):
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata(self.v,[],self.faces)
        mesh.update()
        obj=bpy.data.objects.new(name,mesh)
        scene.collection.objects.link(obj)
        colours=mesh.color_attributes.new(name='Enamel',type='BYTE_COLOR',domain='CORNER')
        slots={}
        for poly,col,smooth in zip(mesh.polygons,self.color,self.smooth):
            if col not in slots:
                slots[col]=len(mesh.materials)
                label='Paint '+str(col)
                mat=bpy.data.materials.get(label) or bpy.data.materials.new(label)
                mat.diffuse_color=tuple(c**2.2 for c in col)+(1,)
                mesh.materials.append(mat)
            poly.material_index=slots[col]
            for i in poly.loop_indices:
                colours.data[i].color_srgb=col+(1,)
            poly.use_smooth=smooth
        if name in ('Helmet','Visor'):
            bm=bmesh.new()
            bm.from_mesh(mesh)
            bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000001)
            bm.to_mesh(mesh)
            bm.free()
        obj.parent=arm
        obj.parent_type='BONE'
        obj.parent_bone=bone
        bpy.context.view_layer.update()
        obj.matrix_world=Matrix.Identity(4)
        bpy.context.view_layer.update()
        return obj

for b in bones:b.matrix_basis=Matrix.Identity(4)
bpy.context.view_layer.update()
def life_support():
    kit=Module()
    kit.box((0,.121,.437),(.236,.114,.315),.028,navy)
    kit.box((0,.182,.439),(.193,.076,.298),.021,shell)
    kit.box((0,.219,.503),(.16,.016,.092),.006,metal)
    kit.box((0,.23,.503),(.143,.012,.075),.003,seal)
    for i in range(6):
        kit.box((-.054+i*.022,.238,.502),(.012,.008,.047),.002,metal)
    kit.box((0,.222,.421),(.18,.014,.026),.003,orange)
    kit.box((0,.218,.36),(.146,.016,.04),.005,navy)
    for i in range(4):kit.box((-.047+i*.031,.229,.36),(.018,.006,.014),.001,ice)
    for s in (-1,1):
        for z,h,r,t in [(.325,.195,.037,shell),(.48,.021,.039,orange),
                        (.518,.023,.037,metal),(.315,.024,.039,metal),
                        (.342,.012,.038,blue),(.538,.016,.026,navy)]:
            kit.tube((s*.115,.149,z),(0,0,h),r,r,t,12)
        for z in (.329,.508):
            kit.tube((s*.123,.15,z),(s*.039,0,0),.017,.023,navy,12)
            kit.tube((s*.162,.15,z),(s*.005,0,0),.019,.017,seal,12)
        kit.tube((s*.11,.15,.324),(s*.009,0,-.047),.022,.032,seal,16)
        kit.tube((s*.119,.15,.278),(s*.002,0,-.012),.032,.034,metal,16)
        kit.tube((s*.121,.15,.266),(0,0,-.002),.026,.026,seal,16)
    return kit.mount('LifePack','Spine1')
def helmet():
    cap=Module()
    cap.dome(1.265,pi-.001,1,shell,15)
    cap.dome(1.128,1.305,1.013,navy,4)
    cap.dome(1.105,1.145,1.018,seal,2)
    cap.dome(1.267,1.31,1.02,orange,2)
    cap.dome(1.448,1.491,1.004,metal,1)
    cap.dome(2.23,2.4,1.01,blue,3)
    cap.box((0,.264,.794),(.153,.064,.089),.017,navy)
    for z in (.777,.794,.811):cap.box((0,.298,z),(.11,.009,.006),.002,metal)
    for s in (-1,1):
        for x,w,r,t in [(.265,.037,.089,seal),(.293,.019,.082,metal),
                        (.309,.016,.067,shell),(.324,.006,.039,blue),
                        (.33,.002,.023,navy)]:
            cap.tube((s*x,.022,.801),(s*w,0,0),r,r,t,32)
        cap.box((s*.165,-.095,.959),(.089,.069,.061),.013,navy,-6)
        cap.box((s*.187,-.128,.972),(.068,.086,.051),.012,metal,-4)
        cap.box((s*.187,-.173,.969),(.061,.019,.044),.006,seal,-4)
        cap.box((s*.187,-.185,.969),(.047,.009,.026),.003,lens,-4)
        cap.box((s*.277,.062,.885),(.02,.042,.022),.005,ice if s>0 else orange)
    return cap.mount('Helmet','Head')

life=life_support()
hat=helmet()
glass=Module()
glass.dome(.001,1.13,1.009,(.22,.65,.82),15)
visor=glass.mount('Visor','Head')

def sampler():
    # The plug bit is at 270 mm along the outside edge of the glove.
    c=Module()
    c.tube((-.371,.008,.505),(-.116,0,0),.021,.021,navy,14)
    c.tube((-.454,.008,.505),(-.072,0,0),.026,.028,orange,14)
    c.tube((-.52,.008,.505),(-.059,0,0),.019,.015,metal,14)
    c.tube((-.56,.008,.505),(-.004,0,0),.022,.022,shell,14)
    c.box((-.496,.023,.494),(.046,.032,.024),.003,seal)
    c.box((-.491,.022,.480),(.024,.023,.003),.001,ice)
    return c.mount('Sampler','RightHand')
bit=sampler()

# Bake one compact transport take. The importer splits it by the labels
# written below. This avoids repeating 65 skeleton bindings for every motion.
def program():
    take=bpy.data.actions.new('Pilot')
    arm.animation_data_create()
    arm.animation_data.action=take
    timeline=[]
    order=dict(LOOPS,**ONCE)
    samples={}
    start=1
    for name,length in order.items():
        scene.timeline_markers.new(name,frame=start)
        timeline.append((name,start,start+length,name in LOOPS))
        for frame in range(length+1):
            motion=perform(name,frame/length)
            motion.build()
            for b in bones:
                if b.name.endswith('_End') or b.name.endswith('4'):continue
                history=samples.setdefault(b.name,[])
                q=b.rotation_quaternion.copy()
                if history and q.dot(history[-1][1])<0:q.negate()
                history.append((frame+start,q,b.location.copy()))
        start+=length+2
    # Rotation keys on every animated joint, translation on hips only.
    for bone,records in samples.items():
        b=bones[bone]
        for frame,q,move in records:
            b.rotation_quaternion=q
            b.keyframe_insert(data_path='rotation_quaternion',frame=frame,group=bone)
            if bone=='Hips':
                b.location=move
                b.keyframe_insert(data_path='location',frame=frame,group=bone)
    scene.frame_start=1
    scene.frame_end=start-2
    scene.frame_set(1)
    bpy.context.view_layer.update()
    with (output/'ChipTakes.tsv').open('w',encoding='utf-8',newline='') as f:
        for name,a,b,cycle in timeline:
            print(name,a-1,b-1,int(cycle),sep='\t',file=f)
    print(len(order),'motions',scene.frame_end,'frames')
    return timeline

def publish():
    for m in list(scene.timeline_markers):scene.timeline_markers.remove(m)
    timeline=program()
    # Store only relative paths and pack the original JPEG byte-for-byte.
    (output/'ChipColor.jpg').write_bytes(bytes(img.packed_file.data))
    img.filepath_raw='//ChipColor.jpg'
    # Assigning filepath here reloads the file relative to the old blend location.
    # The original pixels are embedded and our output may be in a new folder.
    bpy.data.use_autopack=False
    if img.packed_files:
        img.packed_files[0].filepath='//ChipColor.jpg'
    arm.show_in_front=False
    arm.hide_render=True
    arm.hide_set(True)
    bit.hide_set(True)
    visor.hide_set(True)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                sp=area.spaces.active
                sp.shading.color_type='TEXTURE'
                sp.overlay.show_overlays=False
                sp.region_3d.view_distance=1.8
                sp.region_3d.view_location=(0,0,.51)
                sp.region_3d.view_rotation=V((.47,1.53,-.19)).to_track_quat('-Z','Y')
    bpy.ops.wm.save_as_mainfile(filepath=str(output/'Chip.blend'),compress=False,relative_remap=False)
    # Combine the palette into one vertex-painted slot per rigid assembly.
    for obj in [life,hat,visor,bit]:
        obj.data.materials.clear()
        mat=bpy.data.materials.new(obj.name+'Finish')
        obj.data.materials.append(mat)
    for obj in scene.objects:
        obj.hide_render=False
        obj.hide_set(False)
        obj.select_set(True)
    arm.animation_data.action=None
    for b in bones:b.matrix_basis=Matrix.Identity(4)
    bpy.context.view_layer.update()
    arm.animation_data.action=bpy.data.actions['Pilot']
    # Preserve the binding pose for rigid children at export.
    scene.frame_set(1)
    bpy.ops.export_scene.fbx(filepath=str(output/'Chip.fbx'),use_selection=True,
        global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',axis_up='Y',object_types={'ARMATURE','MESH'},
        mesh_smooth_type='FACE',colors_type='SRGB',bake_space_transform=False,
        use_custom_props=False,add_leaf_bones=False,armature_nodetype='NULL',
        use_armature_deform_only=False,use_mesh_modifiers=False,
        bake_anim=True,bake_anim_use_all_bones=False,bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,bake_anim_simplify_factor=.45,path_mode='STRIP',embed_textures=False)
    # Blender records absolute export and file-browser paths as well as
    # relative links. Remove the local author directory from both binaries
    # without changing FBX offsets. Blender accepts gzip natively.
    import gzip
    for name in ['Chip.blend','Chip.fbx']:
        dest=output/name
        raw=dest.read_bytes()
        directories=[str(output),str(Path.home())]
        for folder in sorted(directories,key=len,reverse=True):
            for path in [folder,folder.replace('\\','/')]:
                marker=path.encode('utf-8')
                relative=('./Crew'+'_'*(len(marker)-6)).encode('ascii')
                if len(relative)==len(marker):raw=raw.replace(marker,relative)
        dest.write_bytes(gzip.compress(raw,compresslevel=5,mtime=0) if name.endswith('.blend') else raw)
    bpy.ops.wm.open_mainfile(filepath=str(output/'Chip.blend'),load_ui=False)
    assert len(bpy.data.objects['FlightSuit'].pose.bones)==65
    assert bpy.data.images['ChipColor'].packed_file
    assert len(bpy.context.scene.timeline_markers)==len(timeline)
    for name in ['Chip.blend','Chip.fbx','ChipColor.jpg']:
        print(name,(output/name).stat().st_size)
if __name__=='__main__':publish()
