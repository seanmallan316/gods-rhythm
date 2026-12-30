#!/usr/bin/env python3
"""Cuts acted voice scenes back into single lines using ElevenLabs word timings.
  tools/cut_voice.py <run status json> <lines.json> <raw folder> <output folder>"""
import json, sys, os, re, subprocess, numpy as np
st, lines, raw, out = sys.argv[1:5]; D = json.load(open(st)); L = json.load(open(lines)); SR = 44100; os.makedirs(raw, exist_ok=True); os.makedirs(out, exist_ok=True)
nz = lambda t: [w for w in re.sub(r"[^a-z0-9 ]", '', re.sub(r'[-\u2013\u2014]', ' ', re.sub(r'/[^/ ]*/', 'asa', t).lower().replace("'", '').replace('\u2019', ''))).split() if w]
print(D['status_counts']); done = {}; todo = {k: ['asa' if w == 'asaaa' else w for w in nz(v[1])] for k, v in L.items()}; rep = []
for m in D['media']:
    if 'words' not in m: print('no timings', m['generation_id'], m['prompt'][:50]); continue
    p = f"{raw}/{m['generation_id']}.mp3"
    if not os.path.exists(p): subprocess.run(['curl', '-sfL', '-o', p, m['url']], check=True)
    a = np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', '-i', p, '-ac', '1', '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True).stdout, 'f4'); W = []; tag = 0; tags = []
    for w in m['words']:
        t = w['text']
        if t.startswith('['): tag = 1; ts = w['start']
        if tag:
            if t.endswith(']') or t.endswith('],'): tag = 0; tags.append((ts, w['end']))
            continue
        for x in nz(t): W.append((x, w['start'], w['end']))
    hop = 441; e = np.sqrt(np.convolve(a*a, np.ones(882)/882, 'same'))[::hop]; thr = max(np.percentile(e, 95)*.035, 1e-4); i = 0
    while i < len(W):
        best = None
        for k, q in todo.items():
            if k in done: continue
            if [w[0] for w in W[i:i+len(q)]] == q and (best is None or len(q) > len(todo[best])): best = k
        if not best: rep.append(('skip', m['voice']['name'][:12], W[i][0], round(W[i][1], 1))); i += 1; continue
        n = len(todo[best]); s, f = W[i][1], W[i+n-1][2]; prev = W[i-1][2] if i else 0; nxt = W[i+n][1] if i+n < len(W) else len(a)/SR
        # open up to the quiet around the line, keeping gasps and laughs that belong to it
        def edge(t, d, lim):
            j = int(t*100); g = 0
            while 0 < j < len(e)-1 and (j > lim*100 if d < 0 else j < lim*100):
                g = g+1 if e[j] < thr else 0
                if g > 32: break
                j += d
            return (j-d*g)/100
        lo = max(edge(s, -1, (prev+s)/2 if i else 0)-.05, 0); hi = min(edge(f, 1, (f+nxt)/2 if i+n < len(W) else len(a)/SR)+.12, len(a)/SR)
        c = a[int(lo*SR):int(hi*SR)].copy(); c[:220] *= np.linspace(0, 1, 220); c[-2200:] *= np.linspace(1, 0, 2200); r = np.sqrt((c**2).mean()); g = min((.085/r)**.6, .92/np.abs(c).max()); c *= g  # gentle levelling keeps whispers quiet
        subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', '1', '-i', '-', '-ar', '32000', '-b:a', '56k', f'{out}/{best}.mp3'], input=c.astype('f4').tobytes(), check=True); done[best] = len(c)/SR; i += n
print(len(done), 'of', len(L)); print('missing', [k for k in L if k not in done]); print('unmatched words', rep[:40])
