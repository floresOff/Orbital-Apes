"""Run with Python 3 on the archived Windows traces. No input injection."""
from pathlib import Path
from math import isfinite

folder = Path(__file__).parent


def read(name):
    lines = (folder / (name + ".tsv")).read_text(encoding="utf-8-sig").splitlines()
    fields = lines[0].split("\t")[:10]
    rows = [dict(zip(fields, line.split("\t"))) for line in lines[1:]]
    assert rows and all(isfinite(float(r["range_m"])) and float(r["range_m"]) > 0 for r in rows)
    assert all(float(a["real_s"]) < float(b["real_s"]) for a, b in zip(rows, rows[1:]))
    return rows


def route(rows, stops):
    events = iter(rows)
    for target in stops.split():
        assert any(r["focus"] == target == r["selected"] and r["flying"] == "False"
                   for r in events), target
    print("PASS", stops)


actions = read("ActionsR3")
for name in ["elyria", "selena"]:
    sequence = iter(actions)
    for reference in ["elyria", "aurelis"]:
        assert any(r["selected"] == name and r["reference"] == reference for r in sequence)
    print("PASS preserved", name)
assert any(r["flying"] == "True" and r["focus"] == "selena" for r in actions)
assert any(r["focus"] == "selena" and r["wheel"] == "-1" and r["flying"] == "False"
           for r in actions if float(r["real_s"]) < 24)
route(actions, "elyria phobris selena rubis titanor nox elyria")
turn = [float(r["yaw"]) for r in actions if float(r["real_s"]) < 12.5]
arc = sum((b - a + 180) % 360 - 180 for a, b in zip(turn, turn[1:]))
assert abs(arc - 360) < 0.1, arc
print("PASS yaw", arc)
direct = read("DirectR3")
route(direct, "elyria rubis titanor nox elyria")
assert any(r["wheel"] == "1" and r["selected"] == "elyria" and r["focus"] == "selena"
           for r in direct)
print("PASS cursor retarget")
film = read("FilmR3")
route(film, "elyria selena rubis titanor elyria")
assert float(film[-1]["real_s"]) - float(film[0]["real_s"]) > 60
