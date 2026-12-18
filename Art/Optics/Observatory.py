"""Build the editable axial observatory and guidance bus in Blender 5.3 (background, factory defaults)."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.dont_write_bytecode=True
from Hardware import *


def computer():
    g=Body("C0")
    # 1.44 m standard stack. Outer port rings on both ends; four 90° groups
    # of service panels. Hardpoints remain flush for side mounted equipment.
    g.section("Dock faces")
    g.spin(O,[(0,-.46),(.37,-.46,BLACK),(.393,-.45,STEEL),(.52,-.45,DARK),(.55,-.46,SILVER),
              (.67,-.46,STEEL),(.72,-.439,WHITE),(.72,-.379,SILVER),(.641,-.366,STEEL),
              (.641,.366,DARK),(.72,.379,STEEL),(.72,.439,SILVER),(.67,.46,WHITE),(.55,.46,STEEL),
              (.52,.449,SILVER),(.393,.449,DARK),(.37,.46,STEEL),(0,.46,BLACK)],48)
    for d in (-1,1):
        for i in range(12):
            q=rad(i*tau/12)*.466
            g.tube(q+d*Z*.448,q+d*Z*.459,.026,GOLD,8)
        g.belt(.66,d*.352,.023,AMBER,48)
        g.belt(.65,d*.329,.018,STEEL,48)
    for i in range(12):
        a=tau*i/12
        mat=Matrix.Rotation(a,3,'Z')
        def panel(x,y,z,h,w,t,c,e=0):
            p=mat@V((x,y,z))
            if e:g.box(p,(h,w,t),c,e,mat)
            else:g.plate(p,(h,w,t),c,mat)
        g.section("Avionics trays")
        panel(.646,0,0,.066,.328,.636,WHITE if i%3 else STEEL,.018)
        if i%3==0:
            g.section("Computer and status")
            panel(.681,0,.064,.022,.277,.418,BLACK,.011)
            for k in range(5):
                panel(.695,-.096+.048*k,.102,.017,.024,.247,STEEL)
                panel(.706,-.096+.048*k,.21,.012,.024,.018,AMBER if k==1 else SILVER)
                panel(.695,-.09+.045*k,-.079,.012,.023,.024,CYAN if k<3 else AMBER)
            panel(.686,0,-.21,.026,.267,.099,CREAM,.008)
            for k in (-1,1):
                p=mat@V((.698,k*.074,-.21))
                g.tube(p,p+.014*rad(a),.038,DARK,8)
                g.tube(p+.014*rad(a),p+.019*rad(a),.024,COPPER,10)
        elif i%3==1:
            g.section("Thermal louvres")
            panel(.68,0,.072,.022,.257,.41,DARK,.01)
            for k in range(7):
                panel(.696,0,-.093+k*.055,.019,.214,.024,SILVER)
            panel(.681,0,-.228,.008,.309,.084,COBALT)
            for k in range(2):
                panel(.686,-.101+.038*k,-.228,.004,.019,.048,WHITE)
        else:
            g.section("Access lockers")
            panel(.674,0,.031,.048,.29,.45,CREAM,.019)
            panel(.701,-.031,.057,.005,.033,.237,AMBER)
            panel(.701,.029,.057,.005,.033,.237,BLUE)
            panel(.685,0,-.228,.01,.309,.084,COBALT)
            for k in (-1,1):
                panel(.701,k*.104,-.125,.009,.032,.026,STEEL)
    return g.build("Hardware")

def observatory():
    g=Body("O5")
    g.section("Instrument bay")
    g.spin(O,[(0,-1.82),(.36,-1.82,BLACK),(.49,-1.811,STEEL),(.56,-1.82,BLACK),
              (.67,-1.82,STEEL),(.72,-1.8,SILVER),(.72,-1.744,WHITE),(.62,-1.705,STEEL),
              (.62,-.926,COPPER),(.714,-.89,STEEL),(.714,-.82,SILVER),(.675,-.798,DARK),
              (.675,-.458,WHITE),(.651,-.431,STEEL),(.596,-.42,BLACK),(0,-.42,BLACK)],56)
    for i in range(10):
        a=tau*i/10
        mat=Matrix.Rotation(a,3,'Z')
        def panel(x,y,z,h,w,t,c,e=0):
            p=mat@V((x,y,z))
            if e:g.box(p,(h,w,t),c,e,mat)
            else:g.plate(p,(h,w,t),c,mat)
        panel(.628,0,-1.321,.089,.37,.681,STEEL,.015)
        panel(.659,0,-1.32,.049,.333,.639,CREAM,.021)
        panel(.682,0,-1.538,.01,.321,.135,COBALT)
        for k in (-1,1):
            panel(.688,k*.105,-1.078,.019,.064,.043,DARK,.008)
        if i%2:
            g.section("Fine guidance")
            panel(.683,0,-1.314,.03,.254,.234,DARK,.013)
            panel(.699,0,-1.299,.009,.214,.105,GLASS)
            panel(.706,0,-1.383,.006,.136,.021,FOIL)
        else:
            g.section("Cryogenic radiators")
            for j in range(5):panel(.688,0,-1.181-j*.054,.008,.221,.024,STEEL)
            panel(.69,.06,-1.532,.008,.062,.047,AMBER)
    g.section("Primary mirror and baffle")
    g.spin(O,[(.596,-.418),(.583,-.409,SILVER),(.562,-.398,CYAN),(.47,-.425,'2F6694E5'),
              (.34,-.458,'315483E9'),(.173,-.476,'203D6DE8'),(.161,-.462,GOLD),(.144,-.40,BLACK),
              (.105,-.161,BLACK),(.093,-.159,STEEL),(.085,-.36,BLACK),(0,-.36,INDIGO)],56)
    g.section("Optical bench")
    g.spin(O,[(.67,-.51),(.682,-.448,SILVER),(.682,-.377,STEEL),(.67,-.367,AMBER),
              (.67,-.18,AMBER),(.664,-.156,WHITE),(.664,.983,CREAM),(.688,1.012,SILVER),
              (.688,1.067,STEEL),(.674,1.09,COBALT),(.674,1.597,WHITE),(.691,1.602,SILVER),
              (.691,1.695,DARK),(.689,1.762,STEEL),(.66,1.806,WHITE),(.626,1.82,SILVER),
              (.603,1.82,DARK),(.596,1.781,GOLD),(.596,1.753,BLACK),(.612,1.741,DARK),
              (.612,-.427,BLACK),(.59,-.426,STEEL)],56)
    for z in (.24,.65,.935,1.276,1.55):g.belt(.682 if z<1 else .691,z,.033,SILVER,56)
    for z in (-.11,.42,.82,1.618):
        g.spin(O,[(.616,z-.017),(.572,z,DARK),(.614,z+.012,BLACK)],40)
    slots(g,.693,1.645,32,.039,.043,STEEL)
    slots(g,.674,-.268,12,.073,.072,DARK)
    g.section("Door actuators and signal conduits")
    for j in range(4):
        a=tau*(j+.26)/4
        mat=Matrix.Rotation(a,3,'Z')
        p=rad(a)
        g.plate(p*.681+Z*.56,(.031,.109,2.104),STEEL,mat)
        g.plate(p*.699+Z*.538,(.009,.05,2.091),WHITE,mat)
        for k in (-.57,.246,.652,1.05,1.572):
            g.box(p*.687+Z*k,(.043,.142,.077),SILVER,.011,mat)
        if j%2==0:
            g.box(p*.687+Z*1.606,(.045,.173,.252),DARK,.012,mat)
            g.plate(p*.711+Z*1.612,(.005,.112,.148),AMBER,mat)
        g.plate(p*.677+Z*1.367,(.019,.194,.058),COBALT,mat)
    g.section("Secondary spider")
    for j in range(4):
        a=tau*j/4
        p=rad(a)
        mat=Matrix.Rotation(a,3,'Z')
        g.plate(p*.38+Z*1.239,(.491,.013,.067),STEEL,mat)
        g.plate(p*.38+Z*1.276,(.491,.016,.009),GOLD,mat)
        g.box(p*.581+Z*1.235,(.064,.09,.16),BLACK,.008,mat)
    g.spin(O,[(0,1.095),(.131,1.099,INDIGO),(.158,1.126,GOLD),(.158,1.29,DARK),
              (.145,1.31,STEEL),(.118,1.322,BLACK),(.091,1.322,SILVER),(.084,1.342,COBALT),
              (0,1.342,BLUE)],32)
    return g.build()

parts=[observatory(),computer()]
parts[0].location.z=.46
parts[1].location.z=-1.82
save_workbench(parts,"Axial observatory","Aurelis-Observatory.blend",6.4,(1.,1.4,-.78))
