#!/usr/bin/env python3
"""Trims and levels raw sound effects: tools/trim_sfx.py <raw folder> <output folder>"""
import subprocess, sys, os, glob, numpy as np
SR = 32000; MAX = dict(sfx_spark=.5, sfx_echo=.9, sfx_dash=.8, sfx_wing=1.1, sfx_hoof=.45, ui_bead=.25, ui_key=1.0, ui_plank=1.4, ui_rung=.5, ui_fold=1.4, ui_unfold=2.2, ui_sail=1.5, ui_mend=2.4, sfx_cloak=1.5, sfx_moralith=9, sfx_rogue_wave=9, ui_quest=3)
out = []
for p in sorted(glob.glob(sys.argv[1]+'/*.mp3')):
    n = os.path.basename(p)[:-4]; a = np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', '-i', p, '-ac', '1', '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True).stdout, 'f4').copy(); pk = np.abs(a).max(); a /= pk
    if n.startswith('amb'): a *= .5
    else:
        w = 320; e = np.sqrt(np.convolve(a*a, np.ones(w)/w, 'same')); on = np.where(e > e.max()*.03)[0]; a = a[max(0, on[0]-160):on[-1]+1600]; a = a[:int(MAX.get(n, 8)*SR)]; f = min(len(a)//3, 4800); a[-f:] *= np.linspace(1, 0, f)**1.5; a[:64] *= np.linspace(0, 1, 64); a *= .8
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', '1', '-i', '-', '-b:a', '56k', sys.argv[2]+'/'+n+'.mp3'], input=a.astype('f4').tobytes(), check=True); out.append(f'{n} {len(a)/SR:.2f}')
print(' | '.join(out))
