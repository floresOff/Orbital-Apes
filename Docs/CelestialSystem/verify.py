"""OA-CS-001 design calculations. Python 3.10+, standard library. No Unity dependencies."""
import argparse
import hashlib
import json
from itertools import combinations
from math import (acos, asin, atan2, cos, degrees, exp, hypot, isclose, isfinite,
                  pi, remainder, sin, sqrt, tau)
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPORT = HERE.parent / 'Reports' / 'OA-CS-001' / 'R1'
RAW = (HERE / 'inputs.json').read_bytes().replace(b'\r\n', b'\n')
DATA = json.loads(RAW)
G, AU = DATA['G'], DATA['au_m']
X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
ZERO = (0., 0., 0.)


def add(*vectors):
    return tuple(map(sum, zip(*vectors)))


def mul(a, k):
    return tuple(x*k for x in a)


def sub(a, b):
    return add(a, mul(b, -1))


def dot(a, b):
    return sum(x*y for x, y in zip(a, b))


def cross(a, b):
    x, y, z = a
    u, v, w = b
    return y*w-z*v, z*u-x*w, x*v-y*u


def rotate(v, axis, theta):
    return add(mul(v, cos(theta)), mul(cross(axis, v), sin(theta)),
               mul(axis, dot(axis, v)*(1-cos(theta))))


def axes(b, parent):
    # Classical frame (+X, -Z, +Y). For satellites use the non-spinning equator.
    ref = parent['equator'] if parent['parent'] else (X, mul(Z, -1), Y)
    inc, node, arg = b['orbit'][2:5]
    u = rotate(ref[0], ref[2], node)
    normal = rotate(ref[2], u, inc)
    p = rotate(u, normal, arg)
    return p, cross(normal, p), normal


def eccentric(M, e):
    m = remainder(M, tau)
    E = m
    for _ in range(20):
        d = (E-e*sin(E)-m)/(1-e*cos(E))
        E -= d
        if abs(d) < 1e-14:
            return E
    raise ValueError('Kepler convergence')


def relative(b, t):
    a, e, _, _, _, m0 = b['orbit']
    period = b['period_s']
    E = eccentric(m0+tau*remainder(t, period)/period, e)
    rate = (tau/period)/(1-e*cos(E))
    p, q, _ = b['pqw']
    k = sqrt(1-e*e)
    return (add(mul(p, a*(cos(E)-e)), mul(q, a*k*sin(E))),
            add(mul(p, -a*rate*sin(E)), mul(q, a*k*rate*cos(E))))


def snapshot(bodies, t):
    states = {}
    for key, b in bodies.items():
        if b['parent']:
            states[key] = tuple(map(add, states[b['parent']], relative(b, t)))
        else:
            states[key] = ZERO, ZERO
    total = sum(b['mass_kg'] for b in bodies.values())
    centre = [add(*(mul(s[i], bodies[k]['mass_kg']/total) for k, s in states.items()))
              for i in range(2)]
    return {k: tuple(map(sub, s, centre)) for k, s in states.items()}


