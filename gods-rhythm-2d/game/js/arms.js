// What Asa carries: Teodor's staff and the weapons he finds. They are sculpts
// with colour, relief, roughness and metal (tools/bake_arms.py). y runs up the
// shaft and the hand closes at the origin.
// how each one fights. d: extra harm, r: reach, t: how long a swing takes, tip: length for the light trail
export const ARMS = {
  staff: { n: 'Teodor\u2019s staff', d: 0, r: 1, t: 1, tip: .63, c: [.45, .95, 1.15], s: 1, say: 'Quick and true. Best for keeping the beat.' },
  axe: { n: 'Woodcutter\u2019s axe', d: 1, r: 1.02, t: 1.16, tip: .60, c: [.9, .85, .7], s: .84, say: 'Splits crates and shells in one blow.' },
  blade: { n: 'The Ember Blade', d: 1, r: 1.12, t: .86, tip: .77, c: [1.2, .55, .2], s: 1.16, say: 'Fast, and its fourth strike throws fire.' },
  spear: { n: 'The Tide Spear', d: 1, r: 1.5, t: 1.02, tip: 1.05, c: [.35, 1.1, .95], s: 1.08, say: 'The longest reach of all.' },
  hammer: { n: 'The Frost Maul', d: 2, r: 1.15, t: 1.42, tip: .60, c: [.6, .95, 1.2], s: .68, say: 'Slow and mighty. The ground itself shakes.' } };
export const ORDER = ['staff', 'axe', 'blade', 'spear', 'hammer'], made = {};
// opens the packed file: points as x y z, normal, texture place
export function loadArms(bin) { const n = new Uint32Array(bin, 0, 1)[0], H = JSON.parse(new TextDecoder().decode(new Uint8Array(bin, 4, n))), at = 4 + n; for (const k in H.m) { const q = H.m[k], d = new DataView(bin, at + q.vo, q.v * 18), v = new Float32Array(q.v * 8); for (let i = 0; i < q.v; i++) { const o = i * 18, p = i * 8; for (let c = 0; c < 3; c++) { v[p + c] = d.getInt16(o + c * 2, true) / 16384; v[p + 3 + c] = d.getInt8(o + 6 + c) / 127; } v[p + 6] = d.getUint16(o + 10, true) / 65535; v[p + 7] = d.getUint16(o + 12, true) / 65535; } made[k] = { v, i: new Uint16Array(bin.slice(at + H.vb + q.io, at + H.vb + q.io + q.i * 2)) }; } }
// a weapon laid out like a piece of cloth, so that every view can draw it
export class Arm {
  constructor(n) { const s = made[n]; this.name = n; this.s = s.v; this.v = new Float32Array(s.v); this.idx = s.i; this.n = 0; this.p = this.q = []; this.A = null; }
  lay({ R, P }) { const a = this.s, v = this.v; for (let k = 0; k < a.length; k += 8) for (let i = 0; i < 3; i++) { v[k + i] = R[i * 3] * a[k] + R[i * 3 + 1] * a[k + 1] + R[i * 3 + 2] * a[k + 2] + P[i]; v[k + 3 + i] = R[i * 3] * a[k + 3] + R[i * 3 + 1] * a[k + 4] + R[i * 3 + 2] * a[k + 5]; } }
}
