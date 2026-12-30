#!/usr/bin/env python3
"""Joins audio/sfx and audio/voice into one file each, with an index of byte ranges."""
import json, os, glob
R = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'); ix = {}
for k in ('sfx', 'voice'):
    d = b''; ix[k] = {}
    for p in sorted(glob.glob(f'{R}/audio/{k}/*.mp3')): b = open(p, 'rb').read(); ix[k][os.path.basename(p)[:-4]] = [len(d), len(b)]; d += b
    open(f'{R}/game/assets/{k}.mp3', 'wb').write(d); print(k, len(ix[k]), len(d)//1024, 'KB')
json.dump(ix, open(f'{R}/game/assets/audio.json', 'w'), separators=(',', ':'))
