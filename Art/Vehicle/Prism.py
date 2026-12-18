"""Orbital Apes • parametric dual-channel spectrograph in Blender, metres, +Z to nose."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Optics'))
sys.dont_write_bytecode=True
from Hardware import *


# Inline dichroic relay, electronics in the annulus, no radial mount.
VIOLET='6855B14D'
IR='CA553A49'
COLD='67ADD569'
def prism():
    g=Body('L6')
    g.section('Structural sleeve')
    g.spin(O,[(.611,-.172),(.66,-.176,SILVER),(.673,-.17,STEEL),
        (.712,-.165,WHITE),(.716,-.154,WHITE),(.716,-.126,SILVER),
        (.697,-.116,INDIGO),(.664,-.113,COBALT),(.664,.111,DARK),
        (.684,.117,SILVER),(.71,.117,AMBER),(.717,.127,CREAM),
        (.717,.15,WHITE),(.704,.16,SILVER),(.671,.161,STEEL),(.667,.177,SILVER),
        (.646,.177,BLACK),(.642,.169,STEEL),(.612,.169,CREAM),
        (.59,.152,SILVER),(.59,.131,INDIGO),(.559,.125,STEEL),
        (.556,.101,BLACK),(.47,.092,BLACK),(.367,.11,INDIGO),
        (.334,.15,STEEL),(.322,.15,SILVER),(.309,.14,GOLD),
        (.309,.108,BLACK),(.223,.092,INDIGO),(.164,.114,STEEL),
        (.14,.124,BLACK),(.14,-.098,INDIGO),(.161,-.103,STEEL),
        (.203,-.106,BLACK),(.208,-.139,STEEL),(.244,-.145,COBALT),
        (.51,-.145,WHITE),(.544,-.154,DARK),(.579,-.154,SILVER),
        (.582,-.168,STEEL),(.611,-.172,BLACK)],64)
    g.section('Coaxial beam splitter')
    glass(g,O+Z*.069,Z,.137,32)
    g.spin(O,[(0,-.116),(.131,-.116,BLACK),(.145,-.113,DARK),(.151,-.088,INDIGO),(0,-.088,DARK)],32)
    for j in range(32):
        p=rad(tau*j/32)*.625+Z*.167
        g.tube(p,p+.005*Z,.01,BLACK,6)
        g.tube(p+.005*Z,p+.006*Z,.0068,STEEL if j%4 else AMBER,6)
    for j in range(12):
        a=tau*j/12
        m=Matrix.Rotation(a,3,'Z')
        def item(p,d,c,b=0):
            if b:g.box(m@V(p),d,c,b,m)
            else:g.plate(m@V(p),d,c,m)
        item((.446,0,.112),(.211,.036,.03),STEEL,.006)
        item((.444,0,.129),(.118,.019,.005),SILVER)
        item((.663,0,0),(.03,.31,.217),BLACK,.005)
        item((.68,0,0),(.022,.29,.2),CREAM,.006)
        if j%3==0:
            g.section('Wavelength fiducials')
            item((.698,0,0),(.018,.235,.133),INDIGO,.007)
            for i,c in enumerate([VIOLET,COBALT,COLD,CYAN,FOIL,AMBER,IR]):
                item((.71,(i-3)*.028,.002),(.008,.019,.042+.024*min(i,6-i)),c)
            item((.694,0,-.082),(.009,.186,.014),VIOLET)
        elif j%3==1:
            g.section('Cold detector and heat straps')
            item((.691,0,0),(.026,.21,.154),DARK,.006)
            for i in range(-4,5):item((.702,.022*i,0),(.024,.007,.133),STEEL)
            for k in (-1,1):
                item((.693,.122*k,.02),(.014,.019,.102),COPPER)
        else:
            g.section('Data buses')
            item((.695,0,.036),(.015,.178,.048),VIOLET)
            item((.696,0,-.041),(.018,.215,.067),SILVER,.004)
            for k in (-1,1):
                p=m@V((.703,k*.071,-.042))
                d=m@X
                g.tube(p,p+d*.009,.019,BLACK,8)
                g.tube(p+d*.009,p+d*.012,.013,GOLD,8)
            item((.706,0,.037),(.008,.069,.009),WHITE)
        for k in (-1,1):
            t=m@V((.69,k*.123,-.079))
            g.tube(t,t+m@X*.007,.006,STEEL,6)
        a+=pi/12
        m=Matrix.Rotation(a,3,'Z')
        item((.669,0,0),(.025,.037,.24),SILVER,.006)
        item((.684,0,.055),(.016,.027,.049),GOLD)
    return g.build('Hardware')

if __name__=='__main__':
    save_workbench([prism()],'L6 • Coaxial spectrograph','Aurelis-Prism.blend',2.2)
