"""Cross-check a raw dump of PlanetAtlas.map against the unchanged OA-WD-001 sources."""
from pathlib import Path
import hashlib
import json
import numpy as np
from PIL import Image
from scipy import ndimage

root = Path("Docs/WorldDesign/Elyria")
data = Path("Temp/Atlas005.rgba").read_bytes()
raw = np.frombuffer(data, np.uint8).reshape(2048, 4096, 4)
r, g, b, a = raw.transpose(2, 0, 1)
region = g >> 4
water = np.where(region == 7, 2, region != 0)
heights = (b.astype(float) + a * 256.0) / 4 - 8192
layers = {"A/Land": (water == 1) * 255, "A/Regions": region % 7, "A/WaterClass": water,
          "B/Relief": r & 15, "C/Climate": r >> 4, "C/Biomes": g & 15}
results = {}
for path, decoded in layers.items():
    expected = np.asarray(Image.open(root / (path + ".png")))
    results[path] = int(np.count_nonzero(expected != decoded))
if any(results.values()):
    raise ValueError(results)
islands = ndimage.label(region == 5)[1]
if islands != 48 or heights[water == 0].max() >= 0 or heights[water == 1].min() < 0:
    raise ValueError("Invalid archipelago or sea level")
weights = -np.diff(np.cos(np.linspace(0, np.pi, 2049))) * 50 / 4096
height = heights.clip(0)
errors = []
rivers = json.loads((root / "Data/Rivers.geojson").read_text(encoding="utf8"))
for reach in rivers["features"]:
    lon, lat = np.array(reach["geometry"]["coordinates"]).T
    xy = [(90-lat)*2048/180-.5, (180+lon)*4096/360-.5]
    points = ndimage.map_coordinates(height, xy, order=3, prefilter=False)
    errors.extend(abs(points - reach["properties"]["profile_m"]))
print(json.dumps(dict(sha256=hashlib.sha256(data).hexdigest(), mismatchedPixels=results,
                      islands=islands, waterPercent=round(float((water!=1).sum(axis=1) @ weights),7),
                      minBedM=heights.min(), maxControlM=heights.max(),
                      riverNodes=len(errors), riverAbsoluteErrorM=np.percentile(errors,[50,95,100]).tolist()),
                 indent=2))
