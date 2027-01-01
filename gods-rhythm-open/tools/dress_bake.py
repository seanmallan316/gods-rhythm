"""One garment thinned, its fine folds and stitches painted back on -> <folder>/<name>.npz.   python tools/dress_bake.py <folder> <name> <faces> <size>"""
import sys, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); SRC, NAME, FACES, SIZE = sys.argv[1], sys.argv[2], int(sys.argv[3]), int(sys.argv[4]); GAME = '-'; src = open(HERE + '/sculpt.py').read()
exec(src[:src.index('def old(')].replace("SRC, GAME = sys.argv[1:3]; ONLY = sys.argv[3:]", "ONLY = []").replace('os.path.abspath(__file__)', "HERE + '/x'"))
P, N, U, I, c, nm, mr = load(f'{SRC}/{NAME}.glb'); l = thin(P, N, I, FACES); q, n, u, t, a, b = bake((P.astype(float), N.astype(float), U.astype(float), I.astype(int), c, nm, mr), l, SIZE); np.savez(f'{SRC}/{NAME}.npz', q=q, n=n, u=u, t=t, a=np.asarray(a), b=np.asarray(b)); print(NAME, len(q), len(t), np.asarray(a).shape, np.asarray(b).shape)
