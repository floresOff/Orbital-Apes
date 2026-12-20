"""Orbital Apes • G2. Articulation axes in LandingKit.cs, metres.
The assembly comprises a saddle, oleo with fork, two trailing braces and a self-levelling shoe.
"""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Optics'))
sys.dont_write_bytecode=True
from Hardware import *

GRAPHITE='1C2A408B'
GASKET='0C14232A'
WHITE_HOT='D1DDE34A'
FOIL_DARK='9C5812CF'


def saddle(g):
    g.section("Saddle")
    g.box(V((-.174,0,.031)),(.118,.303,.392),GRAPHITE,.015)
    g.box(V((-.121,0,.031)),(.046,.318,.33),WHITE_HOT,.01)
    g.box(V((-.085,0,.125)),(.128,.187,.134),BLACK,.01)
    g.box(V((-.1,0,-.074)),(.06,.269,.085),INDIGO)
    for i in (-1,1):
        p=Y*.131*i
        g.box(p+V((-.046,0,.077)),(.201,.043,.245),BLUE,.012)
        for z in (-.126,.21):
            g.tube(p+V((-.246,0,z)),p+V((-.115,0,z)),.027,STEEL,8)
            g.tube(p+V((-.116,0,z)),p+V((-.103,0,z)),.019,SILVER,6)
        g.box(p+V((.042,0,.041)),(.022,.048,.118),AMBER,.003)
        g.tube(Y*.069*i+Z*.153,Y*.164*i+Z*.153,.056,STEEL,12)
        g.tube(Y*.155*i+Z*.153,Y*.178*i+Z*.153,.042,WHITE,12)
        g.tube(Y*.179*i+Z*.153,Y*.183*i+Z*.153,.024,DARK,6)
        g.tube(V((-.028,i*.079,-.078)),V((-.028,i*.169,-.078)),.038,SILVER,10)
    g.box(V((-.018,0,.215)),(.173,.252,.052),WHITE_HOT,.01)
    g.box(V((-.018,0,.242)),(.049,.238,.012),AMBER,.002)
    for i in range(-2,3):
        g.box(V((.074,.039*i,.215)),(.009,.025,.025),BLACK,.001)


def oleo(g):
    g.section("Shock absorber")
    g.spin(O,[(0,0),(.077,0,STEEL),(.081,.075,BLACK),(.07,.106,SILVER),
              (.07,.385,WHITE_HOT),(.065,.415,STEEL),(.065,.485,AMBER),(.07,.49,GOLD),
              (.067,.548,BLACK),(.054,.552,STEEL),(.054,.582,DARK),(.046,.588,BLACK),
              (.044,.857,SILVER),(.052,.866,BLACK),(.052,.925,BLUE),(.058,.937,DARK),
              (.058,.979,AMBER),(.032,1,STEEL),(0,1,STEEL)],12)
    for z in (.17,.27,.325):
        g.belt(.071,z,.014,BLUE,12)
    for i in (-1,1):
        g.tube(Y*.067*i+Z*.139,Y*.067*i+Z*.391,.012,STEEL,6)
    g.tube(Y*(-.098),Y*.098,.055,SILVER,12)


def brace(g):
    g.section('Trailing stabilizer')
    g.spin(O,[(0,0),(.026,0,BLACK),(.026,.409,STEEL),(.029,.416,SILVER),
              (.029,.542,AMBER),(.021,.552,BLACK),(.017,.954,SILVER),
              (.023,.968,STEEL),(.023,1,DARK),(0,1,DARK)],8)


def shoe(g):
    g.section("Skid plate")
    g.spin(O,[(0,0),(.14,0,BLACK),(.162,.01,BLACK),(.168,.026,STEEL),(.165,.042,WHITE_HOT),
              (.132,.042,AMBER),(.11,.054,GRAPHITE),(.086,.054,STEEL),(.058,.081,BLACK),(0,.081,STEEL)],16)
    for i in range(8):
        a=tau*i/8
        g.plate(rad(a)*.127+Z*.053,(.061,.026,.015),AMBER if i%2==0 else STEEL,Matrix.Rotation(a,3,'Z'))
    g.tube(V((0,-.127,.074)),V((0,.127,.074)),.032,STEEL,10)
    for i in (-1,1):
        g.tube(V((0,.126*i,.074)),V((0,.145*i,.074)),.022,SILVER,6)


pieces=[]
for code,part in [('G2',saddle),('G2Jack',oleo),('G2Brace',brace),('G2Foot',shoe)]:
    piece=Body(code)
    part(piece)
    pieces.append(piece.build('Hardware'))

frame,arm,rod,plate=pieces
toe=V((.65,0,-1.244))
plate.location=coords@toe
for obj,a,b in [(arm,Z*.153,toe+Z*.074),(rod,V((-.028,.13,-.078)),toe+V((0,.13,.074)))]:
    obj.location=coords@a
    obj.rotation_euler=(coords@(b-a)).to_track_quat('Z','Y').to_euler()
    obj.scale.z=(b-a).length
spare=rod.copy()
sc.collection.objects.link(spare)
spare.location.y*=-1
save_workbench(pieces+[spare],"Venets • G2",'Aurelis-G2.blend',2.4,(2.3,.96,-.417))
