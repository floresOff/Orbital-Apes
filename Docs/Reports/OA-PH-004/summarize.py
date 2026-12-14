"""Run with Python 3 from this report folder. Inputs come from AirReview."""
import csv
import gzip
from collections import defaultdict
from statistics import median
from math import ceil

def groups(path, columns):
    out = defaultdict(list)
    opener = gzip.open if path.endswith('.gz') else open
    with opener(path, 'rt', encoding='utf-8-sig') as file:
        for row in csv.DictReader(file):
            out[tuple(row[c] for c in columns)].append(row)
    return out

def values(rows, column):
    return [float(r[column]) for r in rows]

def percentile(rows, col, p=0.5):
    xs = sorted(values(rows, col))
    return xs[ceil(len(xs)*p)-1]

frames = groups('frames.csv.gz', ('case','n','effects'))
assert len(frames) == 15
print('case count effects P50 P95 P99 CPU GPU physics_us GC_B peak_MiB')
for key, rows in frames.items():
    assert len(rows)==150 and min(values(rows,'altitude'))>0
    data = [percentile(rows,'ms',p) for p in (.5,.95,.99)]
    data += [percentile(rows,c) for c in ('cpu','gpu','physics_us','gc_B')]
    data.append(max(values(rows,'total_B'))/2**20)
    print('|', ' | '.join(key), '|',' | '.join(f'{v:.2f}' for v in data),'|')

for key, rows in groups('kernels.csv',('name',)).items():
    print(key[0], round(median(values(rows,'ns')),1), max(values(rows,'B')))

flights = groups('samples.csv.gz', ('trial','id'))
assert len(flights)==13
print('trial id t_end V_end alt_end peakAlpha peakQ peakFlux peakSkin peakCore')
for key, rows in flights.items():
    t = values(rows,'t_s')
    assert all(x < y for x,y in zip(t,t[1:]))
    assert len(rows)==[26,26,28,20,38,26,20][int(key[0])]*20
    print(*key, t[-1], rows[-1]['air_m_s'],rows[-1]['alt_m'],
          *[max(values(rows,k)) for k in ('alpha_deg','q_Pa','flux_W_m2','T_K','core_K')])

for k in ('flux_W_m2','q_Pa','T_K'):
    rows = flights[('4','0')]
    peak = max(rows,key=lambda r: float(r[k]))
    print('Entry',k,peak[k],peak['t_s'],peak['alt_m'])
for i in ('0','1'):
    rows = flights[('5',i)]
    t = min(rows,key=lambda r:abs(float(r['t_s'])-44.5))
    print('Shields',i,t['t_s'],t['T_K'],t['core_K'])
