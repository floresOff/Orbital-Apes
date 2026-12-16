import csv
from collections import defaultdict
from statistics import median, mean, quantiles
from pathlib import Path
import sys

writer = csv.writer(sys.stdout, lineterminator="\n")
writer.writerow("file world n fps p50 p95 p99 max cpu50 gpu50 n_gpu gc50 usedMiB".split())
for filename in sys.argv[1:]:
    groups=defaultdict(list)
    with open(filename,encoding="utf-8-sig") as src:
        for row in csv.DictReader(src):
            groups[row["pose"]].append(row)
    assert len(groups)==13
    for name,rows in groups.items():
        def column(k):
            return [float(r[k]) for r in rows]
        ms=column("ms")
        gpu=[x for x in column("gpuMs") if x>0]
        assert len(ms)==150 and min(ms)>0
        q=quantiles(ms,n=100,method="inclusive")
        values=[1000/mean(ms),q[49],q[94],q[98],max(ms),median(column("cpuFrameMs")),
                median(gpu) if gpu else -1,len(gpu),median(column("gcBytes")),max(column("unityBytes"))/2**20]
        writer.writerow([Path(filename).stem,name,len(ms),*(round(v,3) for v in values)])
