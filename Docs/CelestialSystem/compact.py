"""Regenerate compact comparisons from SI input and the pinned pre-R1 catalogue."""
import hashlib
import json
from math import acos, asin, cos, degrees, dist, isclose, pi, radians, sin, sqrt, tan, tau
from verify import DATA, HERE, REPORT, build, check, elyria, pairs, relative, table


def transfer(b, key):
    target = b[key]
    parent = b[target['parent']]
    mu = parent['mu_m3_s2']
    r = 1400000 if parent['id']=='elyria' else b['elyria']['orbit'][0]
    end = target['orbit'][0]
    h = (r+end)/2
    dv = [abs(sqrt(mu*(2/x-1/h))-sqrt(mu/x)) for x in (r,end)]
    duration = pi*sqrt(h**3/mu)
    rate = sqrt(mu/end**3)
    return dict(start_m=r, end_m=end, time_s=duration, departure_m_s=dv[0], arrival_m_s=dv[1],
                synodic_s=tau/abs(rate-sqrt(mu/r**3)), lead_deg=degrees((pi-rate*duration)%tau))


def survey(b, pair):
    x,y = b[pair['inner']],b[pair['outer']]
    span = 1/abs(1/x['period_s']-1/y['period_s'])
    distances, speeds = [], []
    for i in range(513):
        t = span*i/512
        p,v = relative(x,t)
        q,w = relative(y,t)
        distances.append(dist(p,q))
        speeds.append(dist(v,w))
    check(min(distances)>=pair['gap_m']-1e-4,'corridor')
    return dict(**pair, mutualHill_m=(y['orbit'][0]-x['orbit'][0])/pair['deltaHill'],
                synodic_s=span, sampledMin_m=min(distances), min_m_s=min(speeds), max_m_s=max(speeds))


def lighting(lat, dec):
    arg = -tan(radians(lat))*tan(radians(dec))
    return dict(noon_deg=90-abs(lat-dec), day_h=12*acos(max(-1,min(1,arg)))/pi)


