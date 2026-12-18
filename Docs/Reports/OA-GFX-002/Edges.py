"""Sample the unscaled raw 1920 × 1080 frames. Run at project root, e.g.
python Edges.py SkyOld SkyE
Frames are named Build/SCUI/Focus{version}{pose}.png.
The GitHub previews are JPEG and do not have identical pixel statistics.
"""
from pathlib import Path
import csv
import sys
import numpy as np
from PIL import Image

# Disjoint patches on land only, selected from the original screenshots.
# At High compare the last shadow with two patches of open ground.
AREAS = {
    'West':  ([(1251,738,1301,841)], [(1320,738,1370,841)]),
    'High':  ([(1160,597,1210,706)], [(1080,597,1130,706), (1240,597,1290,706)]),
    # At Spire compare the high crowns with the visible stand near the launch bridge.
    'Spire': ([(1055,355,1240,425)], [(1169,528,1305,591)]),
    'Drift': ([(1040,265,1210,295)], [(1040,318,1210,348)]),
}


def sample(luminance, boxes):
    values = []
    contrast = []
    for left, top, right, bottom in boxes:
        plane = luminance[top:bottom,left:right]
        values.append(plane.ravel())
        contrast.extend(np.abs(np.diff(plane, axis=i)).ravel() for i in [0,1])
    return np.mean(np.concatenate(values)), np.mean(np.concatenate(contrast))


if __name__ == '__main__':
    writer = csv.writer(sys.stdout, lineterminator='\n')
    writer.writerow(['pose','version','Y1','Y2','abs_gap','edges1','edges2','edges_abs_gap'])
    for pose, (a,b) in AREAS.items():
        for version in sys.argv[1:]:
            path = Path('Build/SCUI') / f'Focus{version}{pose}.png'
            with Image.open(path) as im:
                assert im.size == (1920,1080)
                r,g,b_channel = np.moveaxis(np.asarray(im,dtype='float32')[:,:,:3],-1,0)
                y = .2126*r + .7152*g + .0722*b_channel
            y1,e1 = sample(y,a)
            y2,e2 = sample(y,b)
            scores = [y1,y2,abs(y1-y2),e1,e2,abs(e1-e2)]
            writer.writerow([pose,version,*(f'{v:.2f}' for v in scores)])
