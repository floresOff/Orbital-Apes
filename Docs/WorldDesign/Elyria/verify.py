"""Audit exported Elyria v1 design layers. No Unity or source artwork required."""
import csv
import hashlib
import json
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parent
W, H = 4096, 2048


def check(ok, item):
    if not ok:
        raise ValueError(item)


def raster(file, low, high):
    with Image.open(ROOT / (file + '.png')) as im:
        a = np.array(im)
    check(a.shape == (H, W), file)
    codes = [0, 255] if high == 255 else range(low, high + 1)
    check(np.array_equal(np.unique(a), codes), file + ' classes')
    check(np.array_equal(a[:, 0], a[:, -1]), file + ' wrap')
    check(np.all(a[[0, -1]] == a[[0, -1], :1]), file + ' poles')
    return a


def features(name):
    return json.loads((ROOT / 'Data' / (name + '.geojson')).read_text('utf8'))['features']


def cells(points):
    lon, lat = np.atleast_2d(points).T
    return (np.minimum(H-1, ((90-lat)*H/180).astype(int)),
            np.minimum(W-1, ((180+lon)*W/360).astype(int)))


def along(points):
    # Subdivide each straight segment at a quarter pixel or less.
    p = np.array(points)
    counts = np.ceil(np.max(abs(np.diff(p, axis=0)), axis=1)*W/90)
    samples = [np.linspace(a, b, int(n)+1) for a, b, n in zip(p, p[1:], counts)]
    return cells(np.concatenate(samples))


