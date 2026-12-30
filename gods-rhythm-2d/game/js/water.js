// The sea is a long row of springs, 2 px apart, plus a rolling swell that
// grows with the storm. Only the stretch near the camera is simulated.
// dry: inside a vault no sea can reach him
import { EMPTY_Y } from './gl.js';
export class Water {
  constructor(world) {
    this.world = world; this.S = 2; const n = this.n = Math.ceil(world.W / 2) + 2; this.h = new Float32Array(n); this.v = new Float32Array(n); this.foam = new Float32Array(n); this.rest = new Float32Array(n).fill(EMPTY_Y); this.bot = new Float32Array(n).fill(0); this.amp = new Float32Array(n);
    for (const z of world.pools) for (let i = z.x0 >> 1; i <= z.x1 >> 1; i++) { this.rest[i] = z.y; this.bot[i] = z.b; const d = world.groundAt(i * 2) - z.y; this.amp[i] = z.calm ? 0 : Math.max(.12, Math.min(1, (d + 34) / 80)); }
    for (let k = 0; k < 40; k++) for (let i = 1; i < n - 1; i++) if (this.amp[i]) this.amp[i] = (this.amp[i - 1] + this.amp[i] * 2 + this.amp[i + 1]) / 4;
    this.swell = 1.2; this.t = 0; this.drops = []; this.rogue = [];
  }
  sw(i) { const x = i * 2, t = this.t, a = this.amp[i] * this.swell; return a * (Math.sin(x * .021 - t * 1.25) * .55 + Math.sin(x * .0093 - t * .8 + 1.3) * .75 + Math.sin(x * .047 + t * 1.7) * .16) + (this.rogue.length ? this.rog(x) * this.amp[i] : 0); }
  rog(x) { let s = 0; for (const r of this.rogue) { const d = (x - r.x) / r.w; if (d > -3.4 && d < 3.4) s += r.a * Math.min(1, r.t * .5, Math.max(0, r.l) * .5) * (Math.exp(-d * d) - .34 * Math.exp(-(d - 1.5) * (d - 1.5) * 1.6)); } return s; }
  idx(x) { return Math.max(0, Math.min(this.n - 1, Math.round(x / 2))); }
  surfaceAt(x) { if (this.dry) return EMPTY_Y; const i = this.idx(x); return this.rest[i] >= EMPTY_Y ? EMPTY_Y : this.rest[i] - this.h[i] - this.sw(i); }
  bottomAt(x) { return this.bot[this.idx(x)]; }
  under(x, y) { return y > this.surfaceAt(x) && y < this.bottomAt(x); }
  slope(x) { return (this.surfaceAt(x + 14) - this.surfaceAt(x - 14)) / 28; }
  push(x, v, r = 6) { const c = this.idx(x); for (let i = -r; i <= r; i++) { const k = c + i; if (k > 0 && k < this.n && this.rest[k] < EMPTY_Y) this.v[k] += v * Math.cos(i / r * 1.57); } }
  // two jets thrown up on either side of whatever hit the water
  splash(x, p, g) {
    const y = this.surfaceAt(x); if (y >= EMPTY_Y) return; this.onSplash?.(x, p); this.push(x, -p * 1.1, 7); this.push(x - 20, p * .8, 5); this.push(x + 20, p * .8, 5); const n = Math.min(170, 14 + p * .75 | 0);
    for (let i = 0; i < n; i++) { const s = i & 1 ? 1 : -1, q = Math.random(); const w = 1 - q, k = .35 + p / 230; this.drops.push({ x: x + s * (15 + (Math.random() - .5) * (3 + 13 * w)), y: y + 3 - Math.random() * 6 * w, vx: s * (5 + 30 * Math.random() * (.3 + q)) * k, vy: -(20 + 215 * q * q + 45 * q) * k, s: q > .55 && Math.random() < .6 ? 1 : 2, l: 3 }); }
  }
  step(dt, cx, vw, wind) {
    this.t += dt; for (const r of this.rogue) { r.x += r.v * dt; r.t += dt; r.l -= dt; for (let k = -5; k < 6; k++) if (Math.random() < .5) this.foam[this.idx(r.x + k * 3 + (r.v < 0 ? -8 : 8))] = 1.5; if (Math.random() < dt * 40 && r.t > 1) { const X = r.x + (Math.random() - .5) * 24, Y = this.surfaceAt(X); if (Y < EMPTY_Y) this.drops.push({ x: X, y: Y - 1, vx: r.v * .9 + (Math.random() - .5) * 40, vy: -30 - Math.random() * 60, s: 1, l: 1.5 }); } } this.rogue = this.rogue.filter(r => r.l > 0); const a = Math.max(1, this.idx(cx - 420)), b = Math.min(this.n - 2, this.idx(cx + vw + 420)), { h, v, rest, foam } = this, K = 14, D = Math.exp(-1.15 * dt);
    const sub = 3, d = dt / sub; for (let s = 0; s < sub; s++) {
      for (let i = a; i <= b; i++) { if (rest[i] >= EMPTY_Y) continue; const l = rest[i - 1] < EMPTY_Y ? h[i - 1] : h[i], r = rest[i + 1] < EMPTY_Y ? h[i + 1] : h[i]; v[i] += ((l + r - 2 * h[i]) * 2600 - h[i] * K) * d; }
      for (let i = a; i <= b; i++) { h[i] += v[i] * d; if (h[i] > 60) h[i] = 60; if (h[i] < -50) h[i] = -50; }
    }
    for (let i = a; i <= b; i++) { v[i] *= D; foam[i] *= Math.exp(-3.2 * dt); }
    const G = this.drops; for (let i = G.length - 1; i >= 0; i--) { const p = G[i]; p.vy += 560 * dt; p.x += p.vx * dt; p.y += p.vy * dt; p.l -= dt; const sy = this.surfaceAt(p.x); if (p.l < 0 || (p.vy > 0 && p.y > sy) || this.world.solid(p.x | 0, p.y | 0)) { if (p.y > sy) { this.v[this.idx(p.x)] -= 3; foam[this.idx(p.x)] = 1.2; } G[i] = G[G.length - 1]; G.pop(); } }
  }
  // column data for the final shader
  fill(out, cx, vw, sil) { for (let x = 0; x < vw; x++) { const i = this.idx(cx + x), s = this.rest[i], o = x * 4; if (s >= EMPTY_Y) { out[o] = EMPTY_Y; out[o + 1] = 0; out[o + 2] = 0; out[o + 3] = 0; } else { const f = (cx + x) / 2 - i, j = Math.min(this.n - 1, Math.max(0, i + (f > 0 ? 1 : -1))), k = Math.abs(f); const y0 = s - this.h[i] - this.sw(i), y1 = this.rest[j] < EMPTY_Y ? this.rest[j] - this.h[j] - this.sw(j) : y0; const y = Math.round(y0 * (1 - k) + y1 * k); out[o] = y; out[o + 1] = this.bot[i]; out[o + 2] = this.foam[i]; out[o + 3] = y - s; } out[vw * 4 + o] = sil(cx + x); out[vw * 4 + o + 2] = this.old ? this.old(cx + x) : 0; out[vw * 4 + o + 1] = s >= EMPTY_Y ? 0 : Math.max(0, Math.min(1, (this.world.groundAt(cx + x) - out[o] + 6) / 26)); } }
}
