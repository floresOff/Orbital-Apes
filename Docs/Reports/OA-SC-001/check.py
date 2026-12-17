"""Cross-check exported Player observations. Python 3.10+, standard library."""
import csv
import math
from pathlib import Path

DATA = Path(__file__).with_name("Data")


def samples(name):
    with (DATA / (name + ".tsv")).open(encoding="utf-8-sig", newline="") as src:
        table = csv.reader(src, delimiter="\t")
        keys = next(table)
        assert keys[5] == "Высота, м"
        return list(table)


def profile(rows):
    by_layer = {}
    for r in rows:
        height = float(r[5])
        by_layer.setdefault(math.floor(height / 1000), (height, float(r[9])))
    return sorted(by_layer.values())


def predict(a, b, height):
    fraction = (height - a[0]) / (b[0] - a[0])
    return a[1] ** (1 - fraction) * b[1] ** fraction


def worst(errors):
    error, height = max(errors)
    return f"{100 * error:.2f} % at {height / 1000:.3f} km"


density = samples("M3")
# The second expedition analysed M3 in a single series, in acquisition order.
# The earlier returned material had no trained atmospheric model.
train_id = max({r[0] for r in density}, key=lambda k: sum(r[0] == k for r in density))
layers = profile(r for r in density if r[0] == train_id)
assert len(layers) >= 5
for segmented in [False, True]:
    errors = []
    for i in range(1, len(layers) - 1, 2):
        a, b = (layers[i - 1], layers[i + 1]) if segmented else (layers[0], layers[-1])
        height, actual = layers[i]
        errors.append((abs(predict(a, b, height) / actual - 1), height))
    print("Segmented" if segmented else "Single exponential", len(errors), worst(errors))
    assert (max(errors)[0] <= 0.2) == segmented

known = {r[0] for r in density}
checks = profile(r for r in samples("Control") if r[0] not in known
                 and layers[0][0] < float(r[5]) < layers[-1][0])
knots = layers[::2]
if knots[-1] != layers[-1]:
    knots.append(layers[-1])
errors = []
for height, actual in checks:
    a, b = next((a, b) for a, b in zip(knots, knots[1:]) if a[0] <= height <= b[0])
    errors.append((abs(predict(a, b, height) / actual - 1), height))
print("Independent series", len(checks), worst(errors))
assert len(checks) >= 3 and max(errors)[0] <= 0.2

# Match the same vehicle and timestamp, never two curves by row number.
def channel(name):
    return {(r[0], float(r[1])): r for r in samples(name)}


pressure, heat = channel("D3"), channel("T1")
pairs = {k for k in pressure.keys() & heat.keys()
         if abs(float(pressure[k][5]) - float(heat[k][5])) <= 1
         and all(abs(float(pressure[k][i]) - float(heat[k][i])) <= 1e-5 for i in [3, 4])}
assert len({k[0] for k in pairs}) == 1
q_time = max(pairs, key=lambda k: float(pressure[k][9]))[1]
flux_time = max(pairs, key=lambda k: float(heat[k][11]))[1]
skin_time = max(pairs, key=lambda k: float(heat[k][9]))[1]
print("D3/T1 pairs", len(pairs), "flux-q", flux_time - q_time, "skin-flux", skin_time - flux_time)
assert len(pairs) >= 4 and flux_time != q_time and skin_time > flux_time

radii = [float(r[12]) * math.sin(math.radians(float(r[9])) / 2)
         for r in samples("O1") if r[8] == "Селена"]
assert len(radii) >= 3 and all(abs(x - 215000) < 1 for x in radii)
print("Selena radius", round(sum(radii) / len(radii)), "m")
magnetic = samples("B0")
for r in magnetic:
    assert math.isclose(math.hypot(*(float(r[i]) for i in [10, 12, 13])), float(r[9]), abs_tol=1e-6)
# TSV lacks velocity. This is coverage after two necessary cuts only.
# The in-game eligibility check also requires both apsides.
orbital = [r for r in magnetic if float(r[11]) >= 75 and float(r[5]) > 90000]
sectors = {math.floor((float(r[4]) + 195) / 30) % 12 for r in orbital}
print("B0 vectors", len(magnetic), "longitude sectors (necessary conditions only)", len(sectors))
assert len(sectors) == 12
