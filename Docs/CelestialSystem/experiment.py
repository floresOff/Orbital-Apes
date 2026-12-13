"""Short 4-point-mass experiment in an inertial frame. Fourth-order symmetric composition of velocity Verlet, SI."""
from math import dist, hypot
import json
from verify import DATA, REPORT, build, snapshot, check


def experiment(steps):
    catalogue = build(DATA)
    epoch = snapshot(catalogue, 0)
    ids = ['aurelis','elyria','phobris','selena']
    masses = [catalogue[k]['mu_m3_s2'] for k in ids]
    pos = [list(epoch[k][0]) for k in ids]
    vel = [list(epoch[k][1]) for k in ids]
    duration = catalogue['elyria']['period_s']
    dt = duration/steps

    def accelerations():
        acc = [[0.,0.,0.] for _ in pos]
        for j in range(1,4):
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
                        for j in range(1,4) for i in range(j))
        return kinetic-potential

    w = 1/(2-2**(1/3))
    substeps = [dt*w, dt*(1-2*w), dt*w]
    a = accelerations()
    e0 = energy()
    ranges = [[float('inf'),0] for _ in range(3)]
    for step in range(steps+1):
        for (i,j), span in zip([(1,2),(1,3),(2,3)],ranges):
            d = dist(pos[i],pos[j])
            span[0], span[1] = min(d,span[0]), max(d,span[1])
        if step == steps:
            break
        for h in substeps:
            for i in range(4):
                for k in range(3):
                    vel[i][k] += h*.5*a[i][k]
                    pos[i][k] += h*vel[i][k]
            a = accelerations()
            for i in range(4):
                for k in range(3):
                    vel[i][k] += h*.5*a[i][k]

    for key, (low, high) in zip(ids[2:], ranges):
        check(low>catalogue[key]['roche_m'] and high<.30*catalogue['elyria']['hillPeri_m'],key)
    check(ranges[2][0]>sum(catalogue[k]['radius_m'] for k in ids[2:]),'moon impact')
    return dict(steps=steps, dt_s=dt, duration_s=duration, endEnergyRelative=energy()/e0-1,
                distance_m=dict(zip(['phobris','selena','between'],ranges)),
                final_m=[[x-y for x,y in zip(p,pos[1])] for p in pos[2:]])


if __name__ == '__main__':
    a,b,c = [experiment(n) for n in (60000,120000,240000)]
    def error(u,v):
        return [dist(x,y) for x,y in zip(u['final_m'],v['final_m'])]
    coarse, fine = error(a,b),error(b,c)
    check(all(y<x for x,y in zip(coarse,fine)), 'refinement')
    results = dict(runs=[a,b,c], coarseDifference_m=coarse, fineDifference_m=fine)
    (REPORT/'experiment.json').write_text(json.dumps(results,indent=2)+'\n', encoding='utf-8',newline='\n')
    print(c, coarse, fine)
