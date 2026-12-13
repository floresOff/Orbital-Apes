"""Compact system point-mass experiment in an inertial frame. Fourth-order symmetric composition of velocity Verlet, SI."""
from math import dist, hypot, ceil
from itertools import combinations
import json
from verify import DATA, REPORT, build, snapshot, check


def experiment(ids, duration, steps):
    catalogue = build(DATA)
    epoch = snapshot(catalogue, 0)
    count=len(ids)
    masses = [catalogue[k]['mu_m3_s2'] for k in ids]
    pos = [list(epoch[k][0]) for k in ids]
    vel = [list(epoch[k][1]) for k in ids]
    dt = duration/steps

    def accelerations():
        acc = [[0.,0.,0.] for _ in pos]
        for j in range(1,count):
            for i in range(j):
                d = [pos[j][k]-pos[i][k] for k in range(3)]
                factor = hypot(*d)**-3
                for k in range(3):
                    acc[i][k] += masses[j]*factor*d[k]
                    acc[j][k] -= masses[i]*factor*d[k]
        return acc

    def energy():
        kinetic = sum(mu*hypot(*v)**2/2 for mu,v in zip(masses,vel))
        potential = sum(masses[i]*masses[j]/dist(pos[i],pos[j])
                        for j in range(1,count) for i in range(j))
        return kinetic-potential

    w = 1/(2-2**(1/3))
    substeps = [dt*w, dt*(1-2*w), dt*w]
    a = accelerations()
    e0 = energy()
    pairs=list(combinations(range(count),2))
    ranges = [[float('inf'),0] for _ in pairs]
    for step in range(steps+1):
        for (i,j), span in zip(pairs,ranges):
            d = dist(pos[i],pos[j])
            span[0], span[1] = min(d,span[0]), max(d,span[1])
        if step == steps:
            break
        for h in substeps:
            for i in range(count):
                for k in range(3):
                    vel[i][k] += h*.5*a[i][k]
                    pos[i][k] += h*vel[i][k]
            a = accelerations()
            for i in range(count):
                for k in range(3):
                    vel[i][k] += h*.5*a[i][k]

    distances={ids[i]+'/'+ids[j]:span for (i,j),span in zip(pairs,ranges)}
    for (i,j),(lo,hi) in zip(pairs,ranges):
        parent,child=catalogue[ids[i]],catalogue[ids[j]]
        check(lo>parent['radius_m']+child['radius_m'],'impact')
        if child['parent']==parent['id']:
            check(lo>child['roche_m'],'Roche')
            if i:
                check(hi<.30*parent['hillPeri_m'],'Hill margin '+ids[j])
    return dict(steps=steps,dt_s=dt,duration_s=duration,endEnergyRelative=energy()/e0-1,
                distance_m=distances, final_m=[[x-y for x,y in zip(p,pos[1])] for p in pos[2:]])


def series(keys, years, resolution):
    ids=['aurelis',*keys]
    b=build(DATA)
    span=b[keys[0]]['period_s']*years
    n=ceil(span/min(b[k]['period_s'] for k in keys)*resolution)
    runs=[experiment(ids,span,n*k) for k in (1,2,4)]
    errors=[[dist(x,y) for x,y in zip(a['final_m'],b['final_m'])]
            for a,b in zip(runs,runs[1:])]
    print(keys[0],years,'years',n,'steps x 1,2,4',errors,flush=True)
    return dict(ids=ids,runs=runs,refinement_m=errors)


if __name__ == '__main__':
    results={}
    for keys,years,res in [
        (['elyria','phobris','selena'],10,64),
        (['titanor','pyros','cryona'],1,40),
        (['kronos','entar','mira'],1,40),
        (['titanor','kronos','nerea','nox'],64,96)]:
        results['+'.join(keys)]=series(keys,years,res)
    (REPORT/'experiment.json').write_text(json.dumps(results,indent=2,allow_nan=False)+'\n',
                                           encoding='utf-8',newline='\n')
