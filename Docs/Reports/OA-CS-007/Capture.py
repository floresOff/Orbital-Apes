from ctypes import windll,WINFUNCTYPE,c_int,c_void_p,byref,c_long,c_uint
from ctypes.wintypes import POINT,RECT
import time,sys,subprocess,pathlib,os,math
from pathlib import Path
u=windll.user32
u.SetProcessDPIAware()
root=Path.cwd()
folder=root/'Build'/sys.argv[1]
folder.mkdir()
os.chdir(folder)
probe=len(sys.argv)>2
exe=root/'Build/Aurelis/OrbitalApes.exe'
ff=next((root/'Build/VideoTools').rglob('ffmpeg*.exe'))
app=subprocess.Popen([exe,'-oaIntegrationFilm','-screen-fullscreen','0','-screen-width','1440','-screen-height','810','-logFile','Player.log'])
hw=None
def wait(t): time.sleep(t)
@WINFUNCTYPE(c_int,c_void_p,c_void_p)
def locate(hwnd,_):
    global hw
    pid=c_uint()
    u.GetWindowThreadProcessId(hwnd,byref(pid))
    if pid.value==app.pid and u.IsWindowVisible(hwnd):
        r=RECT()
        u.GetClientRect(hwnd,byref(r))
        if r.right==1440 and r.bottom==810: hw=hwnd
    return 1
def check():
    if u.GetForegroundWindow()!=hw or app.poll()!=None: raise RuntimeError('Player not active')
video=None
try:
    for _ in range(250):
        if app.poll()!=None:raise RuntimeError('quit')
        u.EnumWindows(locate,0)
        if hw and Path('Ready.txt').exists():break
        wait(.1)
    if not hw or not Path('Ready.txt').exists():raise RuntimeError('no Player')
    u.SetForegroundWindow(hw)
    check()
    xy=POINT(0,0)
    u.ClientToScreen(hw,byref(xy))
    print("Capture origin",xy.x,xy.y,flush=True)
    assert xy.x>=0 and xy.y>=0
    video=subprocess.Popen([str(ff),'-loglevel','warning','-f','gdigrab','-framerate','30','-draw_mouse','0','-offset_x',str(xy.x),'-offset_y',str(xy.y),'-video_size','1440x810','-i','desktop','-vf','format=yuv420p','-r','30','-c:v','libx264','-preset','veryfast','-crf','17','-movflags','+faststart','Player.mp4'],stdin=subprocess.PIPE,stderr=open('encoder.log','wb'))
    start=time.monotonic()
    while not Path('Done.txt').exists():
        check()
        if time.monotonic()-start>245:raise RuntimeError('timeout')
        for x in (4,720,1435):
            for y in (4,405,805):
                if u.WindowFromPoint(POINT(xy.x+x,xy.y+y))!=hw:raise RuntimeError('client obscured')
        wait(.08)
finally:
    if video and video.poll()==None:
        video.communicate(b'q',timeout=15)
    if hw and app.poll()==None and not Path('Done.txt').exists(): u.PostMessageW(hw,16,0,0)
print('captured',Path('Player.mp4').stat().st_size)