def build(data):
    bodies = {}
    for entry in data['bodies']:
        b = entry.copy()
        key, parent = b['id'], b['parent']
        if key in bodies or (parent is None) != (key == 'aurelis'):
            raise ValueError('invalid root or duplicate')
        r, m = b['radius_m'], b['mass_kg']
        if not (r > 0 and m > 0 and b['sense'] in (-1, 1) and 0 <= b['tilt_rad'] <= pi/2
                and 0 <= b['prime_rad'] < tau and 0 < b['temperature_K'][0] < b['temperature_K'][1]):
            raise ValueError(key)
        b.update(mu_m3_s2=G*m, g_m_s2=G*m/r**2, rho_kg_m3=3*m/(4*pi*r**3))
        if parent:
            p = bodies[parent]
            a, e, i, node, arg, anomaly = b['orbit']
            if not (a > 0 and 0 <= e < 1 and 0 <= i < pi and 0 <= b['bond'] < 1
                    and b['p_Pa'] >= 0 and all(0 <= v < tau for v in (node, arg, anomaly))):
                raise ValueError('invalid orbit or units '+key)
            mu = G*(p['mass_kg']+m)
            period = tau*sqrt(a**3/mu)
            near, far = a*(1-e), a*(1+e)
            hill = near*(m/(3*p['mass_kg']))**(1/3)
            roche = 2.44*p['radius_m']*(p['rho_kg_m3']/b['rho_kg_m3'])**(1/3)
            if near <= max(p['radius_m']+r, roche):
                raise ValueError('collision or Roche '+key)
            b.update(pairMu_m3_s2=mu, period_s=period, peri_m=near, apo_m=far,
                     hillPeri_m=hill, roche_m=roche, pqw=axes(b, p),
                     tideOnParent_m_s2=2*G*m*p['radius_m']/a**3)
            b.update(speedAtA_m_s=sqrt(mu/a), speedPeri_m_s=sqrt(mu*(1+e)/near),
                     speedApo_m_s=sqrt(mu*(1-e)/far))
            base = b['pqw']
            if b['spin'] == 'solar':
                b['spin_s'] = 1/(1/data['meanSolarDay_s']+1/period)
            elif b['spin'] == '3:2':
                b['spin_s'] = period*2/3
            elif b['spin'] == '1:1':
                b.update(spin_s=period, prime_rad=(pi/2+anomaly) % tau)
            elif b['spin'] != 'fixed':
                raise ValueError('invalid spin')
            if p['parent']:
                if far > .30*p['hillPeri_m']:
                    raise ValueError('satellite outside design margin '+key)
                b.update(hillFraction=far/p['hillPeri_m'],
                         heat_W_m2=10.5*.001*G*p['mass_kg']**2*r**3*(tau/period)*e**2/(4*pi*a**6),
                         synchronous_m=(mu*(p['spin_s']/tau)**2)**(1/3),
                         apparent_deg=degrees(2*asin(r/a)))
            distance = p['orbit'][0] if p['parent'] else a
            b['flux_W_m2'] = bodies['aurelis']['luminosity_W']/(4*pi*distance**2)
            b['teq_K'] = (b['flux_W_m2']*(1-b['bond'])/(4*data['sigma']))**.25
            if not p['parent']:
                flux = b['flux_W_m2']
                mean = flux/sqrt(1-e*e)
                b.update(meanFlux_W_m2=mean, fluxPeri_W_m2=flux/(1-e)**2,
                         fluxApo_W_m2=flux/(1+e)**2,
                         teqMeanFlux_K=(mean*(1-b['bond'])/(4*data['sigma']))**.25,
                         starDiameter_deg=degrees(2*asin(p['radius_m']/a)))
        else:
            base = X, mul(Z, -1), Y
            b['luminosity_W'] = 4*pi*r*r*data['sigma']*data['starTeff_K']**4
        b['equator'] = tuple(rotate(v, base[0], b['tilt_rad']) for v in base)
        if b['spin_s'] <= 0 or (tau/b['spin_s'])**2*r >= b['g_m_s2']:
            raise ValueError('spin break-up '+key)
        bodies[key] = b
    return bodies


def pairs(bodies):
    result = []
    for group in bodies.values():
        members = sorted((b for b in bodies.values() if b['parent'] == group['id']),
                         key=lambda b: b['orbit'][0])
        for x, y in combinations(members, 2):
            a, b = x['orbit'][0], y['orbit'][0]
            mutual = (a+b)/2*((x['mass_kg']+y['mass_kg'])/(3*group['mass_kg']))**(1/3)
            gap = y['peri_m']-x['apo_m']
            ratio = y['period_s']/x['period_s']
            err, j, k = min((abs(ratio*k/j-1), j, k)
                            for j in range(2, 13) for k in range(1, j))
            if gap <= x['radius_m']+y['radius_m'] or (b-a)/mutual <= 2*sqrt(3):
                raise ValueError('unsafe pair '+x['id']+' '+y['id'])
            result.append(dict(inner=x['id'], outer=y['id'], adjacent=members.index(y)==members.index(x)+1,
                               gap_m=gap, deltaHill=(b-a)/mutual, ratio=ratio,
                               nearest=f'{j}:{k}', offset=err))
    return result


