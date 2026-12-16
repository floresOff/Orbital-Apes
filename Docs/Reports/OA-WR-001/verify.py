"""Offline checks for OA-WR-001. Does not require Unity or change project content."""
import csv
from itertools import product
from pathlib import Path
import numpy as np

root=Path(__file__).parent
rng=np.random.default_rng(0xE171A001)
R=1200000
worst=0
# Compare the shader's small tangent delta with projection of an absolute point.
# Include vertices near all twelve cube edges and all eight corners.
for axis,sign,spacing in product(range(3),(-1,1),(.32,1,3.8,8)):
    basis=np.roll(np.eye(3),-axis,axis=0)
    xy=rng.uniform(-.999,.999,(2048,2))
    xy[:8]=np.array(list(product((-1,1),repeat=2))*2)
    xy[8:12]=[[1,0],[-1,0],[0,1],[0,-1]]
    eye=R*(sign*basis[0]+xy@basis[1:])
    n=eye/np.linalg.norm(eye,axis=1)[:,None]
    east=np.cross(n,basis[1])
    east/=np.linalg.norm(east,axis=1)[:,None]
    north=np.cross(east,n)
    cell=xy*(R/spacing)
    anchor=np.floor(cell)
    uv=rng.uniform(-30,30,cell.shape)
    projected=(anchor+uv)*spacing
    candidate=R*sign*basis[0]+projected@basis[1:]
    exact=candidate*(R/np.linalg.norm(candidate,axis=1))[:,None]
    delta=((uv.astype('f')-(cell-anchor).astype('f'))*spacing)@basis[1:].astype('f')
    cube=eye.astype('f')+delta
    for tangent in (east,north):
        ref=(exact*tangent).sum(1)
        result=(delta*tangent.astype('f')).sum(1)*(R/np.linalg.norm(cube,axis=1))
        worst=max(worst,float(np.max(np.abs(ref-result))))
assert worst<.001, worst
print("49152 local projections, maximum tangent component error (m)",worst)
# Verify two-texel addressing is disjoint even at all capacity limits.
limit=np.array([65536]*3+[32768]*7)
assert 2*sum(limit)==1024*832
for tier in ("Performance","High","Ultra"):
    with (root/f"{tier}-counts.csv").open() as f:
        rows={r[0]:np.array(r[1:],dtype=int) for r in csv.reader(f)}
    assert all(len(v)==10 and np.all(v>=0) and np.all(v<limit) for v in rows.values())
    assert rows["Grass"][0]>0 and rows["Tropics"][3:].sum()>0
    print(tier,"scenes",len(rows),"near grass",rows["Grass"][0])
    if tier=="High":
        assert rows["Glacier"].sum()==0
        assert rows["Desert"][0]<rows["Meadow"][0]
        assert rows["Coast"][0]>0
        with (root/"High-habitats.csv").open() as f:
            sites=list(csv.DictReader(f))
        assert set(range(1,11))<={int(r["biome"]) for r in sites}
        assert set(range(1,6))<={int(r["landmass"]) for r in sites}
        for site in sites:
            normal=np.array([site[k] for k in "xyz"],float)
            assert abs(np.linalg.norm(normal)-1)<1e-8
        print("Biomes 1-10, continents 1-4 and equatorial islands covered")
for prefix,start,count in (("Show",450,4140),("Approach",0,1152)):
    with (root/f"{prefix}-travel.csv").open() as f:
        rows=list(csv.DictReader(f))
    assert [int(r["frame"]) for r in rows]==list(range(start,start+count))
    assert all(np.isfinite(float(r["height"])) for r in rows)
    visible=[int(r["visible"]) for r in rows if float(r["height"])<6000]
    print(prefix,len(rows),"frames, low-altitude empty visible sets",visible.count(0),
          "max pending",max(int(r["pending"]) for r in rows))
    assert min(visible)>0
