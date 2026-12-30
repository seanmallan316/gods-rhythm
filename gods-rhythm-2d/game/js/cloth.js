// A real little cloth: the cloak hangs from the shoulders, trails when he
// runs, billows in wind and wraps round his legs.
import { ap } from './rig.js';
const NX = 6, NY = 9;
export class Cloak {
  constructor() { const n = this.n = NX * NY; this.p = new Float64Array(n * 3); this.o = new Float64Array(n * 3); this.links = []; const w = j => .052 + j * .0052, h = .066, id = (i, j) => j * NX + i; for (let j = 0; j < NY; j++) for (let i = 0; i < NX; i++) { if (i < NX - 1) this.links.push([id(i, j), id(i + 1, j), w(j)]); if (j < NY - 1) this.links.push([id(i, j), id(i, j + 1), h]); if (i < NX - 1 && j < NY - 1) { const d = Math.hypot(w(j), h); this.links.push([id(i, j), id(i + 1, j + 1), d], [id(i + 1, j), id(i, j + 1), d]); } if (j < NY - 2) this.links.push([id(i, j), id(i, j + 2), h * 1.96, .25]); }
    this.idx = []; for (let j = 0; j < NY - 1; j++) for (let i = 0; i < NX - 1; i++) { const a = id(i, j); this.idx.push(a, a + 1, a + NX, a + 1, a + NX + 1, a + NX); } this.buf = new ArrayBuffer(n * 28); this.fresh = 1; }
  // org: where his feet are in the world; the cloth lives in world space so that moving him drags it
  step(dt, sk, org, wind, lift, hands) {
    const p = this.p, o = this.o, A = []; for (let i = 0; i < NX; i++) { const u = i / (NX - 1) * 2 - 1, q = sk.at(2, [-.135 * u, .985 - .03 * u * u, -.108 + .06 * u * u]); A.push([q[0] + org[0], q[1] + org[1], q[2]]); }
    const jump = this.fresh || Math.hypot(A[0][0] - p[0], A[0][1] - p[1]) > 1.2; if (jump) { this.fresh = 0; const b = sk.at(2, [0, .9, -.2]), c = sk.at(2, [0, .9, 0]), bx = b[0] - c[0], bz = b[2] - c[2]; for (let j = 0; j < NY; j++) for (let i = 0; i < NX; i++) { const k = (j * NX + i) * 3; p[k] = A[i][0] + bx * j * .06; p[k + 1] = A[i][1] - j * .064; p[k + 2] = A[i][2] + bz * j * .06; } o.set(p); }
    const N = Math.max(1, Math.min(4, Math.ceil(dt * 120))), h = dt / N, t = this.t = (this.t || 0) + dt;
    // body shapes the cloth must stay outside of
    const cap = [[sk.at(0, [0, .58, .0]), sk.at(2, [0, .93, 0]), .118], [sk.at(11, [.07, .5, 0]), sk.at(12, [.08, .28, 0]), .078], [sk.at(12, [.08, .28, 0]), sk.at(13, [.085, .08, 0]), .066], [sk.at(14, [-.07, .5, 0]), sk.at(15, [-.08, .28, 0]), .078], [sk.at(15, [-.08, .28, 0]), sk.at(16, [-.085, .08, 0]), .066]];
    const bk0 = sk.at(2, [0, .82, 0]), bk1 = sk.at(2, [0, .82, -1]), bn = [bk1[0] - bk0[0], bk1[1] - bk0[1], bk1[2] - bk0[2]];
    for (let s = 0; s < N; s++) {
      const damp = Math.exp(-h * 2.6); for (let k = 0, i = 0; i < this.n; i++, k += 3) { const g = .55 + .45 * Math.sin(t * 5.3 + i * .9 + (i / NX | 0) * .8), vx = (p[k] - o[k]) * damp, vy = (p[k + 1] - o[k + 1]) * damp, vz = (p[k + 2] - o[k + 2]) * damp; o[k] = p[k]; o[k + 1] = p[k + 1]; o[k + 2] = p[k + 2]; p[k] += vx + (wind * g + Math.sin(t * 3.1 + p[k + 1] * 5) * .5) * h * h; p[k + 1] += vy + (-7.5 + lift) * h * h; p[k + 2] += vz + Math.sin(t * 2.3 + p[k + 1] * 6 + i) * .9 * h * h; }
      for (let it = 0; it < 5; it++) {
        for (const [a, b, l, st = 1] of this.links) { const i = a * 3, j = b * 3, dx = p[j] - p[i], dy = p[j + 1] - p[i + 1], dz = p[j + 2] - p[i + 2], d = Math.sqrt(dx * dx + dy * dy + dz * dz) || 1e-6, q = (d - l) / d * .5 * st * (d < l && st === 1 ? .6 : 1); p[i] += dx * q; p[i + 1] += dy * q; p[i + 2] += dz * q; p[j] -= dx * q; p[j + 1] -= dy * q; p[j + 2] -= dz * q; }
        if (hands) for (const [i, q] of [[5 * NX, hands[0]], [5 * NX + NX - 1, hands[1]]]) { p[i * 3] += (q[0] + org[0] - p[i * 3]) * .5; p[i * 3 + 1] += (q[1] + org[1] - p[i * 3 + 1]) * .5; p[i * 3 + 2] += (q[2] - p[i * 3 + 2]) * .5; }
        for (let i = 0; i < NX; i++) { p[i * 3] = A[i][0]; p[i * 3 + 1] = A[i][1]; p[i * 3 + 2] = A[i][2]; }
      }
      for (let i = NX; i < this.n; i++) { const k = i * 3; for (const [a, b, r] of cap) { const ax = a[0] + org[0], ay = a[1] + org[1], dx = b[0] - a[0], dy = b[1] - a[1], dz = b[2] - a[2], x = p[k] - ax, y = p[k + 1] - ay, z = p[k + 2] - a[2], u = Math.max(0, Math.min(1, (x * dx + y * dy + z * dz) / (dx * dx + dy * dy + dz * dz))), ex = x - dx * u, ey = y - dy * u, ez = z - dz * u, d = Math.sqrt(ex * ex + ey * ey + ez * ez); if (d < r && d > 1e-5) { const q = (r - d) / d; p[k] += ex * q; p[k + 1] += ey * q; p[k + 2] += ez * q; } } if (i < NX * 5) { const q = (p[k] - org[0] - bk0[0]) * bn[0] + (p[k + 1] - org[1] - bk0[1]) * bn[1] + (p[k + 2] - bk0[2]) * bn[2]; if (q < .1 - (i / NX | 0) * .012) { const e = .1 - (i / NX | 0) * .012 - q; p[k] += bn[0] * e; p[k + 1] += bn[1] * e; p[k + 2] += bn[2] * e; } } if (p[k + 1] < org[1] + .015 && !hands && lift < 1) p[k + 1] = org[1] + .015; }
    }
  }
  mesh(org) {
    const v = new DataView(this.buf), p = this.p, g = (i, j, c) => p[(Math.max(0, Math.min(NY - 1, j)) * NX + Math.max(0, Math.min(NX - 1, i))) * 3 + c]; for (let j = 0; j < NY; j++) for (let i = 0; i < NX; i++) { const k = (j * NX + i) * 28, a = [0, 1, 2].map(c => g(i + 1, j, c) - g(i - 1, j, c)), b = [0, 1, 2].map(c => g(i, j + 1, c) - g(i, j - 1, c)); let n = [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]; const l = Math.hypot(...n) || 1, q = [g(i, j, 0) - org[0], g(i, j, 1) - org[1], g(i, j, 2)]; for (let c = 0; c < 3; c++) { v.setInt16(k + c * 2, Math.max(-32767, Math.min(32767, q[c] * 16384)), true); v.setInt8(k + 8 + c, n[c] / l * 127); } v.setUint8(k + 6, 12); v.setUint8(k + 12, 19); v.setUint8(k + 16, 255); v.setUint16(k + 20, i / (NX - 1) * 65535, true); v.setUint16(k + 22, j / (NY - 1) * 65535, true); } return this.buf;
  }
}