def elyria(bodies):
    b = bodies['elyria']
    r, g, t = b['radius_m'], b['g_m_s2'], b['period_s']
    scenarios = []
    for rho in [b['rho_kg_m3'], 5500, 3500]:
        acc = 4*pi*G*r*rho/3
        H = 8.314462618*288/(.02897*acc)
        h = DATA['elyriaAtmosphereReference_m']
        scenarios.append(dict(rho=rho, g=acc, escape_m_s=sqrt(2*r*acc), scale_m=H,
                              p90_Pa=b['p_Pa']*exp(-h/H*r/(r+h)), jeans288=r/H,
                              jeans1000=(r/H)*288/1000))
    seasons = []
    e = b['orbit'][1]
    for f in [0, pi/2, pi, 3*pi/2]:
        E = atan2(sqrt(1-e**2)*sin(f), e+cos(f)) % tau
        seasons.append((E-e*sin(E))*t/tau)
    return dict(season_s=seasons, alternatives=scenarios, equator_m_s=tau*r/b['spin_s'],
                effectiveG_m_s2=g-r*(tau/b['spin_s'])**2, orbitSpeed_m_s=sqrt(r*g),
                atmosphere_kg=4*pi*r*r*b['p_Pa']/g, starTide_m_s2=2*bodies['aurelis']['mu_m3_s2']*r/b['orbit'][0]**3,
                starDiameter_deg=degrees(2*asin(bodies['aurelis']['radius_m']/b['orbit'][0])))

def check(test, why):
    if not test:
        raise ValueError(why)


