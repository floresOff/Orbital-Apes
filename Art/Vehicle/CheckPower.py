"""Run in background Blender after exporting Power.py. Checks rigid parts, not a render."""
from pathlib import Path
from itertools import combinations
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import bpy

assert bpy.app.background
base=Path(__file__).resolve().parents[2]
path=base/'Build/SCUI/Aurelis-Power.blend'
if not path.is_file():path=Path(__file__).with_name('Aurelis-Power.blend')
bpy.ops.wm.open_mainfile(filepath=str(path),load_ui=False)
scene=bpy.context.scene
wings=[scene.objects[name] for name in ['S8A','S8B']+['S8 panel '+str(i) for i in range(3,9)]]
gear=[scene.objects[name] for name in ['S8','S8Rotor','S8Guide']]

def collider(obj):
    # The journals and bushings share their rotation axes on purpose.
    # Exclude only the knuckles, never any of the photovoltaic surface.
    keep=set(g.index for g in obj.vertex_groups if g.name!='Interleaved hinges')
    v=obj.data.vertices
    ig=[any(g.group in keep for g in p.groups) for p in v]
    if obj in gear:ig=[True]*len(v)
    faces=[p.vertices[:] for p in obj.data.polygons if ig[p.vertices[0]]]
    assert len(faces)>100
    return BVHTree.FromPolygons([obj.matrix_world@p.co for p in v],faces)

checked=0
sockets=0
worst=0.
violations=set()
for frame in range(1,50):
    scene.frame_set(frame)
    colliders={o:collider(o) for o in wings+gear}
    for l,r in combinations(wings+gear,2):
        if l not in wings:continue
        checked+=1
        if colliders[l].overlap(colliders[r]):violations.add((l.name,r.name))
    for j in range(len(wings)):
        sign=1 if j%2==0 else -1
        # The authoring basis exchanges the signs of both X and Y.
        journal=wings[j].matrix_world@Vector((.252,-sign*.016,0))
        sleeve=(wings[j-1].matrix_world@Vector((-.252,-sign*.016,0))
                if j else gear[2].matrix_world@Vector((.128,0,0)))
        worst=max(worst,(journal-sleeve).length)
        sockets+=1
print('S8 • frames',49,'pairs',checked,'intersections',sorted(violations),
      'socket pairs',sockets,'max error',worst,'m')
assert worst<=2e-6
assert not violations
