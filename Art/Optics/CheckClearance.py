"""Meter-scale articulation check for the O4 bay using Blender BVH intersections."""
import bpy
import math
from mathutils import Quaternion, Vector
from mathutils.bvhtree import BVHTree
from pathlib import Path
assert bpy.app.background
bpy.ops.wm.open_mainfile(filepath=str(Path.cwd()/'Build/SCUI/Aurelis-DozorBay.blend'),load_ui=False)
parts={s:bpy.data.objects['O4'+s] for s in ['', 'Lid','LidB','Slide','Shoe','Fork','Tube']}
def tree(k,t=0,yaw=0,tilt=0):
    ob=parts[k]
    m=ob.data
    turn=Quaternion((0,0,1),math.radians(ob.get('oa_travel_deg',0)*t+yaw))
    if k=='Tube':turn=turn@Quaternion((0,-1,0),math.radians(tilt))
    v=Vector((-ob.get('oa_travel_m',0.)*t,0,0))
    return BVHTree.FromPolygons([turn@p.co+v for p in m.vertices],[list(f.vertices) for f in m.polygons])
def sections(o,tris):
    m=parts[o].data
    return ','.join({str(parts[o].vertex_groups[m.vertices[m.polygons[i].vertices[0]].groups[0].group].name) for i in tris})
hits=set()
def check(k,other,t,a,b):
    pairs=a.overlap(b)
    if pairs:
        aa,bb=zip(*pairs)
        hit=(k+' '+sections(k,aa),other+' '+sections(other,bb))
        if hit in hits:return
        hits.add(hit)
        print(hit,t,'triangles',len(pairs))
fixed={k:tree(k) for k in parts}
for i in range(13):
    for k in ('Lid','LidB'):
        a=tree(k,i/12)
        for q,b in fixed.items():
            if k!=q:check(k,q,i,a,b)
        if i==12: fixed[k]=a
for i in range(17):
    for k in ('Slide','Shoe','Fork','Tube'):
        a=tree(k,i/16)
        for q in ('','Lid','LidB','Slide','Shoe','Fork'):
            if q==k:continue
            check(k,q,i,a,tree(q,i/16) if q in ('Slide','Shoe','Fork') else fixed[q])
        if i==16: fixed[k]=a
for yaw in (0,-48,90,135,180):
    for tilt in (0,15,29,60,78,90,104,121,125):
        a=tree('Tube',1,yaw,tilt)
        for q in ('','Lid','LidB','Slide','Shoe','Fork'):
            check('Tube',q,(yaw,tilt),a,tree(q,1,yaw) if q=='Fork' else fixed[q])
print('Total pairs with contact:',len(hits))
assert not hits, "Optical bay interference"