def verify(bodies):
    import copy
    check(len(bodies) == 15 and sum(b['parent']=='aurelis' for b in bodies.values()) == 8,
          'inventory')
    check(bodies['elyria']['radius_m'] == 1200000 and isclose(bodies['elyria']['g_m_s2'], 9.4)
          and AU == 149597870700 and G == 6.67430e-11, 'SI anchor')
    check(DATA['units']==dict(radius_m='m', mass_kg='kg', spin_s='s', p_Pa='Pa',
          temperature_K='K', bond='1', orbit=['m','1','rad','rad','rad','rad'],
          tilt_rad='rad',prime_rad='rad'), 'unit declaration')
    check(isclose(bodies['aurelis']['luminosity_W'],3.828e26/16,rel_tol=1e-13), 'stellar luminosity')
    earth = bodies['elyria']
    check(isclose(1/earth['spin_s']-1/earth['period_s'], 1/43200, rel_tol=1e-14), 'solar day')
    states = snapshot(bodies, 0)
    snapshot(bodies, -1e10)
    check(states == snapshot(build(json.loads(RAW)), 0), 'seek / reload')
    errors = dict(energy=0, momentum=0, closure=0, apsis=0, local_m=0, speed_m_s=0, axis=0, derivative=0, barycentre_m=0, impulse_m_s=0, transfer_m=0, transfer_m_s=0)
    def record(field, error):
        check(isfinite(error), 'nonfinite '+field)
        errors[field] = max(errors[field], abs(error))
    mass = sum(b['mass_kg'] for b in bodies.values())
    for t in (0,-1e10,1e10):
        sample = snapshot(bodies,t)
        for i, label in enumerate(('barycentre_m','impulse_m_s')):
            avg = add(*(mul(s[i],bodies[k]['mass_kg']/mass) for k,s in sample.items()))
            record(label, hypot(*avg))
    samples = 0
    for b in bodies.values():
        u, v, w = b['equator']
        record('axis', hypot(*sub(cross(u,v), w)))
        if not b['parent']:
            continue
        a, e, _, _, _, m0 = b['orbit']
        mu, T = b['pairMu_m3_s2'], b['period_s']
        check(isclose(b['rho_kg_m3']*4*pi*b['radius_m']**3/3,b['mass_kg'],rel_tol=1e-14), 'density')
        for f, r in [(0, b['peri_m']), (pi, b['apo_m'])]:
            x, _ = relative(b, (f-m0)*T/tau)
            record('apsis', hypot(*x)/r-1)
        for k in range(-128,129):
            t = T*k/113
            x, speed = relative(b, t)
            record('energy', (dot(speed,speed)/2-mu/hypot(*x))/(-mu/(2*a))-1)
            record('momentum', hypot(*cross(x,speed))/sqrt(mu*a*(1-e*e))-1)
            record('closure', hypot(*sub(x,relative(b,t+T)[0]))/a)
            if k%16 == 0:
                dt = T*1e-6
                fd = mul(sub(relative(b,t+dt)[0],relative(b,t-dt)[0]),.5/dt)
                record('derivative', hypot(*sub(fd,speed))/hypot(*speed))
            samples += 1
        # The adapter's columns are (X_body,Y_body,Z_body) in Universe, not PQW.
        basis = [rotate(axis,w,b['prime_rad']) for axis in (u,w,mul(v,-1))]
        record('axis', hypot(*sub(cross(*basis[:2]),basis[2])))
        if b['spin']=='1:1':
            check(isclose(b['spin_s'],T), 'lock')
            for j in range(64):
                t = j*T/64
                r = relative(b,t)[0]
                back = rotate(basis[2], w, tau*t/T)
                check(dot(back, r)/hypot(*r) >= cos(2.1*e), 'libration '+b['id'])
        origin, vel = states[b['id']]
        spin = mul(w,b['sense']*tau/b['spin_s'])
        point, rate = (25., 144., -b['radius_m']), (-21., 45., 6.)
        def project(p):
            return add(*(mul(ax,l) for ax,l in zip(basis,p)))
        arm = project(point)
        actual = sub(add(origin,arm),origin)
        relative_v = sub(add(vel,cross(spin,arm),project(rate)),add(vel,cross(spin,actual)))
        record('local_m',hypot(*sub(point,[dot(axis,actual) for axis in basis])))
        record('speed_m_s',hypot(*sub(rate,[dot(axis,relative_v) for axis in basis])))
    # Same-instant transfer of a surface-relative state to both moon frames.
    pos, vel = states['elyria']
    pos = add(pos, mul(X,-earth['radius_m']))
    vel = add(vel, cross(mul(earth['equator'][2],tau/earth['spin_s']),mul(X,-earth['radius_m'])))
    for key in ('phobris','selena','elyria'):
        centre, base = states[key]
        b = bodies[key]
        u,v,w = b['equator']
        axes_now = [rotate(k,w,b['prime_rad']) for k in (u,w,mul(v,-1))]
        spin = mul(w,tau/b['spin_s'])
        r = sub(pos,centre)
        v = sub(sub(vel,base),cross(spin,r))
        def roundtrip(vec):
            return add(*(mul(ax,dot(ax,vec)) for ax in axes_now))
        new_r = roundtrip(r)
        record('transfer_m',hypot(*sub(pos,add(centre,new_r))))
        record('transfer_m_s',hypot(*sub(vel,add(base,cross(spin,new_r),roundtrip(v)))))
    for key, value in errors.items():
        limit = {'local_m':.002,'speed_m_s':1e-6,'derivative':1e-8,'barycentre_m':1e-4,
                 'impulse_m_s':1e-10,'transfer_m':.001,'transfer_m_s':1e-8}.get(key,1e-11)
        check(value < limit, key+' '+str(value))
    for lon, lat in [(0,0), (180,0), (-180,0), (44,90), (25,-90), (-96,4.14)]:
        a, b = lon*pi/180, lat*pi/180
        x,y,z = sin(a)*cos(b),sin(b),-cos(a)*cos(b)
        check(abs(atan2(y,hypot(x,z))-b)<1e-12 and
              (abs(lat)==90 or abs(remainder(atan2(x,-z)-a,tau))<1e-12),'atlas')
    rejected = []
    for case in ('unbound','km_as_m','crossing','hill','duplicate','spin','roche'):
        fixture = copy.deepcopy(DATA)
        items = {b['id']:b for b in fixture['bodies']}
        if case=='unbound': items['rubis']['orbit'][1] = 1
        if case=='km_as_m': items['selena']['orbit'][0] /= 1000
        if case=='crossing': items['rubis']['orbit'][0] = items['elyria']['orbit'][0]
        if case=='hill': items['selena']['orbit'][0] *= 10
        if case=='duplicate': items['nox']['id'] = 'ignis'
        if case=='spin': items['nerea']['spin_s'] = 1
        if case=='roche': items['phobris']['orbit'][0] = 4500000
        try:
            pairs(build(fixture))
        except ValueError:
            rejected.append(case)
        else:
            raise ValueError('failed negative control '+case)
    return dict(result='PASS', samples=samples, maxErrors=errors, negativeControls=rejected,
                reload=True, atlasDirections=6, frameRoundtrips=14)


