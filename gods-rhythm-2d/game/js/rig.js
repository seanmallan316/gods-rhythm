// The skeleton. A pose is a flat list of numbers (hips, spine, head, hand and
// foot targets, staff). Arms and legs are solved with two-bone IK, so feet
// really plant and hands really reach. Units: 1 = 29.5 game pixels.
export const U = 29.5, BONES = 20;
export const CH = ['hy', 'hz', 'hx', 'ht', 'hr', 'sx', 'st', 'sr', 'nx', 'nt', 'nr', 'rx', 'ry', 'rz', 'lx', 'ly', 'lz', 're', 'le', 'Rz', 'Ry', 'Rp', 'Lz', 'Ly', 'Lp', 'fs', 'sa', 'sb', 'sg', 'l2', 'sk', 'rt', 'ro'];
export const C = Object.fromEntries(CH.map((n, i) => [n, i])), NC = CH.length;
export const BASE = { hy: -.012, rx: .03, ry: -.33, rz: .03, lx: .03, ly: -.33, lz: .03, fs: .01, sa: 8 };
export const pose = (...o) => { const p = new Float64Array(NC); for (const q of [BASE, ...o]) for (const k in q) p[C[k]] = q[k]; return p; };
const D = Math.PI / 180, { sin, cos, sqrt, max, min, hypot, atan2, acos } = Math;
// 3x3 matrices as 9 numbers, row major
const E = (y, x, z) => { const a = cos(y * D), b = sin(y * D), c = cos(x * D), d = sin(x * D), e = cos(z * D), f = sin(z * D); return [a * e + b * d * f, -a * f + b * d * e, b * c, c * f, c * e, -d, -b * e + a * d * f, b * f + a * d * e, a * c]; };
const mul = (A, B) => { const o = new Array(9); for (let i = 0; i < 3; i++) for (let j = 0; j < 3; j++) o[i * 3 + j] = A[i * 3] * B[j] + A[i * 3 + 1] * B[j + 3] + A[i * 3 + 2] * B[j + 6]; return o; };
export const ap = (A, v) => [A[0] * v[0] + A[1] * v[1] + A[2] * v[2], A[3] * v[0] + A[4] * v[1] + A[5] * v[2], A[6] * v[0] + A[7] * v[1] + A[8] * v[2]];
const add = (a, b, k = 1) => [a[0] + b[0] * k, a[1] + b[1] * k, a[2] + b[2] * k], dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], len = a => sqrt(dot(a, a)), nrm = a => { const l = len(a) || 1; return [a[0] / l, a[1] / l, a[2] / l]; }, cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const frame = (dir, back) => { const y = [-dir[0], -dir[1], -dir[2]], z = nrm(add(back, y, -dot(back, y))), x = cross(y, z); return [x[0], y[0], z[0], x[1], y[1], z[1], x[2], y[2], z[2]]; };
// root a, target t, lengths, pole (which way the joint bulges), s: +1 knee, -1 elbow
function ik(a, t, l0, l1, pole, s) {
  let d = add(t, a, -1), L = len(d); const m = (l0 + l1) * .998; if (L > m) { d = d.map(v => v * m / L); L = m; } if (L < .06) { d = nrm(L ? d : [0, -1, 0]).map(v => v * .06); L = .06; }
  const n = nrm(d), p = nrm(add(pole, n, -dot(pole, n))), c = max(-1, min(1, (l0 * l0 + L * L - l1 * l1) / (2 * l0 * L))), q = sqrt(1 - c * c), k = add(add(a, n, l0 * c), p, l0 * q), e = add(a, d);
  const z = p.map(v => v * s); return { k, e, A: frame(nrm(add(k, a, -1)), z), B: frame(nrm(add(e, k, -1)), z) };
}
export class Skeleton {
  constructor() { this.m = new Float32Array(BONES * 12); this.hair = [0, 0]; this.gl = 0; this.gr = 0; }
  put(b, R, pos, rest) { const m = this.m, o = b * 12; for (let i = 0; i < 3; i++) { m[o + i * 4] = R[i * 3]; m[o + i * 4 + 1] = R[i * 3 + 1]; m[o + i * 4 + 2] = R[i * 3 + 2]; m[o + i * 4 + 3] = pos[i] - (R[i * 3] * rest[0] + R[i * 3 + 1] * rest[1] + R[i * 3 + 2] * rest[2]); } }
  at(b, v) { const m = this.m, o = b * 12; return [0, 4, 8].map(i => m[o + i] * v[0] + m[o + i + 1] * v[1] + m[o + i + 2] * v[2] + m[o + i + 3]); }
  // everything comes out relative to the feet, in world axes (x right, y up, z to the viewer)
  solve(p, yaw, staff) {
    const v = n => p[C[n]], gm = min(0, this.gl, this.gr) * .8, hp = [0, .56 + v('hy') + gm, v('hz')], W = mul(E(yaw + v('ro'), 0, 0), E(0, v('rt'), 0)), pv = [0, .55 + v('hy'), 0], w0 = ap(E(yaw + v('ro'), 0, 0), pv);
    const g = q => add(ap(W, add(q, pv, -1)), w0), r = R => mul(W, R); // root space -> world
    const y1 = v('ht'), y2 = y1 + v('st'), x1 = v('hx'), x2 = x1 + v('sx'), z1 = v('hr'), z2 = z1 + v('sr'), H = E(y1, x1, z1), S = E((y1 + y2) / 2, (x1 + x2) / 2, (z1 + z2) / 2), T = E(y2, x2, z2), hd = [y2 + v('nt'), v('nx'), v('nr')], N = E((y2 + hd[0]) / 2, (x2 + hd[1]) / 2, (z2 + hd[2]) / 2), Hd = E(...hd);
    const ps = add(hp, ap(H, [0, .12, 0])), pc = add(ps, ap(S, [0, .14, 0])), pn = add(pc, ap(T, [0, .23, 0])), ph = add(pn, ap(N, [0, .03, 0]));
    this.put(0, r(H), g(hp), [0, .56, 0]); this.put(1, r(S), g(ps), [0, .68, 0]); this.put(2, r(T), g(pc), [0, .82, 0]); this.put(3, r(N), g(pn), [0, 1.05, 0]); this.put(4, r(Hd), g(ph), [0, 1.08, 0]); this.put(17, r(mul(Hd, E(0, this.hair[0], this.hair[1]))), g(add(ph, ap(Hd, [0, .1, 0]))), [0, 1.18, 0]);
    // legs
    for (const [s, n, b, gd] of [[1, 'L', 11, this.gl], [-1, 'R', 14, this.gr]]) { const hip = add(hp, ap(H, [.07 * s, -.03, 0])), pit = v(n + 'p'), foot = [s * (.08 + v('fs')), .075 + v(n + 'y') + gd + max(0, sin(pit * D)) * .07, v(n + 'z')]; const k = ik(hip, foot, .233, .228, add(ap(H, [s * .12, 0, 1]), [0, .15, 0]), 1); this.put(b, r(k.A), g(hip), [.07 * s, .53, 0]); this.put(b + 1, r(k.B), g(k.k), [.078 * s, .30, 0]); this.put(b + 2, r(E(y1 * .4 + s * 7, pit, 0)), g(k.e), [.085 * s, .075, 0]); }
    // right arm, staff, then the left arm (which may hold the staff too)
    const arm = (s, tg, el, b) => { const sh = add(pc, ap(T, [.145 * s, .11, 0])), k = ik(sh, tg(sh), .187, .165, ap(T, [s * (.25 + el), -.35 + el * .3, -1]), -1); this.put(b, r(k.A), g(sh), [.145 * s, .93, 0]); this.put(b + 1, r(k.B), g(k.k), [.158 * s, .743, 0]); this.put(b + 2, r(k.B), g(k.e), [.165 * s, .578, 0]); return k.e; };
    const rh = arm(-1, sh => add(sh, ap(T, [-v('rx'), v('ry'), v('rz')])), v('re'), 8), Q = E(v('sb'), v('sa'), 0), sd = [Q[1], Q[4], Q[7]], so = add(rh, sd, v('sg')), l2 = staff ? v('l2') : 0;
    arm(1, sh => { const a = add(sh, ap(T, [v('lx'), v('ly'), v('lz')])), b = add(rh, sd, -.17); return a.map((q, i) => q + (b[i] - q) * l2); }, v('le'), 5);
    const k = v('sk'), bk = mul(T, E(0, -6, 146)), bp = add(pc, ap(T, [.02, .0, -.15])); let R = Q, P = so; if (k > .001) { const m = Q.map((q, i) => q + (bk[i] - q) * k); let y = nrm([m[1], m[4], m[7]]); const z0 = [m[2], m[5], m[8]], z = nrm(add(z0, y, -dot(z0, y))), x = cross(y, z); R = [x[0], y[0], z[0], x[1], y[1], z[1], x[2], y[2], z[2]]; P = so.map((q, i) => q + (bp[i] - q) * k); }
    this.put(18, r(R), g(P), [0, 0, 0]); this.put(19, [1, 0, 0, 0, 1, 0, 0, 0, 1], [0, 0, 0], [0, 0, 0]); if (!staff) this.m.fill(0, 18 * 12, 19 * 12);
  }
}
// Smooth curve through key poses. rows: [time, {channel: value}]
export function keys(rows, base = {}) {
  const t = rows.map(r => r[0]), P = []; let cur = { ...base }; for (const r of rows) { cur = { ...cur, ...r[1] }; P.push(pose(cur)); } const n = t.length, out = new Float64Array(NC);
  return e => { e = max(t[0], min(t[n - 1], e)); let i = 0; while (i < n - 2 && e > t[i + 1]) i++; const h = t[i + 1] - t[i], u = (e - t[i]) / h, a = P[i], b = P[i + 1], a0 = P[max(0, i - 1)], b1 = P[min(n - 1, i + 2)], ta = t[max(0, i - 1)], tb = t[min(n - 1, i + 2)], u2 = u * u, u3 = u2 * u; for (let c = 0; c < NC; c++) { const m0 = i ? (b[c] - a0[c]) / (t[i + 1] - ta) * h * .8 : 0, m1 = i < n - 2 ? (b1[c] - a[c]) / (tb - t[i]) * h * .8 : 0; out[c] = (2 * u3 - 3 * u2 + 1) * a[c] + (u3 - 2 * u2 + u) * m0 + (3 * u2 - 2 * u3) * b[c] + (u3 - u2) * m1; } return out; };
}
