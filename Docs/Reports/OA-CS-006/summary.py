"""Run with Python 3.10+ and Pillow. Use the archived timings by default."""
import csv
import gzip
import sys
from collections import defaultdict
from math import ceil
from pathlib import Path
from statistics import mean

from PIL import Image, ImageChops, ImageStat

root = Path(__file__).parent
raw = root/'Eclipse.csv.gz'
if len(sys.argv)>1:
    raw.write_bytes(gzip.compress(Path(sys.argv[1]).read_bytes().replace(b'\r\n',b'\n'), mtime=0))
groups = defaultdict(list)
with gzip.open(raw,'rt',encoding='utf-8-sig') as file:
    for row in csv.DictReader(file):
        groups[row['pose'],row['rate'],row['shadows'],row['rings']].append(row)
assert len(groups)==26

def line(data):
    return '|'+'|'.join(str(k) for k in data)+'|'

table=['# Windows x64 · High · 1920×1080',
       '', 'Единицы времени — мс. CPU и GPU берутся из положительных значений FrameTimingManager. n — число положительных GPU-отсчётов. GC — среднее байт/кадр. Unity и Gfx — максимумы в МиБ. Тени включают затмения и взаимное затенение колец с Кроносом. Профиль без теней сохраняет перекрытие оптики для наблюдателя.',
       '',line('Вид × Тени Кольца FPS P50 P95 P99 max CPU50 CPU95 CPU99 GPU50 GPU95 GPU99 n Проекция50 GC Unity Gfx'.split()),line(['---']*20)]
for key,rows in groups.items():
    def col(k): return [float(r[k]) for r in rows]
    def p(k,q):
        a=sorted(x for x in col(k) if x>0)
        return round(a[ceil(len(a)*q/100)-1],4)
    assert len(rows)==240 and min(col('frameMs'))>0 and min(col('gcBytes'))>=0
    data=[*key,round(1000/mean(col('frameMs'))),*[p('frameMs',q) for q in (50,95,99,100)],
          *[p(k,q) for k in ('cpuMs','gpuMs') for q in (50,95,99)],sum(x>0 for x in col('gpuMs')),
          p('projectionMs',50),round(mean(col('gcBytes')),1),
          *[round(max(col(k))/1048576,2) for k in ('usedBytes','gfxBytes')]]
    table.append(line(data))
(root/'Timing.md').write_text('\n'.join(table)+'\n',encoding='utf8',newline='\n')

def read(name):
    with Image.open(root/(name+'.jpg')) as a:
        assert a.size==(1920,1080)
        return a.convert('RGB')

def change(a,b):
    return mean(ImageStat.Stat(ImageChops.difference(read(a),read(b))).mean)

def light(a):
    return ImageStat.Stat(read(a).convert('L')).mean[0]

def centre(name):
    return ImageStat.Stat(read(name).convert('L').crop((928,508,992,572))).mean[0]

checks=[
    ('Central transit',centre('Before')-centre('Annular'),45,255),
    ('Exit',centre('After')-centre('Annular'),45,255),
    ('Penumbra',light('Clear')-light('Shadow'),.08,14),
    ('Clouds',light('ClearCloud')-light('Cloud'),.08,24),
    ('Ring shadows',light('NoShadow')-light('Kronos'),.3,36),
    ('Shadow moves',change('West','East'),1,120),
    ('Lunar',light('Luna-3500')-light('Luna0'),10,145),
    ('Recovery',light('Luna3500')-light('Luna0'),10,145),
    ('Selena',light('Selena0')-light('Selena4'),12,150),
    ('Phobris',light('Phobris4')-light('Phobris0'),4,130)]
with (root/'Visual.csv').open('w',newline='',encoding='utf8') as f:
    out=csv.writer(f,lineterminator='\n')
    out.writerow(['comparison','value','min','max','pass'])
    for k,v,lo,hi in checks:
        print(k,round(v,3),lo<=v<=hi)
        out.writerow([k,round(v,5),lo,hi,lo<=v<=hi])
assert all(lo<=v<=hi for _,v,lo,hi in checks)
