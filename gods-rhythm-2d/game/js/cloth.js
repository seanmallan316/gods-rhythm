// A real little cloth: the cloak hangs from the shoulders, trails when he
// runs, billows in wind and wraps round his legs.
import { ap } from './rig.js';
const NX = 6, NY = 9;
export class Cloak {
  // rest: 9 rows of 6 points, the cloak as it was sculpted; J: the wearer's joints
  constructor(rest, J) { const n = this.n = NX * NY, R = this.rest = rest.flat(); this.J = J; this.p = new Float64Array(n * 3); this.o = new Float64Array(n * 3); this.out = new Float32Array(n * 3); this.links = []; const id = (i, j) => j * NX + i, L = (a, b, k = 1, st) => this.links.push([a, b, Math.hypot(R[a][0] - R[b][0], R[a][1] - R[b][1], R[a][2] - R[b][2]) * k, st]); for (let j = 0; j < NY; j++) for (let i = 0; i < NX; i++) { if (i < NX - 1) L(id(i, j), id(i + 1, j)); if (j < NY - 1) L(id(i, j), id(i, j + 1)); if (i < NX - 1 && j < NY - 1) { L(id(i, j), id(i + 1, j + 1)); L(id(i + 1, j), id(i, j + 1)); } if (j < NY - 2) L(id(i, j), id(i, j + 2), .98, .25); } this.fresh = 1; }
  // org: where his feet are in the world; the cloth lives in world space so that moving him drags it
  step(dt, sk, org, wind, lift, hands) {
    const p = this.p, o = this.o, J = this.J, A = []; for (let i = 0; i < NX; i++) { const q = sk.at(2, this.rest[i]); A.push([q[0] + org[0], q[1] + org[1], q[2]]); }
    const jump = this.fresh || Math.hypot(A[0][0] - p[0], A[0][1] - p[1]) > 1.2; if (jump) { this.fresh = 0; const b = sk.at(2, [0, J.chest[1], -.2]), c = sk.at(2, [0, J.chest[1], 0]), bx = b[0] - c[0], bz = b[2] - c[2]; for (let j = 0; j < NY; j++) for (let i = 0; i < NX; i++) { const k = (j * NX + i) * 3; p[k] = A[i][0] + bx * j * .06; p[k + 1] = A[i][1] - j * .1; p[k + 2] = A[i][2] + bz * j * .06; } o.set(p); }
    const N = Math.max(1, Math.min(4, Math.ceil(dt * 120))), h = dt / N, t = this.t = (this.t || 0) + dt;
    // body shapes the cloth must stay outside of
    const up = (a, d) => [a[0], a[1] + d, a[2]], cap = [[sk.at(0, J.hips), sk.at(2, up(J.neck, -.08)), .112]]; for (const [s, t] of [['L', 11], ['R', 14]]) cap.push([sk.at(t, J['th' + s]), sk.at(t + 1, J['kn' + s]), .085], [sk.at(t + 1, J['kn' + s]), sk.at(t + 2, J['an' + s]), .075]);
    const bk0 = sk.at(2, J.chest), bk1 = sk.at(2, [J.chest[0], J.chest[1], J.chest[2] - 1]), bn = [bk1[0] - bk0[0], bk1[1] - bk0[1], bk1[2] - bk0[2]];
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
  grid(org) { const p = this.p, o = this.out; for (let i = 0; i < this.n * 3; i += 3) { o[i] = p[i] - org[0]; o[i + 1] = p[i + 1] - org[1]; o[i + 2] = p[i + 2]; } return o; }
}
