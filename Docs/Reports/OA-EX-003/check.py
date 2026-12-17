"""Cross-check the exported OA-EX-003 Windows Player observations, Python 3.9+."""

import csv
from math import hypot, isclose, sqrt
from pathlib import Path

DATA = Path(__file__).parent / "Data"
R_GAS = 8.31446261815324 / 0.02896  # AtmosphereProfile, J/(kg K)
MU = 1.3536e13  # Compact Aurelis, m^3/s^2
RADIUS = 1_200_000
instruments = {}


def check(condition, message):
    if not condition:
        raise ValueError(message)


def same(measured, expected, what):
    check(isclose(measured, expected, rel_tol=1e-9, abs_tol=1e-8),
          f"{what}: {measured} vs {expected}")


for file in sorted(DATA.glob("*.tsv")):
    with file.open(encoding="utf-8-sig", newline="") as stream:
        header, *rows = csv.reader(stream, delimiter="\t")
    instruments[file.stem] = rows
    for row in rows:
        check(len(row) == len(header) and row[7] == file.stem, file)
        check(row[-1] and row[-3] in ("Радио", "Возврат"), "Missing delivery or analysis")
        check(abs(float(row[3])) <= 90 and abs(float(row[4])) <= 180, "Coordinates")
    print(f"{file.stem}  n={len(rows):3d}  science={sum(int(r[-2]) for r in rows):3d}")

orbital = [r for key, rows in instruments.items() if key != "K1" for r in rows]
check(len(orbital) == 420 and len({r[0] for r in orbital}) == 1, "Orbit total")
check(sum(int(r[-2]) for r in orbital) == 576, "Science credit")
for r in instruments["G1"]:
    g, radius, escape = map(float, r[9:12])
    same(radius, RADIUS + float(r[5]), "G1 radius")
    same(g, MU / radius**2, "G1 acceleration")
    same(escape, sqrt(2 * MU / radius), "G1 escape speed")

density = {}
for r in instruments["M3"]:
    rho, p, temp = map(float, r[9:12])
    same(rho, p / (temp * R_GAS), "M3 ideal gas")
    density[r[1]] = rho
for r in instruments["M2"]:
    temp, sound, celsius = map(float, r[9:12])
    same(sound, sqrt(1.4 * temp * R_GAS), "M2 speed of sound")
    same(celsius, temp - 273.15, "M2 Celsius")
for r in instruments["M4"]:
    speed, east, north = map(float, r[9:12])
    same(speed, hypot(east, north), "M4 wind")
common = 0
for r in instruments["D3"]:
    if r[1] in density:
        same(float(r[9]), 0.5 * density[r[1]] * float(r[10])**2, "D3 and M3")
        common += 1
check(common > 0, "No simultaneous air and impact readings")
for r in instruments["H2"]:
    same(float(r[9]), max(0, float(r[5]) - float(r[10])), "H2 clearance")
for r in instruments["L1"]:
    direct, free, visible = map(float, r[9:12])
    same(direct, free * visible / 100, "L1 irradiance")
check(any(r[9] == "" and float(r[12]) == 1e-6 for r in instruments["V1"]), "V1 limit")
samples = instruments["K1"]
check(len(samples) == 2 and len({r[0] for r in samples}) == 2, "Two separate returns")
check(sum(bool(r[13]) for r in samples) == 1, "One depth measurement")
check(all(r[-3] == "Возврат" for r in samples), "Intact return")
with (DATA / "orbit.csv").open(newline="", encoding="utf-8") as stream:
    track = list(csv.DictReader(stream))
check(int(track[-1]["transmitted"]) == len(orbital), "Radio total")
check(any(r["link"] == "Occulted" for r in track), "Radio visibility")
dark = [r for r in track if float(r["flux_W_m2"]) < 1e-6]
check(dark and all(float(r["generation_W"]) < 1e-6 for r in dark), "Shadow generation")
check(any(float(r["generation_W"]) > 0 and float(r["elapsed_s"]) > float(dark[-1]["elapsed_s"])
          for r in track), "Recovery after shadow")
t1 = instruments["T1"]
hull = max(t1, key=lambda r: float(r[9]))
heating = max(t1, key=lambda r: float(r[11]))
moons = {r[8]: float(r[9]) for r in instruments["O1"]}
print(f"D3 / M3 simultaneous pairs = {common}")
print(f"T1 peak separation = {float(hull[1]) - float(heating[1])} s")
print(f"O1 diameter ratio = {moons['Селена'] / moons['Фобрис']:.4f}")
print("OK")
