// What Asa can carry besides Teodor's staff. Each is modelled round the grip:
// y runs up the shaft, the hand closes at the origin.
const { sin, cos, PI, hypot, min, max } = Math, TAU = PI * 2;
// colours: [r, g, b, glow]. Kept in step with the list in shaders3d.js (arm colours)
export const PAL = [[.74, .78, .86, 0], [.90, .62, .24, 0], [.40, .23, .13, 0], [1.0, .42, .12, 1], [.55, .92, 1.0, 1], [.52, .34, .20, 0], [.26, .26, .31, 0], [.25, .95, .80, 1], [.62, .40, .22, 0]];
const S = 0, G = 1, L = 2, EM = 3, IC = 4, W = 5, K = 6, TI = 7, BZ = 8;
class Forge {
  constructor() { this.v = []; this.i = []; }
  p(x, y, z, a, b, c, k) { const l = hypot(a, b, c) || 1; this.v.push(x, y, z, a / l, b / l, c / l, (k + .5) / 16, 0); return this.v.length / 8 - 1; }
  tri(a, b, c, k) { const u = b.map((q, i) => q - a[i]), w = c.map((q, i) => q - a[i]), n = [u[1] * w[2] - u[2] * w[1], u[2] * w[0] - u[0] * w[2], u[0] * w[1] - u[1] * w[0]]; this.i.push(...[a, b, c].map(q => this.p(...q, ...n, k))); }
  quad(a, b, c, d, k) { this.tri(a, b, c, k); this.tri(a, c, d, k); }
  // turned part: [radius, y, colour]
  turn(P, seg = 12, sx = 1, sz = 1, o = [0, 0, 0]) { const st = this.v.length / 8; P.forEach((p, j) => { const a = P[max(0, j - 1)], b = P[min(P.length - 1, j + 1)], dr = b[0] - a[0], dy = b[1] - a[1]; for (let i = 0; i <= seg; i++) { const w = i / seg * TAU; this.p(o[0] + cos(w) * p[0] * sx, o[1] + p[1], o[2] + sin(w) * p[0] * sz, cos(w) * dy / sx, -dr, sin(w) * dy / sz, p[2]); } }); for (let j = 0; j < P.length - 1; j++) for (let i = 0; i < seg; i++) { const a = st + j * (seg + 1) + i; this.i.push(a, a + seg + 1, a + 1, a + 1, a + seg + 1, a + seg + 2); } }
  // a flat blade with a ridge: outline [y, left, right] and half thickness at the middle
  edge(P, th, k, k2 = k) { for (let j = 0; j < P.length - 1; j++) { const [y0, l0, r0, t0 = 1] = P[j], [y1, l1, r1, t1 = 1] = P[j + 1], m0 = (l0 + r0) / 2, m1 = (l1 + r1) / 2; for (const s of [1, -1]) { const A = [m0, y0, s * th * t0], B = [m1, y1, s * th * t1]; const q = s > 0 ? [[l0, y0, 0], A, B, [l1, y1, 0]] : [A, [l0, y0, 0], [l1, y1, 0], B], w = s > 0 ? [A, [r0, y0, 0], [r1, y1, 0], B] : [[r0, y0, 0], A, B, [r1, y1, 0]]; this.quad(...q, k); this.quad(...w, k2); } } }
  box(x, y, z, w, h, d, k) { const q = (a, b, c) => [x + a * w / 2, y + b * h / 2, z + c * d / 2]; for (const [a, b, c, e] of [[[-1, -1, 1], [1, -1, 1], [1, 1, 1], [-1, 1, 1]], [[1, -1, -1], [-1, -1, -1], [-1, 1, -1], [1, 1, -1]], [[1, -1, 1], [1, -1, -1], [1, 1, -1], [1, 1, 1]], [[-1, -1, -1], [-1, -1, 1], [-1, 1, 1], [-1, 1, -1]], [[-1, 1, 1], [1, 1, 1], [1, 1, -1], [-1, 1, -1]], [[-1, -1, -1], [1, -1, -1], [1, -1, 1], [-1, -1, 1]]]) this.quad(q(...a), q(...b), q(...c), q(...e), k); }
}
const grip = (f, y0, y1, r, k = L) => { const n = 9, P = []; for (let i = 0; i <= n; i++) { const y = y0 + (y1 - y0) * i / n; P.push([r * (i & 1 ? 1.1 : .94), y, k]); } f.turn(P, 10); };
const SHAPE = {
  blade: f => { f.turn([[.001, -.150, G], [.026, -.140, G], [.030, -.120, G], [.018, -.100, G], [.012, -.090, G]], 12); f.turn([[.012, -.135, EM], [.013, -.120, EM]], 10, 1, 2.5); grip(f, -.09, .065, .0135); f.turn([[.02, .062, G], [.026, .074, G], [.02, .09, G]], 12, 1, .8); for (const s of [-1, 1]) { f.edge([[.060, s > 0 ? .01 : -.10, s > 0 ? .10 : -.01], [.088, s > 0 ? .01 : -.125, s > 0 ? .125 : -.01], [.108, s > 0 ? .10 : -.128, s > 0 ? .128 : -.10]], .013, G); } f.edge([[.085, -.034, .034], [.16, -.030, .030], [.44, -.033, .033], [.62, -.030, .030], [.72, -.017, .017], [.80, -.001, .001, .1]], .0095, S); f.edge([[.10, -.0075, .0075], [.58, -.006, .006], [.64, -.001, .001]], .0125, EM); },
  axe: f => { f.turn([[.001, -.30, K], [.019, -.295, K], [.019, -.26, K]], 10); f.turn([[.0135, -.26, W], [.0125, .10, W], [.0135, .40, W], [.012, .52, W]], 9); grip(f, -.09, .09, .0145); f.turn([[.021, .37, K], [.024, .40, K], [.024, .48, K], [.019, .52, K], [.001, .53, K]], 10); f.edge([[.300, .150, .205, .1], [.340, .070, .222, .5], [.385, .018, .222, 1], [.440, .014, .228, 1], [.500, .040, .222, .6], [.560, .120, .200, .1]], .017, K, S); f.edge([[.400, -.085, -.018, .9], [.440, -.120, -.016, 1], [.475, -.085, -.018, .9]], .016, K); f.turn([[.004, .425, G], [.012, .43, G], [.004, .436, G]], 10, 1, 2.6); },
  spear: f => { f.turn([[.001, -.66, S], [.016, -.60, S], [.017, -.56, BZ], [.0125, -.54, W], [.0115, .0, W], [.0125, .58, W]], 9); grip(f, -.10, .10, .0135); for (const y of [.46, .52]) f.turn([[.0125, y - .012, BZ], [.019, y, BZ], [.0125, y + .012, BZ]], 10); f.turn([[.015, .57, BZ], [.022, .60, BZ], [.014, .64, BZ]], 10); f.edge([[.62, -.016, .016], [.67, -.050, .050], [.74, -.044, .044], [.86, -.022, .022], [.96, -.001, .001, .1]], .013, S); f.edge([[.65, -.008, .008], [.86, -.005, .005], [.90, -.001, .001]], .016, TI); for (const s of [-1, 1]) f.edge([[.60, s > 0 ? .012 : -.05, s > 0 ? .05 : -.012], [.66, s > 0 ? .070 : -.095, s > 0 ? .095 : -.070], [.73, s > 0 ? .086 : -.092, s > 0 ? .092 : -.086, .1]], .010, S); for (let i = 0; i < 3; i++) f.turn([[.004, .50 - i * .05, TI], [.009, .49 - i * .05, TI], [.003, .44 - i * .05, TI]], 6, 1, 1, [.020 + i * .004, 0, .008 * (i - 1)]); },
  hammer: f => { f.turn([[.001, -.34, G], [.024, -.325, G], [.022, -.30, K]], 10); f.turn([[.0165, -.30, W], [.015, .10, W], [.017, .40, W]], 9); grip(f, -.10, .10, .017); grip(f, -.26, -.16, .017); f.box(0, .46, 0, .30, .17, .17, K); for (const s of [-1, 1]) { f.box(s * .165, .46, 0, .045, .205, .205, S); f.box(s * .105, .46, 0, .018, .182, .182, G); f.edge([[.40, s * .19 - .001, s * .19 + .001], [.52, s * .19 - .001, s * .19 + .001]], .05, IC); } f.box(0, .46, 0, .06, .19, .19, G); f.turn([[.001, .54, IC], [.026, .555, IC], [.020, .59, IC], [.001, .62, IC]], 6); for (const s of [-1, 1]) { const z = s * .087; f.tri([-.05, .44, z], [0, .42, z * 1.02], [.012, .47, z * 1.03], IC); f.tri([.05, .48, z], [0, .50, z * 1.02], [-.012, .45, z * 1.03], IC); } },
};
// how each one fights. d: extra harm, r: reach, t: how long a swing takes, tip: length for the light trail
export const ARMS = {
  staff: { n: 'Teodor\u2019s staff', d: 0, r: 1, t: 1, tip: .63, c: [.45, .95, 1.15], s: 1, say: 'Quick and true. Best for keeping the beat.' },
  axe: { n: 'Woodcutter\u2019s axe', d: 1, r: 1.02, t: 1.16, tip: .52, c: [.9, .85, .7], s: .84, say: 'Splits crates and shells in one blow.' },
  blade: { n: 'The Ember Blade', d: 1, r: 1.12, t: .86, tip: .80, c: [1.2, .55, .2], s: 1.16, say: 'Fast, and its fourth strike throws fire.' },
  spear: { n: 'The Tide Spear', d: 1, r: 1.5, t: 1.02, tip: .96, c: [.35, 1.1, .95], s: 1.08, say: 'The longest reach of all.' },
  hammer: { n: 'The Frost Maul', d: 2, r: 1.15, t: 1.42, tip: .55, c: [.6, .95, 1.2], s: .68, say: 'Slow and mighty. The ground itself shakes.' } };
export const ORDER = ['staff', 'axe', 'blade', 'spear', 'hammer'], made = {};
export const shape = n => made[n] ||= (() => { const f = new Forge(); SHAPE[n](f); return { v: new Float32Array(f.v), i: f.i }; })();
// the weapon in his hand, laid out like a piece of cloth so that every view can draw it
export class Arm {
  constructor(n) { const s = shape(n); this.name = n; this.s = s.v; this.v = new Float32Array(s.v); this.idx = s.i; this.n = 0; this.p = this.q = []; this.A = null; }
  lay({ R, P }) { const a = this.s, v = this.v; for (let k = 0; k < a.length; k += 8) for (let i = 0; i < 3; i++) { v[k + i] = R[i * 3] * a[k] + R[i * 3 + 1] * a[k + 1] + R[i * 3 + 2] * a[k + 2] + P[i]; v[k + 3 + i] = R[i * 3] * a[k + 3] + R[i * 3 + 1] * a[k + 4] + R[i * 3 + 2] * a[k + 5]; } }
}
