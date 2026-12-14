"""Run from repository root with Python 3. No dependencies."""
import csv, json, statistics, gzip, math, sys
from pathlib import Path
out=Path(__file__).parent
build=Path("Build")
def read(folder):
    file=build/folder/"Timing.csv"
    rows={}
    with file.open() as stream:
        for r in csv.DictReader(stream):
            rows.setdefault(r.pop("pose"),[]).append({k:float(v) for k,v in r.items()})
    return rows
def pct(a,q):
    return sorted(a)[math.ceil(len(a)*q)-1] if a else 0
def stats(rows):
    return "/".join(f"{pct(rows,n):.2f}" for n in (.50,.95,.99,1))
def write(path,lines):
    (out/path).write_text("\n".join(lines)+"\n",encoding="utf-8",newline="\n")
def table(data):
    return "|".join(str(x) for x in ["",*data,""])
def timing(folder):
    current=read(folder)
    txt=["# Windows x64 · 1920 × 1080 · D3D12","",
        "Время в мс. В каждой группе P50 / P95 / P99 / max по ближайшему рангу. FPS вычислен как 1000 / среднее время кадра. FrameTimingManager может вернуть ноль или задержанный результат. CPU/GPU считаются только по положительным отсчётам. Отдельно указано их число.","",
        "| Режим | N | FPS | Кадр | CPU | GPU | N CPU/GPU |",
        "|---|---:|---:|---|---|---|---|"]
    mem=["","Пики в МиБ. Total — Profiler.GetTotalAllocatedMemoryLong, Mono — занятая управляемая память, Gfx — Gfx Used Memory. Эти счётчики пересекаются. RT здесь учитывает шесть буферов погоды. Размер всех живых RT по данным Unity приведён в [Resources.csv](Resources.csv). GC B — средние байты GC Allocated In Frame, GC — разность CollectionCount(0).","","| Режим | Total | Mono | Gfx | RT | GC B | GC | Max чанков | Сдвиги | Near/Far |","|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|"]
    for stage,rows in current.items():
        def seq(k): return [r[k] for r in rows]
        ms=seq("frameMs")
        cpu=[v for v in seq("cpuMs") if v>0]
        gpu=[v for v in seq("gpuMs") if v>0]
        txt.append(table([stage,len(ms),round(1000/statistics.mean(ms)),stats(ms),stats(cpu),stats(gpu),f"{len(cpu)}/{len(gpu)}"]))
        mem.append(table([stage,*[f"{max(seq(k))/1048576:.2f}" for k in ("totalBytes","managedBytes","gfxBytes","weatherRTBytes")],
            round(statistics.mean(seq("gcBytes"))),int(rows[-1]["collections"]-rows[0]["collections"]),int(max(seq("chunks"))),int(sum(seq("shifts"))),int(sum(seq("switch")))]))
    write("Timing.md",txt+mem)
    root=build/folder
    (out/"Timing.csv.gz").write_bytes(gzip.compress((root/"Timing.csv").read_bytes(),mtime=0))
    write("Resources.csv",(root/"Resources.csv").read_text().splitlines())
    write("Reload.csv",(root/"Reload.csv").read_text().splitlines())
    lines=(root/"Player.log").read_text(errors="replace").splitlines()
    write("Run.txt",[line for line in lines if line.startswith(("Integration ","ReloadMs ","    Renderer:","    Driver:","    Version:"))])
    print(*[s for s in txt+mem if s.startswith(("|Stress","|Terrain","|Switch","|Planets","|Map","|Ring","|Transit"))],sep="\n")
    with (root/"Reload.csv").open() as f:
        frames=list(csv.DictReader(f))
        if frames and "cpuMs" in frames[0]:
            def values(k):
                return [float(r[k]) for r in frames if float(r[k])>0]
            section=["","## Смена сцены","",
                "Строка Reload выше показывает по кадру после 90 кадров стабилизации. Ниже загрузка и десять следующих кадров на каждую из 12 смен сцены. [Исходные значения](Reload.csv).",
                "",txt[4],txt[5],table(["Load",len(frames),round(1000/statistics.mean(values('ms'))),*[stats(values(k)) for k in ("ms","cpuMs","gpuMs")],f"{len(values('cpuMs'))}/{len(values('gpuMs'))}"])]
            print(section[-1])
            write("Timing.md",txt+mem+section)
            if (build/"Opt07/Reload.csv").exists() and folder=="Release07":
                write("PriorReload.csv",(build/"Opt07/Reload.csv").read_text().splitlines())
    if folder=="Release07" and (build/"Final07/Timing.csv").exists():
        baseline=read("Final07")["Planets"]
        write("Cold.csv",["frame,originalMs,originalLutMs,optimizedMs,optimizedLutMs"]+[f"{i},{r['frameMs']},{r['lutMs']},{s['frameMs']},{s['lutMs']}" for i,(r,s) in enumerate(zip(baseline,current["Planets"]))])
    print("cold",[(i,r["lutMs"]) for i,r in enumerate(current["Planets"]) if r["lutMs"]>0][:10])
    print("terrain maxima",max(r["splits"] for r in current["Terrain"]),max(r["merges"] for r in current["Terrain"]))
    if (build/"Bench07/Timing.csv").exists() and folder!="Bench07":
        prior=read("Bench07")
        write("Before.csv",["mode,n,ms_mean,ms_p95,gc_bytes_per_frame,collections"]+[f"{s},{len(a)},{statistics.mean(r['frameMs'] for r in a):.4f},{pct([r['frameMs'] for r in a],.95)},{statistics.mean(r['gcBytes'] for r in a):.2f},{int(a[-1]['collections']-a[0]['collections'])}" for s,a in prior.items() if s in ("Stress","Switch","Terrain")])
def controls(folder):
    logs=sorted((build/"Integration7").glob("*/Player.log"))+[build/folder/"Player.log"]
    result=["run,allocatedMemory,Manager,GfxDevice,infoQueue,upload32,controlStages"]
    raw=[]
    for f in logs:
        name=f.parent.name
        lines=f.read_text(errors="replace").splitlines()
        event=next((x for x in lines if '"type":"MemoryLeaks"' in x),None)
        if any("Exception:" in x or x.startswith("Error") for x in lines):
            print("invalid control",name)
            continue
        if not event: raise ValueError(f)
        rec=json.loads(event.split("##utp:")[-1])
        labels={k:v for m in rec["memoryLabels"] for k,v in m.items()}
        selected=[x.strip() for x in lines if "info queue" in x or "upload buffer" in x or x.startswith(("Control ","    Version:","Empty control"))]
        raw.extend([name,*selected,event,""])
        result.append(",".join(map(str,[name,rec["allocatedMemory"],labels.get("Manager",0),labels.get("GfxDevice",0),sum("info queue" in x for x in selected),sum("33554432" in x for x in selected),sum(x.startswith("Control ") for x in selected)])))
    write("Memory.csv",result)
    write("Shutdown.txt",raw[:-1])
    print(*result,sep="\n")
if __name__=="__main__":
    timing(sys.argv[1])
    controls(sys.argv[1])
