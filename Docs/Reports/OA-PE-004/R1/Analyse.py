"""Run from the Unity project root with Python 3.10+. No packages required."""
import csv
import json
import math
import struct
from pathlib import Path

OUT = Path(__file__).parent
BUILD = Path("Build/R1/Reuse")
FRAME = struct.Struct("<13iq13d")
NAMES = ("phase cycle stage active pending staged uploads splits merges cancels level "
         "draws collections gcBytes frame select generate mesh stitch release cancel upload "
         "row create singleUpload commit geometryMiB").split()


def stats(values):
    data = sorted(values)
    def pct(q):
        return data[math.ceil(q*len(data))-1]
    return dict(zip(["mean","p50","p95","p99","max"],
                    [round(x,6) for x in (sum(data)/len(data),pct(.5),pct(.95),pct(.99),data[-1])]))


def report(rows, budgets):
    gen, upload = budgets
    def times(column):
        i = NAMES.index(column)
        return stats(row[i] for row in rows)
    d = {name:times(name) for name in NAMES[10:] + NAMES[3:7]}
    g = [r for r in rows if r[12]]
    stable = [r for r in rows if not r[12]]
    d.update(frames=len(rows),seconds=round(sum(r[14] for r in rows)/1000,3),
             collectionsTotal=sum(r[12] for r in rows),slowFrames=sum(r[14]>1000/60 for r in rows),
             generateOver=sum(r[16]>gen for r in rows),uploadOver=sum(r[21]>upload for r in rows),
             gcFrames=len(g),gcFrameMs=stats(r[14] for r in g) if g else None,
             noGcFrameMs=stats(r[14] for r in stable) if stable else None)
    return d


def analyse(name, path, budgets):
    raw = (path/"frames.bin").read_bytes()
    rows = list(FRAME.iter_unpack(raw))
    result = {}
    for p,label in enumerate(["warm","A","near","B","C","D","return"]):
        segment = [r for r in rows if r[0]==p]
        assert segment, (name,p)
        result[label] = report(segment,budgets)
        for i,k in enumerate(["splits","merges","cancels"],7):
            result[label][k]=segment[-1][i]-sum(x[k] for x in list(result.values())[:-1])
    run=[r for r in rows if r[0]]
    result["all"]=report(run,budgets)
    result["all"].update(zip(["splits","merges","cancels"],rows[-1][7:10]))
    result["all"]["worstFrame"]=dict(zip(NAMES,max(run,key=lambda r:r[14])))
    result["all"]["depthAtShift"]=[[r[10] for r in rows if r[0]==4 and r[2]==i][-1] for i in range(5)]
    result["all"]["bytesPerUpload"]=round(sum(r[13] for r in run)/sum(r[6] for r in run),2)
    result["all"]["uploadsTotal"]=sum(r[6] for r in run)
    for index,key,budget in [(16,"genOverGc",budgets[0]),(21,"uploadOverGc",budgets[1])]:
        result["all"][key]=sum(r[12]>0 and r[index]>budget for r in run)
    if name not in ("Long","Initial"):
        result={"all":result["all"]}
    (OUT/(name+".json")).write_text(json.dumps(result,indent=2)+"\n",encoding="utf-8")
    (OUT/(name+"Memory.csv")).write_text((path/"memory.csv").read_text(),encoding="utf-8")
    with (OUT/(name+"Peaks.csv")).open("w",newline="") as stream:
        writer=csv.writer(stream,lineterminator="\n")
        writer.writerow(["index",*NAMES])
        peaks={i for j in range(14,26) for i in
               sorted(range(len(rows)),key=lambda i:rows[i][j],reverse=True)[:5]}
        peaks.update(i for i,r in enumerate(rows) if r[0] and r[14]>1000/60)
        peaks.update(i-1 for i in list(peaks) if i>0)
        for i in sorted(peaks):
            writer.writerow([i+1,*rows[i]])
    if name=="Long":
        with (OUT/"Cycles.csv").open("w",newline="") as stream:
            writer=csv.writer(stream,lineterminator="\n")
            writer.writerow(["cycle","frames","ms","peakFrameMs","peakLeaves","peakPending","peakStaged",
                             "splitsTotal","mergesTotal","cancelsTotal","gcBytes","collections"])
            blocks=[[] for _ in range(1000)]
            for r in rows:
                if r[0]==1:
                    blocks[r[1]].append(r)
            for i,b in enumerate(blocks):
                assert set(r[2] for r in b)==set(range(6)) and b[-1][3]==6
                writer.writerow([i+1,len(b),round(sum(r[14] for r in b),4),round(max(r[14] for r in b),4),
                                 *(max(r[j] for r in b) for j in (3,4,5)),*b[-1][7:10],
                                 sum(r[13] for r in b),sum(r[12] for r in b)])
    print(name,len(run),result["all"]["frame"],result["all"]["splits"])


