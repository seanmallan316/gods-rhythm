#!/usr/bin/env python3
"""For long scenes without word timings: finds the pauses between lines by
dynamic programming over silences, using how long each line should take.
  tools/split_scene.py <run status json> <lines.json> <raw folder> <output folder>"""
import json, sys, os, re, subprocess, numpy as np
st, lines, raw, out = sys.argv[1:5]; D = json.load(open(st)); L = json.load(open(lines)); SR = 44100; nz = lambda t: re.sub(r'[^a-z0-9]', '', t.lower())
for m in D['media']:
    if 'words' in m or 'Asa' and 'YGWwh1G8pUwWmJyCCpma' == m['voice']['voice_id']: continue
    segs = [s for s in m['prompt'].split('[long pause]')]; keys = []; T = []
    for s in segs:
        t = nz(re.sub(r'\[[^\]]*\]', '', s)); k = [k for k, v in L.items() if nz(v[1]) == t]; assert k, s[:60]; keys.append(k[0]); T.append(len(t)*.062+.22*len(re.findall(r'\[', s))+.35*s.count('...')+.5*s.count('[pause]')+.4)
    a = np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', '-i', f"{raw}/{m['generation_id']}.mp3", '-ac', '1', '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True).stdout, 'f4'); e = np.sqrt(np.convolve(a*a, np.ones(882)/882, 'same'))[::441]; thr = max(np.percentile(e, 95)*.03, 1e-4); q = e < thr; G = []; i = 0
    while i < len(q):
        if q[i]:
            j = i
            while j < len(q) and q[j]: j += 1
            if j-i > 28 and i > 0 and j < len(q): G.append((i/100, j/100))
            i = j
        else: i += 1
    n = len(keys); total = len(a)/SR; pauses = 1.0*(n-1); sc = (total-pauses)/sum(T); T = [t*sc for t in T]; N = len(G); INF = 1e9
    # cost: how far a line's length is from expected, minus credit for a long gap
    C = np.full((n, N), INF); B = np.zeros((n, N), int); gain = lambda g: -2.2*min(G[g][1]-G[g][0], 1.4); dev = lambda d, t: ((d-t)/(.28*t+.5))**2
    for g in range(N): C[0, g] = dev(G[g][0], T[0])+gain(g)
    for k in range(1, n-1):
        for g in range(k, N):
            c = [C[k-1, p]+dev(G[g][0]-G[p][1], T[k]) for p in range(g)]; b = int(np.argmin(c)); C[k, g] = c[b]+gain(g); B[k, g] = b
    f = [C[n-2, g]+dev(total-G[g][1], T[-1]) for g in range(N)]; g = int(np.argmin(f)); cut = [g]
    for k in range(n-2, 0, -1): g = B[k, g]; cut.append(g)
    cut = cut[::-1]; S0 = [0]+[G[g][1] for g in cut]; E0 = [G[g][0] for g in cut]+[total]; used = [G[g][1]-G[g][0] for g in cut]; other = [G[g][1]-G[g][0] for g in range(N) if g not in cut]
    print(m['voice']['name'][:18], n, 'lines; chosen gaps min %.2f, other gaps max %.2f' % (min(used), max(other or [0])), 'worst length ratio %.2f' % max(max((b-s)/t, t/(b-s)) for s, b, t in zip(S0, E0, T)), [(k[-8:], round((b-s)/t, 2)) for k, s, b, t in zip(keys, S0, E0, T) if not .6 < (b-s)/t < 1.65])
    for k, s, b in zip(keys, S0, E0):
        if 'asa' in L[k][1].lower(): continue
        c = a[max(0, int((s-.06)*SR)):int((b+.12)*SR)].copy(); c[:220] *= np.linspace(0, 1, 220); c[-2200:] *= np.linspace(1, 0, 2200); r = np.sqrt((c**2).mean()); c *= min((.085/r)**.6, .92/np.abs(c).max()); subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', '1', '-i', '-', '-ar', '32000', '-b:a', '56k', f'{out}/{k}.mp3'], input=c.astype('f4').tobytes(), check=True)
