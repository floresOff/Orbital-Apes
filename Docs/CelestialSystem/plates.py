"""Generate standalone SVG plates. No external fonts, pictures or web requests."""
from math import cos, sin, tau, sqrt, radians
from html import escape
import json
from verify import HERE, AU, relative, dot, elyria, check
from xml.etree import ElementTree

catalogue = json.loads((HERE/'system.json').read_text(encoding='utf-8'))
B = {b['id']:b for b in catalogue['bodies']}
planets = list(B.values())[1:9]
out = HERE/'VisualConcepts'
out.mkdir(exist_ok=True)
white, faded, cyan, gold = '#edf4fa','#a4bdd2','#66e4d1','#f5bd68'
colors = ['#fa8656','#ffd695',cyan,'#ed8773','#e5ac7f','#ffe0ac','#72bbff','#c5bcf8']
parts = []


def text(x,y,value,size=22,c=white,weight=400,anchor='start'):
    parts.append(f'<text x="{x}" y="{y}" text-anchor="{anchor}" font-size="{size}" font-weight="{weight}" fill="{c}">{escape(str(value))}</text>')


def path(d,c,stroke=2,fill='none',opacity=1,extra=''):
    parts.append(f'<path d="{d}" fill="{fill}" stroke="{c}" stroke-width="{stroke}" opacity="{opacity}" {extra}/>')


def line(x,y,x2,y2,c=faded,w=1,o=.4,arr=False):
    path(f'M{x} {y}L{x2} {y2}',c,w,opacity=o,extra='marker-end="url(#arrow)"' if arr else '')


def disk(x,y,r,c,o=1):
    parts.append(f'<circle cx="{x}" cy="{y}" r="{r}" fill="{c}" opacity="{o}"/>')