def chart():
    data=list(csv.DictReader((OUT/"LongMemory.csv").open()))
    data=[d for d in data if d["point"] in ("warm","far")]
    svg=['<svg xmlns="http://www.w3.org/2000/svg" width="1000" height="660" viewBox="0 0 1000 660">',
         '<rect width="1000" height="660" fill="#101d2b"/>',
         '<g font-family="Segoe UI, sans-serif" fill="#ecf4ff">',
         '<text x="40" y="46" font-size="24">Элирия   /   Память на дальней орбите, МиБ</text>',
         '<text x="40" y="76" font-size="15" fill="#bdd3e8">Balanced  ·  6 активных Mesh после каждого возврата  ·  отдельная шкала для каждого ряда</text>']
    for i,(key,label,color) in enumerate([("usedMono","Mono, занято","#63d9a2"),
                                           ("allocated","Unity, выделено","#74c4ff"),
                                           ("graphics","Графический драйвер","#ffbf6b"),
                                           ("meshBytes","Активные Mesh","#d7acff")]):
        y=105+i*126
        values=[int(r[key])/1048576 for r in data]
        lo,hi=min(values),max(values)
        span=max(hi-lo,.1)
        svg.append(f'<text x="40" y="{y+30}" font-size="16">{label}</text>')
        svg.append(f'<text x="40" y="{y+57}" fill="{color}" font-size="15">{lo:.3f} – {hi:.3f}</text>')
        pts=[]
        for row,v in zip(data,values):
            x=249+int(row["cycle"])*.7
            yy=y+49-(v-(hi+lo)/2)*74/span
            pts.append(f"{x:.1f},{yy:.1f}")
            svg.append(f'<circle cx="{x}" cy="{yy:.1f}" r="3" fill="{color}"/>')
        svg.append(f'<polyline points="{" ".join(pts)}" fill="none" stroke="{color}" stroke-width="2"/>')
        svg.append(f'<path d="M40 {y+106}h915" stroke="#36516b"/>')
    for n in range(0,1001,250):
        svg.append(f'<text x="{249+n*.7}" y="632" text-anchor="middle" font-size="14">{n}</text>')
    svg.append('<text x="40" y="632" font-size="15">Циклы</text></g></svg>')
    (OUT/"Memory.svg").write_text("\n".join(svg)+"\n",encoding="utf-8")



def extract_logs():
    # Keep only shutdown diagnostics and verification markers, never raw logs.
    lines=[]
    for group,folder in [("Original", Path("Build/OA-PE-004")),("Empty",BUILD.parent/"Empty"),
                         ("Fixed",BUILD.parent/"Fixed"),("Initial",BUILD.parent/"Stress"),("Final",BUILD)]:
        for log in sorted(folder.glob("*.log")):
            if group=="Original" and log.stem not in ("Replay","Windowed"):
                continue
            lines.append(f"[{group}/{log.name}]")
            for line in log.read_text(encoding="utf-8",errors="replace").splitlines():
                if line.startswith(("PlayerConnection::Cleanup##utp:","R1 pass=","R1 snapshot ",
                                    "Empty control","Fixed 96 Auto")):
                    lines.append(line)
    (OUT/"Shutdown.txt").write_text("\n".join(lines)+"\n",encoding="utf-8")
    for mode in ("Window","Texture"):
        if (BUILD/(mode+".json")).exists():
            (OUT/(mode+".json")).write_text((BUILD/(mode+".json")).read_text().strip()+"\n",encoding="utf-8")

if __name__=="__main__":
    extract_logs()
    for key,budget in {"Initial":(1.25,1),"Long":(1.25,1),"Low":(.65,.55),"Balanced":(1.25,1),"High":(2,1.5),
                       "Editor":(1.25,1)}.items():
        folder=BUILD/key if key!="Editor" else Path("Temp/OA-PE-004/R1")
        if key=="Initial":
            folder=Path("Build/R1/Stress/Long")
        if (folder/"memory.csv").exists() and "released," in (folder/"memory.csv").read_text():
            analyse(key,folder,budget)
    if (OUT/"LongMemory.csv").exists():
        chart()