def audit():
    images = [p for folder in ('A','B','C','D','Atlas') for p in (ROOT/folder).glob('*.png')]
    check(len(images) == 22, 'sheet inventory')
    for p in images:
        with Image.open(p) as im:
            check(im.size == (W, H), p.name)
            im.verify()
    digest = hashlib.sha256((ROOT/'A/Land.png').read_bytes()).hexdigest()
    check(digest == '0d1ac476051e7eb0353a823eca164dba138a5a5309f0479e24a5a8a58ed8bdf8', 'approved coast')
    land = raster('A/Land', 0, 255) == 255
    wc = raster('A/WaterClass', 0, 2)
    reg = raster('A/Regions', 0, 6)
    rel = raster('B/Relief', 0, 11)
    plates = raster('B/Plates', 1, 8)
    check(np.array_equal(wc == 1, land) and np.array_equal(reg > 0, land), 'coast')
    check(np.array_equal(rel >= 6, land) and np.array_equal(rel == 5, wc == 2), 'relief')
    cover = {}
    for name, count in [('C/Climate',11), ('C/Biomes',10), ('C/Thermal',6),
                        ('C/Rain',5), ('C/Basins',14), ('D/Regions',10)]:
        cover[name] = raster(name, 0, count)
        check(np.array_equal(cover[name] > 0, land), name + ' coast')
    use = raster('D/Use', 0, 3)
    check(not use[~land].any(), 'land use')
    weight = -np.diff(np.cos(np.linspace(0, np.pi, H+1))) * 50/W
    water = float((~land).sum(axis=1) @ weight)
    check(abs(water-64) < 0.0001, 'area')
    water_labels, nw = ndimage.label(~land)
    rank = np.argsort(np.bincount(water_labels.ravel())[1:])[::-1] + 1
    ids = np.zeros(nw+1, dtype=int)
    ids[rank] = np.arange(1, nw+1)
    lakes = ids[water_labels]
    check(nw == 26 and np.array_equal(lakes == 1, wc == 0), 'ocean connectivity')
    parts = [reg == i for i in range(1,7)] + [lakes == 1, lakes == 2, lakes > 2]
    with (ROOT/'A/Surface.csv').open(encoding='utf8') as stream:
        rows = sorted(csv.DictReader(stream), key=lambda r: r['id'])
        for a, row in zip(parts, rows, strict=True):
            check(ndimage.label(a)[1] == int(row['component_count']), row['id'])
            check(a.sum() == int(row['pixels']), row['id'])
            check(abs(a.sum(axis=1) @ weight - float(row['area_percent'])) < 1e-6, row['id'])
    check(ndimage.label(land)[1] == 87, 'land components')
    with (ROOT/'Data/Gazetteer.csv').open(encoding='utf8') as stream:
        gaz = list(csv.DictReader(stream))
    ids = {row['id'] for row in gaz}
    check(len(ids) == len(gaz) == 33, 'gazetteer')
    for row in gaz:
        cell = cells([float(row['lon']),float(row['lat'])])
        kind = row['category']
        if kind == 'inland':
            check(lakes[cell][0] == int(row['id'][-2:]), row['id'])
        else:
            check(wc[cell][0] == int(kind in ('island','region')), row['id'])
    ids = set()
    for group in ('Geology','Ranges','Rivers','Currents','Civilization'):
        for f in features(group):
            p = f['properties']
            coords = f['geometry']['coordinates']
            check(p['id'] not in ids, p)
            ids.add(p['id'])
            check(np.all(np.abs(coords) <= [180,90]), p['id'])
            if p.get('kind') == 'volcano':
                check(land[cells(coords)].all(), p['id'])
            if p.get('kind') == 'motion':
                check(plates[cells(coords[0])][0] == int(p['id'][-2:]), p['id'])
            if group == 'Currents':
                check((wc[along(coords)] == 0).all(), p['id'])
    rivers = features('Rivers')
    nodes = {}
    for f in rivers:
        p = f['properties']
        line = f['geometry']['coordinates']
        name = p['name']
        z = p['profile_m']
        check(len(z) == len(line) and np.all(np.diff(z) < 0), name)
        nodes[name] = dict(zip(map(tuple, line), z))
        nodes_on_land = len(z)-int(p['water_id'] != 0)
        expected = 6+np.digitize(z[:nodes_on_land], [200,600,1400,2500,4000])
        check(np.array_equal(rel[cells(line[:nodes_on_land])], expected), name + ' bands')
        check(lakes[cells(line[-1])][0] == p['water_id'], name + ' outlet')
        course = along(line)
        check(np.isin(cover['C/Basins'][course], [0,p['basin']]).all(), name + ' divide')
        check(np.all(np.diff(land[course].astype(int)) <= 0), name + ' shoreline')
    for f in rivers:
        p = f['properties']
        if not p['water_id'] or p['to'] == 'дельта':
            delta = p['to'] == 'дельта'
            i = 0 if delta else -1
            q = tuple(f['geometry']['coordinates'][i])
            check(nodes['Эйра' if delta else p['to']][q] == p['profile_m'][i], p['name'])
    sites = {}
    routes = {}
    for f in features('Civilization'):
        p = f['properties']
        line = f['geometry']['coordinates']
        kind = p['kind']
        if f['geometry']['type'] == 'Point':
            y,x = cells(line)
            check(cover['D/Regions'][y,x][0] == p['region'] > 0, p['id'])
            if kind in ('origin','spaceport'):
                check(reg[y,x][0] == 2, p['id'])
            if kind == 'origin':
                check(use[y,x][0] == 3 and cover['C/Biomes'][y,x][0] == 1, p['id'])
            if kind == 'spaceport':
                check(rel[y,x][0] == 6, p['id'])
            if kind == 'port':
                check(ndimage.minimum_filter(land,3)[y,x][0] == 0, p['id'])
            sites[p['name']] = line
        else:
            routes[kind] = routes.get(kind, 0) + 1
            for key, pt in [('start',line[0]),('end',line[-1])]:
                check(np.linalg.norm(np.subtract(sites[p[key]],pt))*W/360 < (12 if kind=='sea' else .001), p['id'])
            if kind in ('rail','sea'):
                check((wc[along(line)] == int(kind=='rail')).all(), p['id'] + ' coast')
    with (ROOT/'Data/Sites.csv').open(encoding='utf8') as stream:
        rows = list(csv.DictReader(stream))
    check({r['name']:[float(r['lon']),float(r['lat'])] for r in rows} == sites, 'site table')
    check(len(rivers)==23 and len(sites)==19 and routes==dict(rail=8,sea=4,air=7), 'inventory')
    return dict(status='pass', size=[W,H], sheets=len(images), land_sha256=digest,
                water_percent=round(water,7), land_percent=round(100-water,7),
                land_components=87, water_components=nw, gazetteer=len(gaz), features=len(ids),
                reaches=len(nodes), profile_nodes=sum(map(len,nodes.values())),
                sites=len(sites), routes=routes)


if __name__ == '__main__':
    print(json.dumps(audit(), indent=2))
