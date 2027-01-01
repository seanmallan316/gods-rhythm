"""The great bird of the silence, thinned by dress_bake.py -> things/hushwing.glb, tex/hushwing_c/n.webp.   python tools/hushwing.py <folder with ghushw.npz> <game folder>"""
import sys, os, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from glb import Glb
SRC, GAME = sys.argv[1:3]; z = np.load(SRC + '/ghushw.npz'); b = z['b'].astype('u1'); Image.fromarray(z['a'].astype('u1')).save(GAME + '/tex/hushwing_c.webp', quality=90); Image.fromarray(np.dstack([b[..., 0], b[..., 1], b[..., 2], np.maximum(b[..., 3], 3)]), 'RGBA').save(GAME + '/tex/hushwing_n.webp', quality=92, exact=True)
g = Glb(); g.mesh('hushwing', [dict(p=z['q'], n=z['n'], u=z['u'], i=z['t'], mat='bird')]); g.save(GAME + '/things/hushwing.glb'); print(len(z['q']), len(z['t']))
