"""Run with python summarize.py in this directory (standard library)."""
import csv
import gzip
import math
from statistics import median, mean

def read(name, packed=True):
    opener = gzip.open if packed else open
    with opener(name+'.csv'+('.gz' if packed else ''), 'rt', encoding='utf-8-sig') as file:
        return list(csv.DictReader(file))

def stats(rows, key):
    values = sorted(float(r[key]) for r in rows)
    return ' '.join(f'{v:.3f}' for v in (mean(values), *(values[math.ceil(q*len(values))-1] for q in (.5,.95,.99,1))))

def performance():
    samples = read('frames')
    for tag in ('full','jet','noFX','stand','map','coast','burn'):
        rows = [r for r in samples if (r['run']==tag or (r['run']=='full' and
            ((tag=='jet' and int(r['index'])<200) or (tag=='map' and r['map']=='True') or
             (tag=='coast' and r['phase']=='Coast') or (tag=='burn' and r['phase']=='Insert'))))]
        print(tag, len(rows), 'fps', round(1000/mean(float(r['dt_ms']) for r in rows),2),
              'ms avg p50 p95 p99 max', stats(rows,'dt_ms'))
        print('means', *(key+'='+str(round(mean(float(r[key]) for r in rows),3)) for key in
            ('step_us','projection_ms','ui_us','gc_B','gpu_ms')), 'peak MiB',round(max(float(r['total_B']) for r in rows)/2**20,2))
    kernels = read('kernels',False)
    for k,n in dict.fromkeys((r['case'],r['n']) for r in kernels):
        group = [r for r in kernels if r['case']==k and r['n']==n]
        print(k,n,round(median(float(r['us_per_batch']) for r in group),5),'us',max(int(r['alloc_B']) for r in group),'B')

def flight():
    mission = read('launch')
    film = read('movie')
    assert len(mission)==2601 and len(film)==4800
    assert all(int(r['frame'])==i and float(r['t'])==i/8 for i,r in enumerate(mission))
    assert all(float(r['fuel_kg'])>=0 and abs(float(r['kg'])-float(r['fuel_kg'])-3000)<1e-5 for r in mission)
    samples = {r['t']:r for r in mission}
    matched = [r for r in film if r['t'] in samples and float(r['t'])>0]
    for key in ('alt_m','v_ms','fuel_kg','pe_m','ap_m'):
        print('max difference',len(matched),key,max(abs(float(r[key])-float(samples[r['t']][key])) for r in matched))
    for k in ('q_Pa','T_K','Mach','heat','F_N'):
        peak=max(mission,key=lambda r:float(r[k]))
        print(k,peak[k],peak['t'])
    for k in (0,2,38,84,125,285,300,313,325):
        r=samples[f'{k:.4f}']
        print(*(r[col] for col in ('t','alt_m','v_ms','vertical','horizontal','q_Pa','fuel_kg','pe_m','ap_m')))
    for phase in ('Coast','Insert','Orbit'):
        print(phase,next(r['t'] for r in mission if r['phase']==phase))
    print('90 km',next(r['t'] for r in mission if float(r['alt_m'])>=90000))
    print('cutoff',next(r['t'] for r in mission if r['phase']=='Orbit' and float(r['F_N'])==0))
    assert all(float(r['pe_m'])>150000 and float(r['ap_m'])<250000 and float(r['F_N'])==0 for r in (mission[-1],film[-1]))

if __name__=='__main__':
    performance()
    flight()
