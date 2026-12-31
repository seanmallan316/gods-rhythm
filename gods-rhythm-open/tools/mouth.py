#!/usr/bin/env python3
"""Listens to every spoken line and writes down what the mouth does: game/people/mouths.json
{id: {"m": base64 of two bytes per 1/30 s (how far open, how round 0 .. wide 255), "e": [[where in the line 0..1, mood], ...]}}
The moods are the directions the voices were acted with (tools/voice_moods.json).   tools/mouth.py"""
import os, json, base64, subprocess, numpy as np
from concurrent.futures import ThreadPoolExecutor
R = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); V = R + '/game/audio/voice/'; SR = 16000; FPS = 30; N = 1024
moods = json.load(open(R + '/tools/voice_moods.json')); f = np.fft.rfftfreq(N, 1 / SR); win = np.hanning(N)
band = lambda P, a, b: P[:, (f >= a) & (f < b)].sum(1)
def one(k):
    a = np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', '-i', V + k + '.mp3', '-ac', '1', '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True).stdout, 'f4'); n = int(len(a) / SR * FPS) + 1
    a = np.pad(a, (N // 2, N)); P = np.abs(np.fft.rfft(np.stack([a[int(i * SR / FPS):int(i * SR / FPS) + N] * win for i in range(n)]), axis=1)) ** 2
    lo, ah, ee, sib = band(P, 150, 480), band(P, 480, 1300), band(P, 1700, 3400), band(P, 4200, 7900); e = np.sqrt(lo + ah + ee * .8) + 1e-6; dB = 20 * np.log10(e / np.percentile(e, 96)); loud = np.clip((dB + 27) / 25, 0, 1)
    r = np.log((ah + 1e-9) / (lo + 1e-9)); s = loud > .3; m, d = (np.median(r[s]), r[s].std() + .3) if s.sum() > 4 else (0, 1); vow = np.clip(.5 + (r - m) / d * .35, 0, 1)  # an a opens the jaw, an m or an o much less
    hiss = np.clip((sib / (lo + ah + ee + sib + 1e-9) - .25) / .4, 0, 1); o = loud ** 1.15 * (.42 + .58 * vow) * (1 - .8 * hiss); o = np.maximum(o, .16 * hiss * (sib > np.percentile(sib, 70)))
    w = np.log((ee + sib * .4 + 1e-9) / (ah + lo + 1e-9)); mw, dw = (np.median(w[s]), w[s].std() + .3) if s.sum() > 4 else (0, 1); w = np.clip((w - mw) / dw * .55, -1, 1) * np.clip(loud * 3 + hiss, 0, 1)
    sm = lambda x, k: np.convolve(np.pad(x, 1, mode='edge'), k, 'valid'); o = sm(o, [.18, .64, .18]); w = sm(sm(w, [.25, .5, .25]), [.25, .5, .25]); o /= max(np.percentile(o, 98), .3)
    q = np.empty((n, 2), 'u1'); q[:, 0] = np.clip(o, 0, 1) * 255; q[:, 1] = np.clip(w * .5 + .5, 0, 1) * 255; return k, {'m': base64.b64encode(q.tobytes()).decode(), 'e': moods.get(k, [[0, 'tender']])}, o
ks = sorted(x[:-4] for x in os.listdir(V) if x.endswith('.mp3'))
with ThreadPoolExecutor(8) as ex: D = list(ex.map(one, ks))
json.dump({k: v for k, v, _ in D}, open(R + '/game/people/mouths.json', 'w'), separators=(',', ':'))
op = np.concatenate([o for *_, o in D]); print(len(D), 'lines,', len(op) // FPS, 's; open on average %.2f, shut (<.08) %.0f%%, wide open (>.7) %.0f%%, openings per second %.1f' % (op.mean(), (op < .08).mean() * 100, (op > .7).mean() * 100, ((op[1:-1] > op[:-2]) & (op[1:-1] >= op[2:]) & (op[1:-1] > .2)).sum() / len(op) * FPS), os.path.getsize(R + '/game/people/mouths.json') // 1024, 'KB')
