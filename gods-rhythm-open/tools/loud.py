"""Makes deep sounds carry on the small speakers of a phone: overtones from the bass, more middle, an even strength."""
import sys, subprocess, numpy as np
SR = 44100
def read(f): return np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', '-i', f, '-ac', '2', '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True, check=True).stdout, '<f4').reshape(-1, 2).astype(float)
def save(x, f, br='128k'): subprocess.run(['ffmpeg', '-y', '-v', 'error', '-f', 'f32le', '-ar', str(SR), '-ac', '2', '-i', '-', '-b:a', br, f], input=np.clip(x, -.97, .97).astype('<f4').tobytes(), check=True)
def eq(x, pts): f = np.fft.rfftfreq(len(x), 1 / SR); g = 10 ** (np.interp(np.log10(np.maximum(f, 10)), np.log10([p[0] for p in pts]), [p[1] for p in pts]) / 20); return np.fft.irfft(np.fft.rfft(x, axis=0) * g[:, None], len(x), axis=0)
def level(x, w=.2): n = int(SR * w); return np.sqrt(np.convolve((x ** 2).mean(1), np.ones(n) / n, 'same')).max()
def carry(x, drive=5., target=.24, mid=14.):
    x = x / level(x) * .2; bass = eq(x, [(20, 0), (250, 0), (500, -40)]); over = eq(np.tanh(bass * drive) , [(60, -40), (160, -6), (300, 0), (1400, 0), (4000, -14)]); y = eq(x, [(30, -4), (120, -2), (300, mid * .5), (900, mid), (5000, mid), (12000, mid * .6)]) + over * .55; return np.tanh(y / level(y) * target / .9) * .9
def share(x): f = np.abs(np.fft.rfft(x.mean(1))) ** 2; fr = np.fft.rfftfreq(len(x), 1 / SR); return f[fr > 250].sum() / f.sum()
if __name__ == '__main__':
    for f in sys.argv[1:]: x = read(f); y = carry(x); print(f.split('/')[-1], 'above 250 Hz before %.2f after %.2f' % (share(x), share(y))); save(y, f)
