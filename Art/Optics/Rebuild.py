"""Build the editable optical instruments in Blender 5.3 (background, factory defaults)."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.dont_write_bytecode=True
from Hardware import *

def wide():
    g=Body('O2')
    mount(g,.155,.34)
    g.section('Two axis gimbal')
    g.box((-.039,0,-.116),(.162,.233,.07),SILVER,.011)
    g.box((-.039,0,-.151),(.144,.237,.013),BLUE,.003)
    g.tube((0,0,-.099),(0,0,-.067),.068,BLACK,24)
    g.spin((0,0,-.069),[(.066,0),(.077,.002,STEEL),(.077,.014,AMBER),(.07,.016,STEEL)],24)
    for i in (-1,1):
        g.box((-.002,i*.112,-.001),(.076,.031,.16),CREAM,.01)
        g.tube((0,i*.083,.044),(0,i*.134,.044),.037,DARK,24)
        g.tube((0,i*.134,.044),(0,i*.14,.044),.027,COBALT,24)
        g.tube((0,i*.14,.044),(0,i*.142,.044),.013,SILVER,10)
    g.section('Panoramic sensor')
    g.box((-.014,0,.043),(.154,.187,.18),CREAM,.018)
    g.box((.046,0,.043),(.045,.191,.181),BLUE,.016)
    g.box((.067,0,.043),(.023,.18,.174),DARK,.012)
    # Lens stack and cyan antireflection ring.
    g.spin((0,0,.043),[(.075,.075),(.075,.085,STEEL),(.065,.092,BLACK),
         (.065,.098,AMBER),(.062,.101,BLACK),(.064,.113,DARK),(.07,.129,STEEL),
         (.07,.137,BLACK),(.065,.139,STEEL),(.053,.139,BLACK),(.051,.122,BLACK)],36,X)
    glass(g,(.122,0,.043),X,.051,36)
    for i in (-1,1):
        for j in (-1,1):
            t=V((.078,i*.068,.043+j*.064))
            g.tube(t,t+X*.003,.006,SILVER,8)
    for i in range(-3,4):
        g.plate((-.025,i*.018,.133),(.057,.01,.004),DARK)
    plugs(g,(.051,0,-.119),.095)
    return g.build()

def camera():
    g=Body('O3')
    mount(g,.26,.89)
    g.section('Dual thermal backplane')
    g.box((-.006,0,-.234),(.333,.342,.342),CREAM,.019)
    g.box((-.006,0,-.373),(.355,.36,.078),COBALT,.012)
    g.box((-.006,0,-.417),(.312,.33,.041),STEEL,.008)
    for t in (-1,1):
        g.box((-.01,t*.173,-.207),(.229,.017,.194),DARK,.006)
        for i in range(-4,5):
            g.plate((-.01,t*.196,-.207+i*.02),(.225,.037,.006),SILVER)
        g.plate((.130,t*.175,-.232),(.009,.009,.181),AMBER)
    g.section('Rotary zoom barrel')
    g.spin(O,[(0,-.07),(.176,-.07,DARK),(.176,-.021,BLUE),(.151,.003,STEEL),
        (.149,.098,BLACK),(.165,.109,GOLD),(.165,.182,CREAM),(.129,.22,SILVER),
        (.127,.297,BLACK),(.145,.318,STEEL),(.168,.414,DARK),
        (.168,.434,COBALT),(.157,.444,SILVER),(.142,.444,DARK),
        (.112,.343,BLACK),(.107,.327,STEEL),(.099,.321,BLACK)],32)
    for z in (.017,.041,.065,.089,.242,.292):
        g.belt(.158 if z<.1 else .131,z,.009,STEEL,32)
    g.belt(.172,.127,.013,AMBER)
    g.belt(.171,.158,.021,BLUE)
    slots(g,.129,.266,24,.009,.041,STEEL)
    # A compact channel for the focus motor and gold flex.
    g.box((.161,0,.039),(.057,.095,.244),WHITE,.01)
    g.box((.19,0,.052),(.017,.077,.136),COBALT,.004)
    for i in range(3):g.plate((.2,0,.034+i*.024),(.005,.05,.009),CREAM)
    g.box((.158,0,-.201),(.047,.285,.18),GOLD,.008)
    g.box((.182,0,-.207),(.026,.251,.129),FOIL,.005)
    for t in (-1,1):g.plate((.199,t*.077,-.207),(.01,.012,.128),COPPER)
    glass(g,(0,0,.321),Z,.10)
    plugs(g,(.174,0,-.37),.138)
    return g.build()

def compact():
    g=Body('O1')
    mount(g,.235,.74)
    g.section('Service cartridge')
    g.spin(O,[(0,-.358),(.127,-.358,DARK),(.144,-.334,SILVER),
         (.144,-.312,STEEL),(.168,-.312,BLUE),(.168,-.254,COBALT),
         (.174,-.234,AMBER),(.177,-.219,WHITE),(.177,.116,CREAM),
         (.189,.135,STEEL),(.189,.173,DARK),(.181,.184,BLUE),(.185,.222,BLUE),
         (.199,.242,SILVER),(.20,.33,DARK),(.198,.351,STEEL),(.192,.357,WHITE),
         (.178,.357,BLACK),(.168,.28,BLACK),(.144,.219,'17233D20')],36)
    g.belt(.181,-.126,.013,SILVER,36)
    g.belt(.181,.064,.012,SILVER,36)
    g.belt(.19,.206,.009,AMBER,36)
    g.belt(.202,.265,.008,AMBER,36)
    slots(g,.19,.151,32,.008,.032,SILVER)
    for z in (.245,.267,.288,.311):
        g.belt(.164+(z-.245)*.17,z,.004,BLACK,36)
    for j in range(4):
        a=(j-1.5)*.81
        g.plate(rad(a)*.177+Z*(-.03),(.005,.018,.174),BLUE,Matrix.Rotation(a,3,'Z'))
    g.box((.174,0,-.046),(.054,.14,.302),COBALT,.009)
    g.box((.202,0,-.046),(.014,.108,.223),DARK,.003)
    for j in range(-4,5):g.plate((.214,0,-.046+j*.023),(.012,.11,.008),SILVER)
    g.section('Guide finder')
    g.tube((0,.19,-.165),(0,.19,.126),.034,STEEL,18)
    g.tube((0,.19,.126),(0,.19,.184),.041,DARK,18)
    g.tube((0,.19,.184),(0,.19,.186),.031,CYAN,16)
    glass(g,(0,0,.219),Z,.144)
    plugs(g,(.169,0,-.276),.122)
    return g.build()

def reflector():
    g=Body('O4')
    mount(g,.42,1.56)
    g.section('Focal package')
    g.spin(O,[(0,-.766),(.226,-.766,DARK),(.243,-.734,STEEL),(.248,-.63,BLUE),
        (.332,-.608,GOLD),(.347,-.59,SILVER),(.347,-.386,WHITE),
        (.369,-.363,COBALT),(.369,-.314,BLUE),(.348,-.303,AMBER),
        (.343,-.257,STEEL),(.328,-.248,BLACK),(.291,-.248,SILVER),(.285,-.294,DARK)],32)
    g.belt(.352,-.505,.025,AMBER)
    slots(g,.249,-.691,20,.027,.071,SILVER)
    for i in range(-2,3):
        a=i*pi/4
        rot=Matrix.Rotation(a,3,'Z')
        g.box(rad(a)*.35-Z*.44,(.014,.175,.064),DARK,.005,rot)
        for t in range(-3,4):
            g.plate(rad(a)*.361+V((-sin(a),cos(a),0))*t*.021-Z*.44,(.012,.013,.055),SILVER,rot)
    plugs(g,(.347,0,-.547),.167)
    g.section('Segmented primary')
    g.tube((0,0,-.30),(0,0,-.28),.291,BLACK,36)
    # Offsets on a triangular lattice. The central aperture feeds the folded path.
    s=.057
    for i in range(-2,3):
        for j in range(-2,3):
            if abs(i+j)>2 or (i==0 and j==0):continue
            u=V((1.5*s*i,math.sqrt(3)*s*(j+i*.5),0))*1.026
            u.z=-.279+.24*u.length_squared
            color=[GOLD,'ECA740CC',FOIL,'FFBB5578'][(i*3+j)%4]
            g.spin(u,[(s,-.009),(s,.001,COPPER),(s*.96,.004,AMBER),
                      (0,.004,color)],6,smooth=False)
    g.spin(O,[(.05,-.28),(.032,-.10,DARK),(.029,-.10,STEEL),
        (.028,-.22,BLACK),(0,-.22,INDIGO)],18)
    g.section('Open graphite truss')
    for j in range(8):
        a=j*tau/8
        u=rad(a)
        v=rad(a+tau/8)
        g.tube(u*.326-Z*.265,u*.315+Z*.483,.0125,STEEL,8,False)
        g.tube(u*.326-Z*.235,v*.315+Z*.425,.009,DARK,8,False)
        for z,r in ((-.254,.326),(.434,.315)):
            g.tube(u*r+Z*(z-.017),u*r+Z*(z+.028),.022,GOLD,8)
    for i in (-1,1):
        a=pi*.50*i
        rot=Matrix.Rotation(a,3,'Z')
        g.box(rad(a)*.345+Z*.096,(.042,.095,.749),WHITE,.01,rot)
        g.plate(rad(a)*.367+Z*.099,(.006,.052,.728),BLUE,rot)
        g.plate(rad(a)*.37+Z*.332,(.009,.042,.063),AMBER,rot)
    g.section('Secondary and stray light shield')
    g.spin(O,[(.292,.447),(.326,.447,SILVER),(.356,.475,BLUE),
        (.354,.497,DARK),(.366,.535,CREAM),(.369,.712,WHITE),
        (.371,.735,AMBER),(.358,.761,SILVER),(.332,.761,DARK),
        (.316,.723,BLACK),(.292,.447,BLACK)],36)
    g.belt(.371,.698,.016,BLUE,36)
    slots(g,.372,.61,18,.022,.104,STEEL)
    g.tube((0,0,.487),(0,0,.581),.067,BLACK,24)
    g.tube((0,0,.571),(0,0,.589),.061,SILVER,24)
    g.tube((0,0,.589),(0,0,.602),.048,BLUE,24)
    for j in range(3):
        a=j*tau/3+pi*.5
        g.plate(rad(a)*.19+Z*.534,(.258,.009,.041),DARK,Matrix.Rotation(a,3,'Z'))
        g.plate(rad(a)*.19+Z*.554,(.258,.01,.003),GOLD,Matrix.Rotation(a,3,'Z'))
    return g.build()

parts=[wide(),camera(),compact(),reflector()]
for i,o in enumerate(parts):
    o.location.x=(-1.5,-.65,.32,1.49)[i]
save_workbench(parts,'Optical bench','Aurelis-OpticalBench.blend',4.8)
