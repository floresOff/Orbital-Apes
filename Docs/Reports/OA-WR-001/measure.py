"""Run from the checkout after the Player passes described in README."""
import csv
from pathlib import Path
import numpy as np
from PIL import Image

out=Path(__file__).parent
build=Path("Build")

def roi(name,d):
    with Image.open(build/"WRColor"/f"{name}{d}.jpg") as im:
        w,h=im.size
        r=min(55,max(9,round(4800/d)))
        a=np.array(im.crop((w//2-r,h//2-r,w//2+r,h//2+r)),float)/255
    mx=a.max(-1)
    return np.r_[100*(a@[.2126,.7152,.0722]).mean(),
                 100*((mx-a.min(-1))/np.maximum(mx,1/255)).mean(),255*a.mean((0,1))]

def colors():
    with (out/"Color.csv").open("w",newline="") as stream:
        writer=csv.writer(stream,lineterminator="\n")
        writer.writerow("m,lod,oldY,newY,oldS,newS,dR,dG,dB,deltaRGB,weatherY,directY,shadowY".split(","))
        for d in (10,50,100,250,500,1000,2000,5000,10000,20000):
            old,new,air,light,shade=[roi(n,d) for n in ("Old","New","Vacuum","Diffuse","Clear")]
            delta=new[2:]-old[2:]
            lod=0 if d<60 else 1 if d<210 else 2 if d<=2000 else "site"
            writer.writerow([d,lod,*np.round([old[0],new[0],old[1],new[1],*delta,np.linalg.norm(delta),
                new[0]-air[0],new[0]-light[0],shade[0]-new[0]],3)])

def frames():
    with (out/"Performance.csv").open("w",newline="") as stream:
        writer=csv.writer(stream,lineterminator="\n")
        writer.writerow("tier,site,cut,n,fps,p50,p95,p99,max,cpu50,gpu50,gpuValid,prepUs50,select50,gen50,visible50,pendingMax,gc50,gc95,usedMiB,driverMiB".split(","))
        for tier,path in enumerate(("WRB2P","WRB2H","WRB2U")):
            table=np.genfromtxt(out/f"{path[-1]}-frames.csv",delimiter=",",names=True,dtype=None,encoding="utf-8")
            for site in ("Meadow","Tropics","Alpine","Summit"):
                for cut in range(5):
                    a=table[(table["site"]==site)&(table["cut"]==cut)]
                    if not len(a): continue
                    assert len(a)==180 and np.isfinite(a["ms"]).all() and (a["tier"]==tier).all()
                    t=a["ms"]
                    writer.writerow([tier,site,cut,len(t),*np.round([1000/t.mean(),*np.percentile(t,[50,95,99]),max(t),
                        np.median(a["cpu"]),np.median(a["gpu"][a["gpu"]>0]) if np.any(a["gpu"]>0) else -1,
                        (a["gpu"]>0).sum(),*(np.median(a[k]) for k in ("prepUs","select","gen","visible")),
                        max(a["pending"]),*np.percentile(a["gc"],[50,95]),max(a["used"])/2**20,max(a["driver"])/2**20],3)])

if __name__=="__main__":
    colors()
    frames()
