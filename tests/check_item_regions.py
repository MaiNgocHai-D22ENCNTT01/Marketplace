"""Run with the AI environment and Node. Regression check on synthetic two-item layouts."""
import json
import subprocess
import sys
from pathlib import Path
import numpy as np
from PIL import Image

root = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(root / 'Marketplace.AIService'))
from inference import predict, prepare

gallery = sorted((root/'Marketplace.WebAPI/wwwroot/images/real').glob('*.jpg'))
def product_id(path):
    return int(path.stem.split('-')[1])

def get_tensor(path):
    with Image.open(path) as image:
        return prepare(image.convert('RGB'))

vectors = []
for i in range(0, len(gallery), 16):
    vectors.extend(v for v, _, _ in predict([get_tensor(p) for p in gallery[i:i+16]]))
vectors = np.stack(vectors)
js = """const regions = require('./Marketplace.WebClient/wwwroot/js/item-regions.js');
const pixels = require('fs').readFileSync(0);
console.log(JSON.stringify(regions.separate(pixels, Number(process.argv[1]), Number(process.argv[2]))));"""
samples = [(8,158),(140,125),(51,174),(16,101),(52,104),(95,162),(184,186)]
found = 0
for a,b in samples:
    tiles = []
    for pid in [a,b]:
        with Image.open(next(p for p in gallery if product_id(p) == pid)) as image:
            tiles.append(np.asarray(image.convert('RGBA').resize((320,320))))
    for axis in (1,0):
        pair = np.concatenate(tiles, axis=axis)
        h,w = pair.shape[:2]
        regions = json.loads(subprocess.check_output(['node','-e',js,str(w),str(h)],cwd=root,input=pair.tobytes()))
        hits = []
        for x,y,bw,bh in regions:
            roi = Image.fromarray(pair[y:y+bh,x:x+bw,:3])
            roi.thumbnail((320,320))
            tile = Image.new('RGB',(320,320),'white')
            tile.paste(roi,((320-roi.width)//2,(320-roi.height)//2))
            scores = vectors @ predict([prepare(tile)])[0][0]
            hits.append(product_id(gallery[scores.argmax()]) if scores.max() > .50 else None)
        print(a,b,axis,hits)
        found += hits == [a,b]
print('Both top-1 IDs above 50%:',found,'/',2*len(samples))
assert found >= 10
