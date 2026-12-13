"""Python 3.10+ standard library. Pass a new Weather.csv path to replace raw samples."""
import csv
import gzip
import math
from collections import defaultdict
from pathlib import Path
from statistics import mean
import sys

root=Path(__file__).resolve().parent
raw=root/'Weather.csv.gz'
if len(sys.argv)>1:
    data=Path(sys.argv[1]).read_bytes().replace(b'\r\n',b'\n')
    raw.write_bytes(gzip.compress(data,mtime=0))
groups=defaultdict(list)
with gzip.open(raw,'rt',encoding='utf-8-sig') as file:
    for row in csv.DictReader(file):
        groups[row['quality'],row['pose'],int(row['stage'])].append(row)

def percentile(series,p=50):
    return sorted(series)[math.ceil(len(series)*p/100)-1] if series else None

def cell(v):
    if v is None:
        return '—'
    return f'{v:.3f}' if isinstance(v,float) else str(v)

def line(values):
    return '|'+'|'.join(map(cell,values))+'|'

assert len(groups)==45
table=['# Windows Player · GPU и CPU',
       '',
       'Время в мс. Стадии 0 — база OA-CS-004 в том же Player, 1 — только воздух, 3 — воздух и объём, 7 — добавлены тени, 15 — полный профиль. В Performance история отключена. GPU n — число положительных замеров FrameTimingManager. Для проходов показаны медианы ProfilingSampler. Прочерк означает отсутствие измеренного прохода. GC в байтах на кадр, память в МиБ.',
       '',
       '|Профиль|Ракурс|Стадия|FPS|Frame P50|P95|P99|max|CPU P50|GPU n|GPU P50|GPU P95|Воздух|Тени|Объём|История|Композиция|GC|Unity max|Gfx max|RT|',
       '|---|---|'+'---:|'*19]
for (profile,pose,stage),rows in groups.items():
    def col(k):
        return [float(v[k]) for v in rows]
    def positive(k):
        return [v for v in col(k) if v>0]
    def mib(k):
        return max(col(k))/1048576 if max(col(k))>0 else None
    assert len(rows)==180
    frames=col('frameMs')
    gpu=positive('gpuMs')
    assert min(frames)>0 and min(col('gcBytes'))>=0 and gpu
    samples=[percentile(positive(key+'Ms')) for key in ('air','shadow','volume','history','compose')]
    if stage==15:
        assert all(samples[:3]+samples[4:]) and (profile=='Performance' or samples[3])
    values=[profile,pose,stage,round(1000/mean(frames)),percentile(frames),percentile(frames,95),
            percentile(frames,99),max(frames),percentile(positive('cpuMs')),len(gpu),
            percentile(gpu),percentile(gpu,95),*samples,round(mean(col('gcBytes'))),
            mib('usedBytes'),mib('gfxBytes'),mib('weatherRTBytes')]
    table.append(line(values))
    if stage==15:
        costs=[sum(float(row[k+'Ms']) for k in ('air','shadow','volume','history','compose')) for row in rows]
        print(line([profile,pose,values[3],values[5],values[8],values[10],percentile(costs),percentile(costs,95),values[17]]))
(root/'Timing.md').write_text('\n'.join(table)+'\n',encoding='utf8',newline='\n')