def table(header, rows):
    return '| '+' | '.join(header.split(';'))+' |\n|'+'---|'*(header.count(';')+1)+'\n'+''.join(
        '| '+' | '.join(map(str,row))+' |\n' for row in rows)


def tables(bodies, stats):
    all_b = list(bodies.values())
    def name(key):
        return bodies[key]['name']
    def pretty(value):
        return f'{value:.5g}'
    out = '# Численный паспорт · компактная система R1\n\n[Обзор](Overview.md) · [SI и состояния в AE0](system.json) · [Контроль](../Reports/OA-CS-001/R1/checks.json)\n\n'
    out += 'Вычислено из inputs.json. Масштаб ¼, вариант A и средние сутки Элирии утверждены. Звезда предложена для ревью. Для звезды g на фотосфере, для гигантов на уровне 1 бар. Вращение без знака, ↶ означает ретроградное. Наклон геометрический, отдельно от направления.\n\n'
    out += table('Тело;R км;Масса кг;ρ кг/м³;μ м³/с²;g м/с²;Вращение ч;Наклон °',[
        [b['name'],b['radius_m']//1000,pretty(b['mass_kg']),pretty(b['rho_kg_m3']),pretty(b['mu_m3_s2']),
         pretty(b['g_m_s2']),f"{b['spin_s']/3600:.5f}"+(' ↶' if b['sense']<0 else ' ↷'),pretty(degrees(b['tilt_rad']))] for b in all_b])
    out += '\n## Орбиты\n\nДлина в км, время в земных интервалах по 86 400 с, углы в градусах. Плоскости заданы в [контракте](ReferenceFrames.md).\n\n'
    out += table('Тело;Центр;a;e;i;Ω;ω;M₀;Период;Перицентр;Апоцентр',[
        [b['name'],name(b['parent']),round(b['orbit'][0]/1000), b['orbit'][1],
         *(pretty(degrees(x)) for x in b['orbit'][2:]), f"{b['period_s']/86400:.6f}",
         round(b['peri_m']/1000),round(b['apo_m']/1000)] for b in all_b[1:]])
    out += '\n## Тепловой ориентир\n\nДавление в Па, 0 означает пренебрежимо малое давление для расчёта. T в K. Диапазон — оценка среды. Альбедо Бонда и равновесная температура не задают локальную погоду.\n\n'
    out += table('Тело;Газовая среда;Давление;A;F(a) Вт/м²;T(a);T от…до',[
        [b['name'],b['atmosphere'],b['p_Pa'] if i else '—',b['bond'] if i else '—',pretty(b['flux_W_m2']) if i else '—',
         round(b['teq_K'],1) if i else '—','–'.join(map(str,b['temperature_K']))] for i,b in enumerate(all_b)])
    out += '\n## Орбитальные коридоры\n\nПланеты и спутники. Хилл у перицентра, Рош для жидкости, оба от центра в км. Отношение Q к сфере Хилла **родителя** приводится только у спутников. Последние столбцы — дифференциальное ускорение на родителе в м/с² и пробный поток тепла внутри спутника в Вт/м².\n\n'
    out += table('Тело;Хилл;Рош;Q / H;Синхр. радиус км;Прилив;Тепло',[
        [b['name'],round(b['hillPeri_m']/1000),round(b['roche_m']/1000),
         pretty(b['hillFraction']) if 'hillFraction' in b else '—',
         round(b['synchronous_m']/1000) if 'synchronous_m' in b else '—',
         pretty(b['tideOnParent_m_s2']),pretty(b['heat_W_m2']) if 'heat_W_m2' in b else '—'] for b in all_b[1:]])
    out += '\n## Соседние орбиты\n\nЗазор по радиусам от апоцентра внутреннего до перицентра внешнего. Для сопоставления периодов взята ближайшая дробь с числителем ≤ 12.\n\n'
    out += table('Пара;Зазор км;Δ Хилла;T₂/T₁;Дробь;Отклонение %',[
        [name(v['inner'])+' / '+name(v['outer']),round(v['gap_m']/1000),round(v['deltaHill'],2),
         round(v['ratio'],4),v['nearest'],round(100*v['offset'],3)] for v in stats if v['adjacent']])
    out += '\n## Скорости и освещение\n\nСкорости относительно родителя, км/с. Потоки на нормаль к лучу в Вт/м². Температура рассчитана из среднего по времени потока. Диаметр на расстоянии a.\n\n'
    out += table('Планета;v(a);v(q);v(Q);⟨F⟩;F(q);F(Q);T K;Ø °',[
        [b['name'],*(pretty(b[k]/1000) for k in ('speedAtA_m_s','speedPeri_m_s','speedApo_m_s')),
         *(pretty(b[k]) for k in ('meanFlux_W_m2','fluxPeri_W_m2','fluxApo_W_m2','teqMeanFlux_K','starDiameter_deg'))]
        for b in all_b if b['parent']=='aurelis'])
    return out


