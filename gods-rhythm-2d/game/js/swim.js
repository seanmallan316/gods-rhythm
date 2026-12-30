// How Asa swims. Timing after measured swimmers:
//  front crawl     reach 40 %, pull 17 %, push 16 %, recovery 27 % of a stroke (Sanders & McCabe 2015); shoulders roll
//                  40 degrees and more, the hips less; six kicks to a stroke; a breath to the side every second stroke
//  breaststroke    hands sweep out, in, shoot forward; the kick starts from the deepest bend of the knees and ends in a long glide
//  dolphin kick    hips bend 21 degrees and stretch 11; the wave reaches the feet .1 to .15 s after the hips; 45 % is the downbeat
import { keys, C, CH, NC } from './rig.js';
const { sin, cos, PI, max, min, floor, hypot, atan2, exp } = Math, TAU = PI * 2, R2D = 180 / PI, clamp = (v, a, b) => max(a, min(b, v)), ss = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }, mix = (a, b, k) => a + (b - a) * k;
// a closed curve through key poses: the end runs into the beginning without a corner
const loop = rows => { const f = keys([...rows.slice(-2).map(([t, q]) => [t - 1, q]), ...rows, ...rows.slice(0, 2).map(([t, q]) => [t + 1, q])]); return u => f(u - floor(u)); };
// one arm of the crawl, from the shoulder, lying on the water: ry ahead, rz down into the water, rx out to the side
const CRAWL = loop([[0, { rx: .02, ry: .275, rz: -.02, re: .5 }], [.10, { rx: .005, ry: .325, rz: .045, re: .35 }], [.30, { rx: .015, ry: .338, rz: .075, re: .5 }], [.40, { rx: .075, ry: .285, rz: .155, re: 1.1 }], [.49, { rx: .06, ry: .12, rz: .255, re: 1.25 }], [.57, { rx: .0, ry: -.03, rz: .265, re: .9 }], [.66, { rx: .015, ry: -.21, rz: .19, re: .3 }], [.73, { rx: .05, ry: -.305, rz: .055, re: .15 }], [.80, { rx: .10, ry: -.21, rz: -.085, re: .7 }], [.88, { rx: .155, ry: .0, rz: -.175, re: 1.1 }], [.95, { rx: .10, ry: .185, rz: -.115, re: .9 }]]);
// both arms, both legs and the back of the breaststroke
const BREAST = loop([
  [0, { rx: -.075, ry: .338, rz: .055, re: .1, Ly: .0, Lz: -.02, Lp: 64, fs: -.015, sx: -3, hx: 0, nx: -10, hy: 0 }], [.24, { ry: .338, rz: .05, Lz: -.03, sx: -4, nx: -12 }],
  [.36, { rx: .06, ry: .315, rz: .065, re: .5, sx: -7, nx: -20 }], [.46, { rx: .165, ry: .235, rz: .10, re: 1.0, sx: -13, nx: -26, Ly: .02 }], [.55, { rx: .115, ry: .10, rz: .185, re: 1.2, sx: -20, hx: -3, nx: -26, Ly: .10, Lz: -.075, Lp: 50, fs: .01, hy: .03 }],
  [.63, { rx: -.035, ry: .055, rz: .195, re: .7, sx: -19, hx: 4, nx: -20, Ly: .235, Lz: -.055, Lp: 18, fs: .055, hy: .04 }], [.71, { rx: -.07, ry: .17, rz: .14, re: .25, sx: -8, hx: 12, nx: -8, Ly: .285, Lz: .005, Lp: -12, fs: .125, hy: .02 }],
  [.79, { rx: -.075, ry: .30, rz: .075, re: .1, sx: 4, hx: 10, nx: 2, Ly: .16, Lz: .02, Lp: 4, fs: .185, hy: -.01 }], [.86, { ry: .335, rz: .06, sx: 5, hx: 3, nx: -2, Ly: .045, Lz: .0, Lp: 34, fs: .10, hy: -.015 }], [.92, { Ly: .0, Lz: -.01, Lp: 58, fs: .01, sx: 1, hx: 0, nx: -6 }]]);
