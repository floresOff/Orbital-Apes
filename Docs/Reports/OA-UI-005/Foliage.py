from PIL import Image
import numpy as np
from pathlib import Path
import sys
import csv

PATCHES = {
    # Right of science dome, foreground beyond hangar, forest at foot of bridge.
    "Park": (1160, 337, 1890, 928),
    "Inlet": (1360, 774, 1880, 928),
    "Drive": (28, 651, 540, 928),
}
writer = csv.writer(sys.stdout, lineterminator="\n")
writer.writerow(("pose", "version", "Y50", "Y95", "Y99", "adjacent_mean", "adjacent_P95", "above_125_pct", "green_bias_p95"))
versions = sys.argv[1:] or ["Pine", "Shade"]
if not set(versions).issubset({"Pine", "Shade"}):
    raise SystemExit("Available passes: Pine, Shade")
png = Path("Build/SCUI")
use_png = all((png / f"Focus{version}{pose}.png").exists() for version in versions for pose in PATCHES)
for pose, (x, y, right, bottom) in PATCHES.items():
    for version in versions:
        file = (png / f"Focus{version}{pose}.png" if use_png else
                Path(__file__).parent / f"{version}{pose}.jpg")
        with Image.open(file) as img:
            assert img.size == (1920, 1080)
            rgb = np.asarray(img)[y:bottom, x:right, :3].astype(np.float32)
        r, g, b = np.moveaxis(rgb, -1, 0)
        bright = r*.2126 + g*.7152 + b*.0722
        contrast = np.abs(np.concatenate([np.diff(bright, axis=axis).ravel() for axis in (0, 1)]))
        scores = [*np.percentile(bright, [50, 95, 99]), np.mean(contrast),
                  np.percentile(contrast, 95), 100*np.mean(bright > 125),
                  np.percentile(g - (r+b)*.5, 95)]
        writer.writerow((pose, version, *(f"{value:.2f}" for value in scores)))
