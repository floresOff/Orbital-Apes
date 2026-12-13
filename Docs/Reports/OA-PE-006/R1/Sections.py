"""Plot measured heights above the shared canonical spline. Run next to Sections.csv."""
import csv
from pathlib import Path
from math import ceil

base=Path(__file__).parent
names=["Равнина Аравеи","Холмы Аравеи","Элун","Долина Эйры","Пустыня Тариса","Плато Урай","Каньон Анара","Горы Велории","Ледниковая долина Велории","Щит Нивара","Вулканический остров","Побережье Венца"]
with (base/"Sections.csv").open(encoding="utf-8-sig") as file:
    data=list(csv.reader(file))[1:]
svg=['<svg xmlns="http://www.w3.org/2000/svg" width="1180" height="1288" viewBox="0 0 1180 1288">',
     '<rect width="100%" height="100%" fill="#101d2a"/>',
     '<g font-family="Segoe UI, sans-serif" fill="#f3f5f7">',
     '<text x="32" y="46" font-size="26" font-weight="bold">Элирия   /   Отклонение от канонической поверхности, м</text>',
     '<text x="32" y="82" font-size="17" fill="#fbb56b">До R1</text><text x="112" y="82" font-size="17" fill="#68e8d0">После R1</text>',
     '<text x="254" y="82" font-size="16" fill="#bacbda">Запад → восток · 24 км · шаг 100 м · вертикальная шкала своя у каждой пары</text>']
for i,name in enumerate(names):
    rows=[[float(a) for a in row] for row in data if int(row[0])==i]
    assert len(rows)==241
    x,y=32+(i%2)*578,120+i//2*193
    span=ceil(max(abs(z-r[2]) for r in rows for z in r[3:]))
    svg.append(f'<text x="{x}" y="{y}" font-size="18" font-weight="bold">{name}</text>')
    svg.append(f'<text x="{x+529}" y="{y}" font-size="16" text-anchor="end" fill="#bacbda">±{span} м</text>')
    svg.append(f'<rect x="{x}" y="{y+14}" width="530" height="140" rx="6" fill="#192d3e"/>')
    svg.append(f'<path d="M{x} {y+84}h530 M{x+265} {y+14}v140" stroke="#71899d" stroke-dasharray="4 4"/>')
    for j,col in [(3,"#fbb56b"),(4,"#68e8d0")]:
        coords=" ".join(f"{x+530*k/240:.1f},{y+84-67*(r[j]-r[2])/span:.1f}" for k,r in enumerate(rows))
        svg.append(f'<polyline points="{coords}" stroke="{col}" stroke-width="2.1" fill="none" stroke-linejoin="round"/>')
svg.append("</g></svg>")
(base/"Sections.svg").write_text("\n".join(svg),encoding="utf-8")