def panel(x,y,w,h,fill='#102238',edge='#253d54'):
    parts.append(f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="16" fill="{fill}" stroke="{edge}"/>')


def start(index, title, caption):
    parts.clear()
    parts.append('''<svg xmlns="http://www.w3.org/2000/svg" width="1600" height="1000" viewBox="0 0 1600 1000" font-family="Segoe UI, DejaVu Sans, sans-serif">
    <defs>
      <radialGradient id="sun" cx="38%" cy="35%" r="70%"><stop stop-color="#fffcdc"/><stop offset=".69" stop-color="#ffc579"/><stop offset="1" stop-color="#eb744a"/></radialGradient>
      <radialGradient id="glow"><stop stop-color="#ec9652" stop-opacity=".4"/><stop offset="1" stop-color="#ec9652" stop-opacity="0"/></radialGradient>
      <radialGradient id="shade" cx="27%" cy="28%" r="75%"><stop stop-color="#fff" stop-opacity=".32"/><stop offset=".48" stop-color="#11263f" stop-opacity="0"/><stop offset="1" stop-color="#061322" stop-opacity=".95"/></radialGradient>
      <marker id="arrow" markerWidth="8" markerHeight="8" refX="7" refY="4" orient="auto"><path d="M0 0L8 4L0 8Z" fill="#66e4d1"/></marker>
    </defs><rect width="1600" height="1000" fill="#091624"/>''')
    text(70,65,'ORBITAL APES　 /　 АУРЕЛИС　　 •　　 OA-CS-001　 /　 R1',19,cyan,600)
    text(1530,65,f'{index:02}   /   08',20,faded,600,'end')
    text(68,138,title,53,white,650)
    text(71,184,caption,23,faded)
    line(70,920,1530,920)


def finish(slug,legend):
    text(70,964,legend,19,faded)
    doc = '\n'.join(parts)+'</svg>\n'
    ElementTree.fromstring(doc)
    (out/(slug+'.svg')).write_text(doc,encoding='utf-8',newline='\n')


def sun(x,y,r):
    disk(x,y,2.4*r,'url(#glow)')
    disk(x,y,r,'url(#sun)')


def globe(x,y,r,c):
    disk(x,y,r,c)
    if r > 35 and c in colors[4:7]:
        clip=f'body{x}_{y}'
        parts.append(f'<clipPath id="{clip}"><circle cx="{x}" cy="{y}" r="{r}"/></clipPath>')
        parts.append(f'<g clip-path="url(#{clip})">')
        for j in range(24):
            yy=y+r*(j/12-1)
            w=(1.15+cos(j*3.71))*r*.065
            tint=['#764330','#b87743','#214b82'][colors.index(c)-4] if j%3 else '#fff8da'
            path(f'M{x-r} {yy} q{r*.5} {-r*.14} {r} {-r*.08} t{r} {-r*.08}',tint,w,opacity=.19)
        if c==colors[4]:
            parts.append(f'<ellipse cx="{x-r*.34}" cy="{y+r*.22}" rx="{r*.23}" ry="{r*.09}" fill="#b96643" stroke="#f3c7a2" stroke-width="3"/>')
        parts.append('</g>')
    disk(x,y,r,'url(#shade)')


def orbit(b, x,y, scale, c, base=((1,0,0),(0,0,-1)), mark=8):
    def xy(p):
        return x+dot(p,base[0])*scale, y-dot(p,base[1])*scale
    points = [xy(relative(b,i*b['period_s']/360)[0]) for i in range(360)]
    check(all(40<a<1560 and 192<z<915 for a,z in points),b['id'])
    path('M'+'L'.join(f'{u:.2f} {v:.2f}' for u,v in points)+'Z',c,1.9,opacity=.66)
    u,v = points[0]
    disk(u,v,mark+5,c,.16)
    globe(u,v,mark,c)


def scale_bar(x,y,w,label):
    line(x,y,x+w,y,white,2,1)
    for k in (x,x+w):
        line(k,y-5,k,y+5,white,2,1)
    text(x,y-15,label,17,faded)


start(1,'Восемь орбит Аурелис','Положение в эпоху AE0   /   Проекция на плоскость орбиты Элирии   /   Две линейные шкалы')
for j,(x,unit) in enumerate([(380,29.8),(1150,688)]):
    text(x-300,242,['01    ВНЕШНЯЯ СИСТЕМА','02    ВНУТРЕННИЕ МИРЫ'][j],18,faded,600)
    for i,b in enumerate(planets[:4] if j else planets):
        orbit(b,x,556,unit/AU,colors[i],mark=1 if not j and i<4 else 10)
    sun(x,556,6 if not j else 14)
    scale_bar(x-296,820,(2.5 if not j else .125)*unit,['2,5 а.е.','0,125 а.е.'][j])
    for n in range(4):
        k=n if j else n+4
        xx=x-295+n*156
        disk(xx,875,6,colors[k])
        text(xx+15,882,planets[k]['name'],20)
line(781,218,781,895)
finish('01-Orbits','В фокусе каждой схемы — Аурелис. Диски условны. Внутренние орбиты слева сливаются у звезды. Ось +X направлена вправо.')

start(2,'Размеры миров','Диаметры в каждой группе даны в едином линейном масштабе. Подписи показывают радиус в километрах.')
sun(365,542,290)
text(365,538,'Аурелис',42,'#593129',650,'middle')
text(365,581,'389 592 км',26,'#593129',500,'middle')
globe(718,542,290*59000/389592,colors[4])
text(718,620,'Титанор',18,white,500,'middle')
scale_bar(78,873,250000*290/389592,'250 000 км')
line(788,230,788,882)
for group,yy,scale in [([4,5,6],380,122/59000),([0,1,2,3,7],727,60/5890)]:
    xx=826
    text(xx,yy-(140 if yy==380 else 100),'ГИГАНТЫ' if yy==380 else 'ТВЁРДЫЕ МИРЫ',18,faded,600)
    for i,x in zip(group,([955,1218,1440] if yy==380 else [878,1022,1166,1310,1454])):
        b=planets[i]
        r=b['radius_m']/1000
        globe(x,yy,r*scale,colors[i])
        text(x,yy+(158 if yy==380 else 101),b['name'],21,white,600,'middle')
        text(x,yy+(188 if yy==380 else 131),f'{r:,.0f}'.replace(',',' '),20,faded,400,'middle')
line(825,596,1530,596)
finish('02-Radii','Слева Титанор и звезда в одной шкале. Справа два увеличения. Расстояния между центрами и цвета условны. Кольца опущены.')

start(3,'Путь от звезды','Большая полуось в астрономических единицах   /   Штрих на конце полосы показывает интервал от q до Q')
for g,limit in enumerate([.5,11]):
    y=282+g*346
    for j in range(6):
        x=286+j*208
        line(x,y-12,x,y+254,faded,1,.23)
        text(x,y-26,f'{limit*j/5:g}'.replace('.',','),19,faded,400,'middle')
    for j,b in enumerate(planets[4*g:4*g+4]):
        yy=y+j*65+22
        c=colors[4*g+j]
        def px(a):
            return 286+1040*a/AU/limit
        text(74,yy+8,b['name'],24,white,600)
        line(286,yy,px(b['orbit'][0]),yy,c,12,.48)
        line(px(b['peri_m']),yy,px(b['apo_m']),yy,c,3,1)
        for end in ('peri_m','apo_m'):
            x=px(b[end])
            line(x,yy-9,x,yy+9,c,2,1)
        disk(px(b['orbit'][0]),yy,6,c)
        text(1518,yy+8,f"{b['orbit'][0]/AU:g}".replace('.',',')+' а.е.',23,c,600,'end')
finish('03-Distances','Верхняя шкала до 0,5 а.е., нижняя до 11 а.е.  1 а.е. = 149 597 870,7 км.   •   Большая полуось Нокса в 37,6 раза больше, чем у Элирии.')

start(4,'Две луны Элирии','Вид со стороны северного полюса   /   Проекция на экватор Элирии в AE0')
e=B['elyria']
for k,c in [('selena','#dccab9'),('phobris','#ee9469')]:
    orbit(B[k],440,550,8e-6,c,e['equator'],11)
globe(440,550,23,cyan)
text(440,601,'Элирия',21,white,500,'middle')
scale_bar(80,870,160,'20 000 км')
for j,(key,c) in enumerate([('phobris','#ee9469'),('selena','#dccab9')]):
    b=B[key]
    y=228+j*232
    panel(862,y,660,210)
    disk(905,y+47,9,c)
    text(932,y+56,b['name'],30,white,600)
    text(1480,y+54,f"{b['period_s']/3600:.2f} ч".replace('.',','),27,c,600,'end')
    text(897,y+110,f"Орбита   {b['orbit'][0]/1000:,.0f} км      /      Радиус   {b['radius_m']/1000:g} км".replace(',',' '),23)
    text(897,y+167,'Видимый диаметр при r = a',21,faded)
    text(1480,y+167,f"{b['apparent_deg']:.3f}°".replace('.',','),24,c,500,'end')
text(870,744,'ИЗ ЦЕНТРА ЭЛИРИИ   /   ОБЩАЯ ШКАЛА УГЛОВ',18,faded,600)
for i,(k,c) in enumerate([('aurelis',gold),('phobris','#ee9469'),('selena','#dccab9')]):
    diam=elyria(B)['starDiameter_deg'] if not i else B[k]['apparent_deg']
    x=962+223*i
    disk(x,812,diam*49,c)
    text(x,892,B[k]['name'],19,white,500,'middle')
finish('04-Moons','Слева орбиты в масштабе, тела увеличены. Справа диски при полном освещении. Фактический угол на поверхности зависит от точки наблюдения.')

start(5,'Северное лето Элирии','Сечение в момент солнцестояния   /   Геометрические углы в масштабе, размеры и расстояния условны')
tilt=e['tilt_rad']
x,y,r=522,510,206
sun(16,y,98)
for yy in range(y-175,y+176,70):
    line(143,yy,x-sqrt(r*r-(yy-y)**2)-11,yy,cyan,2,.8,True)
disk(x,y,r,'#172e46')
path(f'M{x} {y-r} A{r} {r} 0 0 0 {x} {y+r}Z','none',0,cyan)
disk(x,y,r,'url(#shade)')
line(x,y-279,x,y+250,white,1,.6)
dx,dy=sin(tilt),cos(tilt)
line(x+dx*274,y+dy*274,x-dx*274,y-dy*274,white,3,1)
line(x-238*dy,y-238*dx,x+238*dy,y+238*dx,gold,2,1)
text(385,245,'N',23,white,600)
text(638,774,'S',23)
path(f'M{x} {y-242} A242 242 0 0 0 {x-dx*242} {y-dy*242}',gold,3)
text(454,250,'22°',22,gold,600)
text(310,835,'День',23,cyan,600)
text(627,835,'Ночь',23,faded,600)
text(859,267,'СОБЫТИЯ СЕВЕРНОГО ПОЛУШАРИЯ',19,cyan,600)
text(859,308,'Отсчёт в средних солнечных сутках по 12 ч',21,faded)
season=elyria(B)['season_s']
for j,label in enumerate(['Весеннее равноденствие','Летнее солнцестояние','Осеннее равноденствие','Зимнее солнцестояние','Начало нового года']):
    yy=380+j*87
    text(859,yy,label,23)
    text(1518,yy,f"+{(season+[e['period_s']])[j]/43200:.2f}".replace('.',','),25,gold if j==1 else white,600,'end')
    line(859,yy+28,1518,yy+28)
text(858,830,'Полярные круги   ±68°      /      Тропики   ±22°',23,cyan)
finish('05-Seasons','Золотая линия — экватор. Вертикаль — нормаль к орбите и граница освещения в этом сечении. Без прецессии и рефракции.')

start(6,'От эпохи к кадру Unity','Предлагаемые границы ответственности   /   Одна выборка в момент t для всех потребителей')
def box(x,y,w,tag,a,b,accent=cyan):
    panel(x,y,w,155)
    text(x+24,y+36,tag,16,accent,600)
    text(x+24,y+82,a,26,white,600)
    text(x+24,y+121,b,19,faded)

for i,(tag,a,b) in enumerate([
    ('01    ДАННЫЕ','SystemDefinition','Параметры, SI, версия и эпоха'),
    ('02    ВРЕМЯ','SimulationClock','Абсолютный t, пауза, переход'),
    ('03    МОДЕЛЬ','Провайдер движения','Кеплер или численное решение')]):
    x=70+i*510
    box(x,235,440,tag,a,b)
    line(x+220,390,x+220,470,cyan,2,.9,True)
panel(70,473,1460,142,'#103039','#38726e')
text(99,527,'CelestialEphemeris   /   BodyRotationModel',32,white,600)
text(99,575,'Единый снимок     •     p, v, R, ω     •     double3 и ортонормированные оси     •     идентификатор эпохи и версии',22,cyan)
for i,(tag,a,b) in enumerate([
    ('04    КООРДИНАТЫ','ReferenceFrame','Инерциальные и местные оси'),
    ('05    ОТОБРАЖЕНИЕ','FloatingOrigin','Камера, освещение, видимые тела'),
    ('06    БУДУЩИЕ АППАРАТЫ','Модель сил','Переход между центрами масс')]):
    x=70+i*510
    box(x,697,440,tag,a,b,gold)
    line(x+220,615,x+220,693,cyan,2,.9,True)
line(510,773,576,773,cyan,2,.9,True)
finish('06-Architecture','Состояние аппаратов сохраняется отдельно. Transform и Render Space не участвуют в обратном вычислении орбит.')

from verify import REPORT
analysis = json.loads((REPORT/'analysis.json').read_text(encoding='utf-8'))
old = json.loads((REPORT/'baseline.json').read_text(encoding='utf-8'))
start(7,'Как изменилась система','Большая полуось в миллионах километров   /   Время оборота в земных сутках')
for x,v in [(74,'МИР'),(301,'ОРБИТА   /   A  →  R1'),(1010,'МЛН КМ'),(1430,'ГОД')]:
    text(x,253,v,18,faded,600,'end' if x>900 else 'start')
for j,b in enumerate(planets):
    y=300+j*76
    a=old['bodies'][j+1]['orbit'][0]
    t=tau*sqrt(a**3/(catalogue['G']*(old['bodies'][0]['mass_kg']+b['mass_kg'])))
    text(75,y+13,b['name'],25,white,600)
    for k,(r,period) in enumerate([(a,t),(b['orbit'][0],b['period_s'])]):
        w=480*r/a
        yy=y-11+k*26
        c=cyan if k else faded
        line(301,yy,301+w,yy,c,5,.88)
        disk(301+w,yy,5,c)
        text(1010,yy+7,f'{r/1e9:.4f}'.replace('.',','),20,c,500,'end')
        text(1430,yy+7,f'{period/86400:.3f}'.replace('.',','),20,c,500,'end')
finish('07-Compression','Каждая пара полос в собственной шкале. Серый — 100% прежней полуоси, бирюзовый — 25%. Меньшая масса звезды удлиняет оборот при данном радиусе.')

start(8,'От Элирии к соседним мирам','Переход Гомана   /   Плоские круговые орбиты   /   Полуэллипс от бирюзовой точки до золотой')
for i,key in enumerate(('vespera','rubis','titanor','kronos')):
    route=analysis['routes'][key]
    v=route['compact']
    x=75+745*(i%2)
    y=228+340*(i//2)
    panel(x,y,705,318)
    cx,cy=x+152,y+158
    r,s=v['start_m'],v['end_m']
    scale=123/max(r,s)
    r,s=r*scale,s*scale
    for radius,c in ((r,cyan),(s,gold)):
        parts.append(f'<circle cx="{cx}" cy="{cy}" r="{radius}" fill="none" stroke="{c}" stroke-opacity=".48" stroke-width="1.6"/>')
    path(f'M{cx+r} {cy} A{(r+s)/2} {sqrt(r*s)} 0 0 0 {cx-s} {cy}',white,3)
    disk(cx,cy,4,gold)
    disk(cx+r,cy,5,cyan)
    disk(cx-s,cy,5,gold)
    text(x+312,y+62,B[key]['name'],27,white,600)
    text(x+312,y+129,f"{v['time_s']/86400:.2f} сут".replace('.',','),36,cyan,600)
    dv=(v['departure_m_s']+v['arrival_m_s'])/1000
    text(x+312,y+191,f"Σ Δv      {dv:.2f} км/с".replace('.',','),23)
    text(x+312,y+242,f"Окно каждые {v['synodic_s']/86400:.1f} сут".replace('.',','),21,faded)
finish('08-Transfers','Радиусы в масштабе внутри каждой панели. Диски условны. Земные сутки по 86 400 с. Импульсы без вылета с поверхности и захвата у цели.')
print('PASS: eight SVG plates')