def outputs():
    bodies = build(DATA)
    stats = pairs(bodies)
    results = verify(bodies)
    results.update(pairs=stats, elyria=elyria(bodies))
    catalogue = dict(DATA, bodies=list(bodies.values()), sourceSHA256=hashlib.sha256(RAW).hexdigest(),
                     epochStates=snapshot(bodies,0))
    def encode(v):
        return json.dumps(v,indent=2,ensure_ascii=False,allow_nan=False)+'\n'
    unity = HERE.parents[1]/'Assets/OrbitalApes/Celestial/Resources/Aurelis.json'
    return {HERE/'system.json':encode(catalogue), unity:encode(catalogue), REPORT/'checks.json':encode(results),
            HERE/'Parameters.md':tables(bodies,stats)}


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--write',action='store_true')
    write = parser.parse_args().write
    files = outputs()
    check(files == outputs(), 'nonrepeatable')
    for path, content in files.items():
        if write:
            path.parent.mkdir(parents=True,exist_ok=True)
            path.write_text(content,encoding='utf-8',newline='\n')
        check(path.read_text(encoding='utf-8') == content, 'stale '+path.name)
    print('Source SHA',hashlib.sha256(RAW).hexdigest())
    print('System SHA',hashlib.sha256(files[HERE/'system.json'].encode()).hexdigest())
    print('PASS: SI, apsides, Hill, Roche, states, frames, reload, negative controls and files')
