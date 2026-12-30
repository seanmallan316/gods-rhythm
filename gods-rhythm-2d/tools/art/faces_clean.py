# takes the last scraps of white paper out of the hair of a few busts (cells by number)
import sys, numpy as np, cv2
from PIL import Image
f = sys.argv[1]; im = np.array(Image.open(f).convert('RGBA')); C = 384
for n in map(int, sys.argv[2].split(',')):
    y, x = n // 5 * C, n % 5 * C; c = im[y:y+C, x:x+C]; rgb = c[..., :3].astype(int); a = c[..., 3]
    w = ((rgb.min(2) > 188) & (rgb.max(2) - rgb.min(2) < 42) & (a > 8)).astype('uint8')
    out = cv2.dilate((a < 60).astype('uint8'), np.ones((5, 5), 'uint8')); k, lab, st, _ = cv2.connectedComponentsWithStats(w, connectivity=8); m = np.zeros_like(w)
    for i in range(1, k):
        q = lab == i
        # eyes and teeth are ringed by skin; paper lies against the hair above the brow or touches the open
        if (out[q] > 0).any() or st[i, 1] + st[i, 3] < C * .30: m[q] = 1
    soft = cv2.GaussianBlur(cv2.dilate(m, np.ones((5, 5), 'uint8')).astype('float32'), (0, 0), 1.2)
    lum = np.clip((rgb.min(2) - 120) / 90., 0, 1); c[..., 3] = (a * (1 - np.clip(soft * 1.2, 0, 1) * lum)).astype('uint8'); print(n, int(m.sum()))
Image.fromarray(im).save(f, 'WEBP', quality=88, method=6)