def generate():
    raw = (REPORT/'baseline.json').read_text(encoding='utf-8')
    check(hashlib.sha256(raw.encode()).hexdigest()=='fd42ee41dd816ba578d1b8f0499c5b3ae35d1498f8c8585f507aa3b67efc7b20','baseline')
    old = json.loads(raw)
    check(DATA['planetaryOrbitScale']==.25 and len(old['bodies'])==len(DATA['bodies'])==15,'revision')
    for previous,current in zip(old['bodies'][1:],DATA['bodies'][1:]):
        expected = previous.copy()
        if previous['parent']=='aurelis':
            a,*elements = previous['orbit']
            expected['orbit'] = [a/4,*elements]
        check(expected==current,previous['id'])
    before,b = build(old),build(DATA)
    e = b['elyria']
    check(isclose(e['period_s']/86400,65.53886073451,rel_tol=1e-11),'year')
    check(isclose(b['aurelis']['luminosity_W'],3.828e26/16,rel_tol=1e-13),'power')
    planets = [v for v in b.values() if v['parent']=='aurelis']
    check(len(planets)==8,'planet count')
    result = dict(neighbours=[survey(b,p) for p in pairs(b) if p['adjacent']])
    out = '# Компактная система · сравнение с OA-CS-001.A\n\n'
    out += 'Время в земных сутках по 86 400 с. a в млн км. Диаметр диска и равновесная температура даны от апоцентра до перицентра.\n\n'
    rows = []
    for v in planets:
        u = before[v['id']]
        lo,hi = v['apo_m'],v['peri_m']
        angles = [degrees(2*asin(b['aurelis']['radius_m']/r)) for r in (lo,hi)]
        temp = [v['teq_K']*sqrt(v['orbit'][0]/r) for r in (lo,hi)]
        rows.append([v['name'],*[f'{x["orbit"][0]/1e9:.6f}' for x in (u,v)],
                     *[f'{x["period_s"]/86400:.5f}' for x in (u,v)],
                     '–'.join(f'{x:.3f}' for x in angles),'–'.join(f'{x:.1f}' for x in temp)])
    out += table('Мир;a A;a R1;T A;T R1;Ø °;Tᵉᵠ K',rows)
    out += '\n## Сближения и скорости\n\n513 одновременных состояний от AE0 за один синодический период каждой пары, относительно общего родителя. Минимум выборки не гарантирует глобальный минимум. Геометрический нижний предел для центров равен q₂ − Q₁.\n\n'
    rows = []
    for p in result['neighbours']:
        rows.append([b[p['inner']]['name']+' / '+b[p['outer']]['name'],
                     *[f'{p[k]/1000:.1f}' for k in ('mutualHill_m','gap_m','sampledMin_m')],
                     f"{p['min_m_s']/1000:.3f}–{p['max_m_s']/1000:.3f}",f"{p['deltaHill']:.3f}"])
    out += table('Пара;H₁₂ км;Предел км;Мин. км;Отн. скорость км/с;Δ',rows)
    out += '\n## Календарь Элирии\n\nНа AE0 планета в перицентре, северная весна. При фиксированной оси δ = asin(sin 22° · sin ν). Эксцентрическая аномалия E следует из ν, момент равен (E − e sin E) T / 2π с развёрткой на один оборот.\n\n'
    ts = elyria(b)['season_s']+[e['period_s']]
    result['season_s'] = ts
    out += table('Север;ν °;От AE0, с;Длина, зем. сут;Местных суток',[
        [s,i*90,f'{ts[i]:.6f}',f'{(ts[i+1]-ts[i])/86400:.6f}',f'{(ts[i+1]-ts[i])/43200:.6f}']
        for i,s in enumerate(['Весна','Лето','Осень','Зима'])])
    out += '\nПолдень / длительность света в часах по 3600 с. Срез при постоянном склонении δ, центр диска, математический горизонт, без рефракции. Высота 90° − |φ − δ|, день 12·acos(clamp(−tan φ tan δ))/π.\n\n'
    rows = []
    for lat in (-78,-60,-45,-22,0,22,45,60,78):
        row = [lat]
        for dec in (0,22,-22):
            z = lighting(lat,dec)
            row.append(f"{z['noon_deg']:.0f}° / {z['day_h']:.3f}")
        rows.append(row)
    out += table('Широта °;Оба равноденствия;Июньский аналог (+22°);Декабрьский аналог (−22°)',rows)
    out += '\n## Переходы от Элирии\n\nКруговые компланарные орбиты, μ центра без масс целей. Для полуоси перехода h = (r₁+r₂)/2 время π√(h³/μ), каждый импульс |√(μ(2/r−1/h)) − √(μ/r)|. Окно повторяется через 2π/|n₁−n₂|, опережение цели (180° − n₂t) по модулю 360°.\n\n'
    rows = []
    result['routes'] = {}
    for key in ('vespera','rubis','titanor','kronos','selena','phobris'):
        u,v = transfer(before,key),transfer(b,key)
        result['routes'][key] = dict(old=u,compact=v)
        def pair(fn):
            return ' → '.join(f'{fn(z):.4f}' for z in (u,v))
        rows.append([b[key]['name'],pair(lambda x:x['time_s']/86400),
                     pair(lambda x:(x['departure_m_s']+x['arrival_m_s'])/1000),
                     f"{v['departure_m_s']/1000:.3f} + {v['arrival_m_s']/1000:.3f}",
                     pair(lambda x:x['synodic_s']/86400), f"{v['lead_deg']:.2f}"])
    out += table('Цель;Перелёт A → R1;Σ Δv км/с A → R1;R1 км/с;Окна A → R1;Фаза R1 °',rows)
    out += '\nПервые четыре строки — гелиоцентрические импульсы. Последние две — от круговой парковки 200 км над Элирией до круговой орбиты на радиусе луны. Окно здесь относится к аппарату на парковке. Без взлёта, наклонений, захвата спутником и посадки. Для планет время и интервалы окон составляют √(1/32) прежних, скорости и Δv растут в √2 раза. Ускорение темпа сопровождается более дорогим разгоном.\n'
    (HERE/'Compact.md').write_text(out,encoding='utf-8',newline='\n')
    (REPORT/'analysis.json').write_text(json.dumps(result,indent=2,allow_nan=False)+'\n',encoding='utf-8',newline='\n')


if __name__=='__main__':
    generate()
