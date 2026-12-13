"""python summarize.py [Windows Player Timing.csv]. Requires only the standard library."""
from collections import defaultdict
import csv
import gzip
import math
from pathlib import Path
import sys

root = Path(__file__).resolve().parent
raw = root / 'Timing.csv.gz'
if len(sys.argv) > 1:
    data = Path(sys.argv[1]).read_bytes().replace(b'\r\n', b'\n')
    raw.write_bytes(gzip.compress(data, mtime=0))

groups = defaultdict(list)
with gzip.open(raw, 'rt', encoding='utf-8-sig') as file:
    for row in csv.DictReader(file):
        groups[row['quality'],row['pose']].append(row)

def p(values, percentile=50):
    return sorted(values)[math.ceil(len(values)*percentile/100)-1]

lines = [
    '# Windows x64 · 1920 × 1080 · D3D12',
    '',
    'Все времена в мс. CPU означает cpuFrameTime, Main означает cpuMainThreadFrameTime. Ноль GPU означает пропуск. Графа GPU n показывает число положительных отсчётов. GC — среднее число байт на кадр по всему Player. Память — максимум выделенной Unity памяти в МиБ.',
    '',
    '|Профиль|Кадр|n|FPS|P50|P95|P99|max|CPU P50|Main P50|GPU n|GPU P50|GPU P95|GC|Память|',
    '|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|',
]
assert len(groups) == 21
for (q,pose),rows in groups.items():
    def column(key):
        return [float(r[key]) for r in rows]

    n=len(rows)
    assert n == (680 if pose=='Transition' else 260)
    dt=column('ms')
    gpu=[t for t in column('gpuMs') if t>0]
    assert len(gpu)>0 and min(dt)>0 and min(column('gcBytes'))>=0
    assert min(column('visibility'))>=0 and max(column('visibility'))<=1
    if pose=='Terrain':
        assert min(column('shadowCasters'))>0
    values=[q,pose,n,round(1000*n/sum(dt)),p(dt),p(dt,95),p(dt,99),max(dt),
            p(column('cpuFrameMs')),p(column('mainMs')),len(gpu),p(gpu),p(gpu,95),
            round(sum(column('gcBytes'))/n),max(column('unityBytes'))/1048576]
    lines.append('|'+'|'.join(f'{v:.2f}' if isinstance(v,float) else str(v) for v in values)+'|')

(root/'Timing.md').write_text('\n'.join(lines)+'\n', encoding='utf-8', newline='\n')
print('\n'.join(lines[5:]))
