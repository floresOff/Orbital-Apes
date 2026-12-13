"""Run with Python 3.10+ and Pillow. No cross-GPU pixel equality required."""
import csv
import gzip
import math
from collections import defaultdict
from pathlib import Path
from statistics import mean
import sys
from PIL import Image, ImageStat, ImageChops

root=Path(__file__).resolve().parent
def read(name):
    with Image.open(root/(name+'.jpg')) as im:
        assert im.size==(1920,1080)
        return im.convert('RGB')

def change(a,b):
    return mean(ImageStat.Stat(ImageChops.difference(read(a),read(b))).mean)

def luminance(name):
    return ImageStat.Stat(read(name).convert('L')).mean[0]

checks=[
    ('Orbit vs restored',change('OrbitHigh','Restored'),0,4),
    ('Orbit vs later',change('OrbitHigh','Moved'),1,120),
    ('Scattering',change('OrbitBare','OrbitAir'),.4,100),
    ('Clouds',change('CloudAir','CloudHigh'),2,220),
    ('Cloud shadows',change('CloudUnshadowed','CloudHigh'),.08,70),
    ('High vs Ultra',change('CloudHigh','CloudUltra'),0,35),
    ('Performance vs High',change('OrbitPerformance','OrbitHigh'),0,24),
    ('Day sky blue-red',ImageStat.Stat(read('ClearDay').crop((0,0,1920,250))).mean[2]-
        ImageStat.Stat(read('ClearDay').crop((0,0,1920,250))).mean[0],2,175),
    ('Night',luminance('Night'),0,28),
    ('Sunset',luminance('Set'),5,180),
    ('Cloud entry',change('Base','Middle'),3,220),
]
with (root/'Visual.csv').open('w',newline='',encoding='utf8') as f:
    out=csv.writer(f,lineterminator='\n')
    out.writerow(['comparison','value','min','max','pass'])
    for k,x,lo,hi in checks:
        print(k,round(x,3),lo<=x<=hi)
        out.writerow([k,round(x,4),lo,hi,lo<=x<=hi])
assert all(lo<=x<=hi for _,x,lo,hi in checks)
