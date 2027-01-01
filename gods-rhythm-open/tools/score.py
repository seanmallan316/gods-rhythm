#!/usr/bin/env python3
"""Makes takes into music that never ends: score.py <folder of takes> <game/audio/music> [names]. Finds two moments that sound alike, far apart, and lets the second lead back into the first;
what comes before the first is heard only once, as the way in. Writes NAME.ogg and score.json (where each goes back to)"""
import sys, os, json, glob, subprocess, numpy as np
from concurrent.futures import ProcessPoolExecutor
I, O = sys.argv[1:3]; SR = 44100; HOP = 1024; FAR = dict(frostvil=1.4, high=1.3, crown=1.2, moralith=1.2, sea=1.2, husk=.9, caer=.9); FIGHT = set('husk sentry wisp warden maestro hushfin beast storm umbral'.split())
def rd(f): return np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', '-i', f, '-ac', '2', '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True).stdout, 'f4').reshape(-1, 2).copy()
def lufs(x): r = subprocess.run(['ffmpeg', '-v', 'info', '-f', 'f32le', '-ar', str(SR), '-ac', '2', '-i', '-', '-af', 'ebur128=framelog=quiet', '-f', 'null', '-'], input=x.astype('f4').tobytes(), capture_output=True).stderr.decode(); return float(r[r.rindex('I:') + 2:].split('LUFS')[0])
def feat(x):
    m = x.mean(1); n = len(m) // HOP - 4; w = np.hanning(4096); F = np.abs(np.fft.rfft(np.stack([m[i * HOP:i * HOP + 4096] * w for i in range(n)]), axis=1)); f = np.fft.rfftfreq(4096, 1 / SR); L = np.log1p(F * 8); on = np.maximum(np.diff(L, axis=0, prepend=L[:1]), 0)
    ok = (f > 55) & (f < 4200); p = np.round(12 * np.log2(f[ok] / 440)).astype(int); ch = np.zeros((n, 12)); [ch.__setitem__((slice(None), k), F[:, ok][:, p % 12 == k].sum(1)) for k in range(12)]; ch /= np.linalg.norm(ch, axis=1, keepdims=True) + 1e-9
    b = np.array([on[:, (f >= a) & (f < c)].mean(1) for a, c in ((30, 200), (200, 1200), (1200, 8000))]).T; b = (b - b.mean(0)) / (b.std(0) + 1e-9); e = np.log(F.mean(1) + 1e-4); return np.concatenate([ch * 1.6, b * .55, ((e - e.mean()) / (e.std() + 1e-9))[:, None] * .5], 1), F.mean(1)
def one(f):
    n = os.path.basename(f)[:-4]; x = rd(f); A, e = feat(x); T = len(A); s = HOP / SR; on = np.nonzero(e > .22 * np.median(e))[0]; a0, a1 = on[0], on[-1]; W = int(5.0 / s); lead = int(.3 / s)
    # the end must not die away: the last moment that is still as loud as the piece
    sm = np.convolve(e, np.ones(W) / W, 'same'); live = np.nonzero(sm > .62 * np.median(sm))[0]; last = min(a1, live[-1]) - W // 2; S = np.arange(a0 + int(2.2 / s), a0 + int(.24 * T)); Et = np.arange(max(int(.62 * T), a0 + int(40 / s)), last)
    # A[S .. S+W] against A[E .. E+W], all pairs, by blocks
    again = False
    while True:
        best = (-9, 0, 0); Z = A - A.mean(0); P = np.concatenate([[0], np.cumsum((Z ** 2).sum(1))])
        for d in range(Et[0] - S[-1], Et[-1] - S[0] + 1):
            lo, hi = max(S[0], Et[0] - d), min(S[-1], Et[-1] - d, T - d - W - 1)
            if hi <= lo: continue
            c = np.concatenate([[0], np.cumsum((Z[lo:hi + W] * Z[lo + d:hi + W + d]).sum(1))]); q = np.arange(lo, hi); v = (c[q - lo + W] - c[q - lo]) / np.sqrt((P[q + W] - P[q]) * (P[q + d + W] - P[q + d]) + 1e-9) + FAR.get(n, .55) * d / T; k = int(v.argmax())
            if v[k] > best[0]: best = (float(v[k]), int(q[k]), int(q[k] + d))
        if n not in FIGHT and (best[2] - best[1]) * s < 58 and not again: S = S[S <= a0 + int(11 / s)]; again = True
        else: break
    v, i, j = best; i *= HOP; j *= HOP # then to the very sample
    m = x.mean(1); R = 1400; w = SR // 2; ref = m[i:i + w]; seg = m[j - R:j + w + R]; cc = np.correlate(seg, ref, 'valid') / (np.sqrt(np.convolve(seg ** 2, np.ones(w), 'valid')) * np.linalg.norm(ref) + 1e-9); j += int(cc.argmax()) - R
    if n == 'title': i, j = a0 * HOP + 5000, min(len(x), (a1 + 40) * HOP) # this one has an end; it begins again from the beginning
    cf = int((.12 if n in FIGHT else 1.6) * SR); cf = min(cf, i - 200); t = np.linspace(0, np.pi / 2, cf)[:, None]; st = a0 * HOP; y = x[st:j].copy()
    if n == 'title': k = min(SR * 3, len(y)); y[-k:] *= np.linspace(1, 0, k)[:, None] ** 1.5; y = np.concatenate([y, np.zeros((SR * 2, 2), 'f4')]); i = st
    else: y[-cf:] = y[-cf:] * np.cos(t) + x[i - cf:i] * np.sin(t)
    y[:400] *= np.linspace(0, 1, 400)[:, None]; loop = (i - st) / SR
    g = 10 ** (((-15.5 if n in FIGHT else -19.0) - lufs(y)) / 20); pk = abs(y).max() * g
    if pk > .96: y = np.tanh(y * g / .96 * .92) / np.tanh(.92) * .96 if pk < 1.8 else y * .96 / abs(y).max()
    else: y = y * g
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', '2', '-i', '-', '-c:a', 'libvorbis', '-q:a', '3', f'{O}/{n}.ogg'], input=y.astype('f4').tobytes()); r5 = [20 * np.log10(np.sqrt((y[k:k + SR * 10] ** 2).mean()) + 1e-6) for k in range(0, len(y) - SR * 5, SR * 10)]
    ac = np.correlate(A[:, 12] + A[:, 13], A[:, 12] + A[:, 13], 'full')[T - 1:]; lag = np.arange(int(60 / 185 / s), int(60 / 55 / s)); bpm = 60 / (lag[ac[lag].argmax()] * s)
    return n, dict(loop=round(loop, 4)), 'alike %.2f  in %.1f s  goes round %.1f s  %.0f LUFS  about %.0f bpm  tens: %s  %d KB' % (v - FAR.get(n, .55) * (j - i) / HOP / T, loop, (j - i) / SR, lufs(y), bpm, ' '.join('%.0f' % z for z in r5), os.path.getsize(f'{O}/{n}.ogg') // 1024)
if __name__ == '__main__':
    L = [f for f in sorted(glob.glob(I + '/*.mp3')) if len(sys.argv) < 4 or os.path.basename(f)[:-4] in sys.argv[3:]]; p = O + '/score.json'; J = json.load(open(p)) if os.path.exists(p) else {}
    with ProcessPoolExecutor(4) as ex:
        for n, j, t in ex.map(one, L): J[n] = j; print('%-9s %s' % (n, t), flush=True)
    json.dump(J, open(p, 'w'), separators=(',', ':'), sort_keys=True)
