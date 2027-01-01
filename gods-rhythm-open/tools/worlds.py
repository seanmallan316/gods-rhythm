"""What one sees from every shrine, all round -> game/tex/worlds.webp (four across, five down; looked into through the way between shrines).
Six views of each, 96 degrees high, p<shrine>_<0..5>.png: +x, +z, -x, -z, up, down.   python3 tools/worlds.py <folder of views>"""
import sys, os, numpy as np
from PIL import Image
D = sys.argv[1]; W, H = 1024, 512; v, u = np.mgrid[0:H, 0:W]; a = (u + .5) / W * 2 * np.pi; a = np.where(a > np.pi, a - 2 * np.pi, a); t = (v + .5) / H * np.pi; d = np.stack([np.sin(t) * np.cos(a), np.cos(t), np.sin(t) * np.sin(a)], -1); k = np.tan(np.radians(48)); out = Image.new('RGB', (W * 4, H * 5))
for i in range(20):
    s = np.zeros((H, W, 3)); ws = np.zeros((H, W, 1))
    for f, n in enumerate([(1, 0, 0), (0, 0, 1), (-1, 0, 0), (0, 0, -1), (0, 1, -.001), (0, -1, -.001)]):
        fn = f'{D}/p{i}_{f}.png'
        if f == 4 or not os.path.exists(fn): continue # straight up the sun whites it out: the sky there is drawn on from below
        im = np.asarray(Image.open(fn).convert('RGB')).astype(float); h, w = im.shape[:2]; n = np.array(n, float); n /= np.linalg.norm(n); r = np.cross(n, [0, 1, 0]); r /= np.linalg.norm(r); up = np.cross(r, n); z = d @ n; ok = z > .05; x = (d @ r) / np.where(ok, z, 1) / k; y = (d @ up) / np.where(ok, z, 1) / k; e = np.maximum(abs(x), abs(y)); wt = np.where(ok, np.clip((1 - e) / .1, 0, 1), 0)[..., None]
        px = np.clip(x * h / 2 + w / 2 - .5, 0, w - 1.001); py = np.clip(h / 2 - y * h / 2 - .5, 0, h - 1.001); x0, y0 = px.astype(int), py.astype(int); fx, fy = (px - x0)[..., None], (py - y0)[..., None]; c = (im[y0, x0] * (1 - fx) + im[y0, x0 + 1] * fx) * (1 - fy) + (im[y0 + 1, x0] * (1 - fx) + im[y0 + 1, x0 + 1] * fx) * fy; s += c * wt; ws += wt
    im = s / np.maximum(ws, 1e-3); r0 = int(H * .285); base = im[r0:r0 + 12].mean(0); top = base.mean(0) * [.72, .82, .95]
    for r in range(r0 + 16):
        q = 1 - r / (r0 + 16); w = int(4 + 480 * q); ker = np.ones(w) / w; row = np.stack([np.convolve(np.concatenate([base[-w:, c], base[:, c], base[:w, c]]), ker, 'same')[w:-w] for c in range(3)], 1); row = row * (1 - q ** 1.5) + top * q ** 1.5; z = np.clip((r - r0) / 16, 0, 1); im[r] = im[r] * z + row * (1 - z)
    out.paste(Image.fromarray((im).clip(0, 255).astype('u1')), (i % 4 * W, i // 4 * H))
out.save(os.path.dirname(os.path.abspath(__file__)) + '/../game/tex/worlds.webp', quality=84); print(out.size)