const g = (P, n) => P[C[n]];
export class Swim {
  constructor() { this.ph = 0; this.dir = 0; this.k = 0; this.key = ''; this.t = 0; this.w = 0; this.dive = 0; this.surge = 1; }
  // p: the player, U: pixels to a unit. gives [key, pose, yaw, blend time]
  pose(p, dt, U) {
    const G = p.g, sp = hypot(p.vx, p.vy) / U, surf = G.water.surfaceAt(p.x), deep = p.y - surf, up = deep < 33 && p.vy < 30, dash = p.dash > 0, fv = Math.abs(p.vx) / U; this.t += dt; const t = this.t;
    this.k += (ss(.5, 1.9, sp) - this.k) * (1 - exp(-dt * 5)); const k = this.k;
    // the body turns into its course in an arc, it never flips
    const want = up ? 84 : sp > .6 ? clamp(atan2(max(.02, fv), -p.vy / U) * R2D, 8, 172) : 24; let d = want - this.dir; if (!this.key) { this.dir = want * .5; d = 0; } this.w += (d * 26 - this.w * 9.5) * dt; this.dir += this.w * dt; const turn = clamp(this.w / 160, -1, 1);
    let key, q, hl = .2, yaw; const o = {};
    if (dash) { // dolphin kick: a wave from the chest to the toes
      key = 'dolphin'; hl = .07; yaw = 82; this.ph += dt * 2.7; const a = this.ph * TAU, S = (l, n = 1) => { const x = a - l; return sin(x + .16 * sin(x)) * n; }, hip = S(1.1); q = { rt: this.dir, sx: S(.2, -8), hx: hip > 0 ? hip * 15 : hip * 9, nx: -14 + S(-.4, 6), hy: S(1.5, .03), rx: -.075, lx: -.075, ry: .34, ly: .34, rz: .05 + S(0, .02), lz: .05 + S(0, .02), Lz: S(2.1, -.13), Rz: S(2.2, -.13), Ly: .04 + .09 * max(0, S(1.35)), Ry: .04 + .09 * max(0, S(1.45)), Lp: 66, Rp: 66, fs: -.02 }; this.surge = 1; }
    else if (up) {
      yaw = mix(44, 80, k); key = k > .35 ? 'crawl' : 'tread'; const u0 = floor(this.ph); this.ph += dt * mix(.45, .92, k); if (k > .5 && floor(this.ph * 2) !== floor((this.ph - dt * .92) * 2)) this.entry?.(floor(this.ph * 2) & 1);
      const u = this.ph, R = CRAWL(u), L = CRAWL(u + .5), ro = cos((u - .26) * TAU), br = floor(u) % 2 ? 0 : ss(.60, .74, u - floor(u)) * (1 - ss(.90, 1.02, u - floor(u))), kk = (a, l) => { const x = u * 3 * TAU + a - l; return sin(x + .35 * cos(x)); }, side = a => [-.02 + kk(a, 0) * .072, .015 + .045 * max(0, kk(a, 1.5)), 60 - 8 * kk(a, .6)], A = side(0), B = side(PI);
      this.surge = 1 + .13 * cos((u * 2 - 1.18) * TAU); const cr = { rt: this.dir - 2 + 2.5 * cos(u * 2 * TAU), hx: -2, hy: .035, ht: -ro * 24, st: -ro * 20, sx: -7, nx: -22 - br * 4, nt: ro * 38 - br * 52, nr: br * 8, rx: g(R, 'rx'), ry: g(R, 'ry'), rz: g(R, 'rz'), re: g(R, 're'), lx: g(L, 'rx'), ly: g(L, 'ry'), lz: g(L, 'rz'), le: g(L, 're'), Lz: A[0], Ly: A[1], Lp: A[2], Rz: B[0], Ry: B[1], Rp: B[2], fs: -.005 };
      // treading: the legs beat eggs in opposite circles, the hands scull flat eights
      const e = t * 5.4, s = t * 3.3, tr = { rt: 7 + 2.5 * sin(t * 1.1), hy: -.012 + .018 * sin(t * 1.65), hx: 7, sx: 1 + 2 * sin(t * 1.65), sr: 2 * sin(t * .9), hr: -2 * sin(t * .9), nx: -9 + 2 * sin(t * .7), nt: 9 * sin(t * .43), rx: .205 + .075 * cos(s), rz: .135 + .035 * sin(s * 2), ry: -.095 + .022 * sin(s + .8), re: .7, lx: .205 + .075 * cos(s + .5), lz: .135 + .035 * sin(s * 2 + 1), ly: -.095 + .022 * sin(s + 1.3), le: .7, Lz: .09 + .085 * sin(e), Ly: .13 + .045 * cos(e), Lp: 22 - 20 * sin(e + .6), Rz: .09 + .085 * sin(e + PI), Ry: .13 + .045 * cos(e + PI), Rp: 22 - 20 * sin(e + PI + .6), fs: .085 + .03 * cos(e * 2) };
      q = {}; const w = ss(.12, .8, k); for (const c in { ...cr, ...tr }) q[c] = mix(tr[c] ?? 0, cr[c] ?? 0, w); }
    else {
      const go = k > .3; key = go ? 'breast' : 'hover'; yaw = mix(50, 80, k); const u1 = this.ph - floor(this.ph); this.ph += dt * mix(.40, .74, k) * (u1 < .25 ? .85 : 1.06); const u = this.ph - floor(this.ph), B = BREAST(u), v = n => g(B, n); this.surge = 1 + .42 * ss(.74, .86, u) * (1 - ss(.86, 1.05, u)) + .42 * (1 - ss(-.02, .30, u)) + .14 * ss(.44, .58, u) * (1 - ss(.58, .7, u)) - .30 * ss(.56, .70, u) * (1 - ss(.72, .80, u)) - .12;
      const fl = sin(t * 9) * .02 * (1 - ss(.24, .34, u)), br = { rt: this.dir, hx: v('hx') + turn * -9, sx: v('sx') + turn * -12, nx: v('nx') - turn * 16, hy: v('hy'), rx: v('rx'), ry: v('ry'), rz: v('rz'), re: v('re'), lx: v('rx'), ly: v('ry'), lz: v('rz') + .004, le: v('re'), Lz: v('Lz') + fl, Ly: v('Ly'), Lp: v('Lp'), Rz: v('Lz') - fl, Ry: v('Ly'), Rp: v('Lp'), fs: v('fs'), ht: 3 * sin(t * .9), st: -2 * sin(t * .9) };
      // hanging in the water: everything drifts a little after everything else
      const s = t * 1.9, e = t * 1.6, hv = { rt: this.dir + 3 * sin(t * .8), hy: .02 * sin(t * .95), hx: 8, sx: 4 + 3 * sin(t * .95 - .6), nx: -16 + 3 * sin(t * .7), nt: 10 * sin(t * .37), hr: 3 * sin(t * .6), sr: -3 * sin(t * .6), rx: .20 + .07 * cos(s), rz: .10 + .04 * sin(s * 2), ry: -.02 + .05 * sin(s - .9), re: .8, lx: .20 + .07 * cos(s + .8), lz: .10 + .04 * sin(s * 2 + 1.1), ly: -.02 + .05 * sin(s - .3), le: .8, Lz: -.02 + .085 * sin(e), Ly: .07 + .035 * cos(e), Lp: 44 - 10 * sin(e + .7), Rz: -.02 + .085 * sin(e + 2.7), Ry: .09 + .035 * cos(e + 2.7), Rp: 44 - 10 * sin(e + 3.4), fs: .035 };
      q = {}; const w = ss(.08, .7, k); for (const c in { ...br, ...hv }) q[c] = mix(hv[c] ?? 0, br[c] ?? 0, w); if (u < .62 && u + dt * .8 >= .62 && go) this.breath?.(); }
    // going under: a pike at the hips, the legs follow over the top
    if (this.key && (this.key === 'crawl' || this.key === 'tread') && key !== this.key && !up) this.dive = 1; this.dive *= exp(-dt * 3.2); if (this.dive > .02 && !up) { const a = sin(min(1, (1 - this.dive) * 1.5) * PI); q.hx = (q.hx || 0) + 38 * a; q.sx = (q.sx || 0) + 16 * a; }
    this.key = key; return [key, q, yaw, hl];
  }
}
