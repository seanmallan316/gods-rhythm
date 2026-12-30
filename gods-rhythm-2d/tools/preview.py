"""Contact sheet: python3 tools/preview.py out.png scale name name ..."""
import cv2, json, numpy as np, sys, os
G = os.path.join(os.path.dirname(__file__), '../game/assets/')
a = cv2.imread(G+'atlas.png', -1); j = json.load(open(G+'atlas.json'))['s']; k = int(sys.argv[2]); W = 1900; bg = (200, 180, 150)
lines, line, lw = [], [], 0
for n in sys.argv[3:]:
    for f in j[n]['f']:
        X, Y, w, h = f[:4]; im = a[Y:Y+h, X:X+w]; b = np.where(im[..., 3:] > 0, im[..., :3], np.uint8(bg)); b = cv2.resize(b, None, fx=k, fy=k, interpolation=0)
        if lw+b.shape[1]+8 > W and line: lines.append(line); line = []; lw = 0
        line.append(b); lw += b.shape[1]+8
lines.append(line); o = []
for l in lines:
    H = max(i.shape[0] for i in l)+8; c = np.full((H, W, 3), bg, np.uint8); x = 0
    for i in l: i = i[:, :W-x]; c[H-i.shape[0]:H, x:x+i.shape[1]] = i; x += i.shape[1]+8
    o.append(c)
cv2.imwrite(sys.argv[1], np.vstack(o))
