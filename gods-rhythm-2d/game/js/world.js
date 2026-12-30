// The world: one long side-on strip holding every place from the original
// game, from the North Woods to the Silent Organ. Solid ground is a 1-pixel
// material map, so slopes, caves and walls all collide exactly as drawn.
import { ROOMS } from './rooms.js';
export const M = { SAND: 1, SOIL: 2, ROCK: 3, BRICK: 4, SNOW: 5, ICE: 6, RUIN: 8, DARK: 9 }, SEA = 600;
export function rng(s) { return () => { s |= 0; s = s + 0x6D2B79F5 | 0; let t = Math.imul(s ^ s >>> 15, 1 | s); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
const hx = s => [parseInt(s.slice(1, 3), 16), parseInt(s.slice(3, 5), 16), parseInt(s.slice(5, 7), 16)], R = (...a) => a.map(hx);
const RAMP = {
  1: R('#5a3a28', '#74502f', '#8a6239', '#9c7445', '#b28b58', '#cfae7c', '#ecd6ab'), 2: R('#2c1d19', '#402a20', '#563927', '#6d4a30', '#83603e', '#9c7a50', '#b59567'),
  3: R('#1f1a1c', '#322a29', '#463b37', '#5b4e46', '#72645a', '#8d7f71', '#aa9d8b'), 4: R('#1d1c26', '#2a2935', '#393845', '#494856', '#5b5967', '#706e7a', '#8a8892'),
  5: R('#7f9ac0', '#9bb4d3', '#b7cde3', '#d0e0ef', '#e4eef8', '#f4f9fd', '#ffffff'), 6: R('#356ea8', '#4f8fc8', '#73b0df', '#9acdf0', '#bfe3f9', '#dcf2fd', '#ffffff'),
  8: R('#26383b', '#34494a', '#465d5a', '#5b746c', '#748c7f', '#92a794', '#b5c4ad'), 9: R('#14131b', '#1e1c28', '#2a2836', '#383547', '#484459', '#5d586e', '#787289'), g: R('#17351f', '#1f4c27', '#2f6d2f', '#4a9236', '#74b642', '#a3d65b', '#d0ee8a'),
};
export const REG = [ // x where it ends, name, silence flag that lifts it, biome
  [2000, 'The North Woods', 'warden', 'woods'], [3300, 'The Singing Meadow', 'stone', 'meadow'], [4230, 'Asa\u2019s Village', 'stone', 'village'], [4900, 'The East Dock', 'stone', 'beach'], [7450, 'The Open Sea', 'moralith', 'sea'], [8800, 'Shrine Isle', 'elder', 'isle'], [9800, 'The Storm Wall', 'still', 'sea'], [11700, 'Frostcrown Isles', 'rimewing', 'snow'], [12050, 'The Grey Water', 'jar', 'sea'], [13500, 'The Hush Fortress', 'jar', 'fort'], [13950, 'The Last Mile', 'maestro', 'sea'], [15000, 'The Silent Organ', 'maestro', 'organ']];
export class World {
  constructor() {
    this.W = 15000; this.H = 1120; this.m = new Uint8Array(this.W * this.H); this.C = 128; this.chunks = new Map(); this.r = rng(77); this.tiles();
    this.P = [[0, 260], [90, 280], [130, 470], [300, 478], [450, 470], [920, 470], [1050, 452], [1180, 460], [1420, 462], [1600, 420], [1760, 400], [1950, 432], [2120, 470], [2300, 452], [2480, 424], [2620, 424], [2780, 452], [2960, 470], [3180, 474], [3420, 498], [3650, 506], [3950, 504], [4180, 508], [4320, 540], [4560, 598], [4720, 660],
      [4900, 730], [5250, 850], [5560, 945], [6600, 975], [6780, 900], [7060, 940], [7360, 780], [7560, 655], [7720, 616], [7830, 586], [8020, 516], [8220, 474], [8420, 476], [8580, 560], [8720, 655], [8900, 800], [9300, 880], [9650, 780], [9850, 655], [9990, 574], [10200, 512], [10370, 494], [10420, 520], [10500, 640], [10620, 640], [10700, 520], [10740, 492], [10900, 436], [11060, 366], [11230, 366], [11400, 440], [11560, 580], [11650, 660], [11850, 780], [12080, 660], [12200, 575], [12320, 540], [13260, 540], [13340, 580], [13430, 660], [13600, 800], [13900, 740], [14020, 650], [14100, 560], [14220, 520], [14340, 480], [14960, 480], [15000, 480]];
    this.pools = [{ x0: 4400, x1: 10100, y: SEA, b: 1120 }, { x0: 10380, x1: 10730, y: 508, b: 700, calm: true }, { x0: 11480, x1: 12290, y: SEA, b: 1120 }, { x0: 13320, x1: 14120, y: SEA, b: 1120 }, { x0: 1560, x1: 1900, y: 748, b: 860, calm: true }];
    this.plats = []; this.ladders = []; this.backs = []; this.fronts = []; this.lamps = [];
    this.build(); this.decorate(); this.halls();
  }
  // rooms behind doors: hollows in the deep rock, with their floors, lofts and ladders
  halls() {
    for (const R of ROOMS) { const y0 = R.y - R.h; for (let y = y0; y < R.y; y++) this.m.fill(131, y * this.W + R.x0, y * this.W + R.x0 + R.w); for (let y = R.y; y < R.y + 8 && y < this.H; y++) this.m.fill(3, y * this.W + R.x0 - 8, y * this.W + R.x0 + R.w + 8); for (const [a, b, h] of R.plats) { const L = R.ladders.filter(l => l[1] === h).map(l => l[0]), lo = Math.min(a, ...L.filter(x => x < a && a - x < 14).map(x => x - 6)), hi = Math.max(b, ...L.filter(x => x > b && x - b < 14).map(x => x + 6)); this.plats.push({ x0: R.x0 + lo, x1: R.x0 + hi, y: R.y - h, hide: 1, in: R.id }); } for (const [x, h] of R.ladders) this.ladders.push({ x: R.x0 + x, y0: R.y - h, y1: R.y, hide: 1, in: R.id });
      const clr = R.house ? 66 : R.arch ? 30 : 0, cx = R.house ? R.door + 15 : R.door; if (clr) for (const k of ['backs', 'fronts']) this[k] = this[k].filter(d => !(/tree|pine|palm|bush|rock|grass|column/.test(d.n) && Math.abs(d.x - cx) < clr)); if (R.house) { this.plant(R.house, cx); this.lamps.push([cx + 15, this.groundAt(cx) - 22, .9, .62, .3]); } }
    this.backs.sort((a, b) => a.x - b.x);
  }
  biome(x) { return this.region(x)[3]; } region(x) { for (const r of REG) if (x < r[0]) return r; return REG[REG.length - 1]; }
  prof(x) { const P = this.P; let i = 1; while (i < P.length - 1 && P[i][0] < x) i++; const [a, b] = P[i - 1], [c, d] = P[i]; let t = Math.max(0, Math.min(1, (x - a) / (c - a))); t = t * t * (3 - 2 * t) * .55 + t * .45; return b + (d - b) * t; }
  groundAt(x) { return this.g[Math.max(0, Math.min(this.W - 1, x | 0))]; }
  mat(x, y) { x |= 0; y |= 0; if (x < 0 || x >= this.W || y >= this.H) return 3; if (y < 0) return 0; return this.m[y * this.W + x]; }
  solid(x, y) { const v = this.mat(x, y); return v > 0 && v < 128; }
  roofed(x, y) { return this.top[Math.max(0, Math.min(this.W - 1, x | 0))] < y; }
  tile(f) { const S = 256, n = f, g = new Float32Array(n * n), a = new Float32Array(S * S); for (let i = 0; i < n * n; i++) g[i] = this.r(); const c = S / n; for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) { const i = x / c | 0, j = y / c | 0; let u = x / c - i, v = y / c - j; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); const q = (p, r) => g[(r % n) * n + p % n]; a[y * S + x] = (q(i, j) * (1 - u) + q(i + 1, j) * u) * (1 - v) + (q(i, j + 1) * (1 - u) + q(i + 1, j + 1) * u) * v; } return a; }
  tiles() { this.n1 = this.tile(8); this.n2 = this.tile(26); this.n3 = this.tile(64); this.n4 = this.tile(256); this.n5 = this.tile(5);
    // cobbles: distance to the edge between rounded stones, plus a shade per stone
    const S = 256, n = 18, px = [], c = S / n; for (let i = 0; i < n * n; i++) px.push([this.r() * .8 + .1, this.r() * .8 + .1, this.r()]); this.cob = new Float32Array(S * S); this.cobS = new Float32Array(S * S);
    for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) { const gx = x / c, gy = y / c * 1.25 % n; let a = 9, b = 9, s = 0, dy = 0; for (let j = -1; j <= 1; j++) for (let i = -1; i <= 1; i++) { const u = Math.floor(gx) + i, v = Math.floor(gy) + j, p = px[((v % n + n) % n) * n + (u % n + n) % n], d = Math.hypot(u + p[0] - gx, v + p[1] - gy); if (d < a) { b = a; a = d; s = p[2]; dy = v + p[1] - gy; } else if (d < b) b = d; } this.cob[y * S + x] = b - a; this.cobS[y * S + x] = s * .6 + dy * .55; } }
  T(a, x, y) { return a[(y & 255) << 8 | (x & 255)]; }
  rect(x, y, w, h, v) { if (h < 900 && w > 0) (this.slabs ||= []).push([x, y, w, h, v]); for (let j = Math.max(0, y | 0); j < y + h && j < this.H; j++) this.m.fill(v, j * this.W + (x | 0), j * this.W + ((x + w) | 0)); }
  carve(pts, r, v = 128 + 3) {
    for (let k = 1; k < pts.length; k++) { const [ax, ay, ar = r] = pts[k - 1], [bx, by, br = r] = pts[k], L = Math.hypot(bx - ax, by - ay), n = Math.ceil(L / 6); for (let s = 0; s <= n; s++) { const t = s / n, x = ax + (bx - ax) * t, y = ay + (by - ay) * t, q = ar + (br - ar) * t; for (let j = -q - 6 | 0; j <= q + 6; j++) for (let i = -q - 6 | 0; i <= q + 6; i++) { const X = x + i | 0, Y = y + j | 0; if (X < 4 || Y < 0 || X >= this.W || Y >= this.H - 8) continue; const e = (this.T(this.n2, X, Y) - .5) * 14; if (i * i + j * j < (q + e) * (q + e)) { const o = Y * this.W + X; if (this.m[o] && this.m[o] < 128) this.m[o] = v; } } } }
  }
  build() {
    const { W, H, m } = this; this.g = new Int16Array(W); this.top = new Int16Array(W).fill(H);
    for (let x = 0; x < W; x++) {
      const b = this.biome(x), rough = { sea: 5, fort: 3, organ: 0, snow: 3, beach: 2.5 }[b] ?? 4; let y = this.prof(x) + (this.n1[(x >> 1 & 255)] - .5) * rough * 1.6 + (this.n2[(256 * 9) + (x & 255)] - .5) * rough;
      if ((x > 440 && x < 930) || x > 14330) y = this.prof(x); if (x > 3596 && x < 3790) y = 505; y = Math.round(y); this.g[x] = y; const sandy = y > 545 || b === 'sea', cap = b === 'fort' ? 3 : b === 'organ' ? 9 : b === 'snow' ? 5 : sandy ? 1 : 2;
      const th = (cap < 3 ? 90 + 80 * Math.max(0, Math.min(1, (y - 500) / 90)) : { 5: 34, 3: 999, 9: 999 }[cap]) + (this.n1[(256 * 40) + ((x >> 1) & 255)] - .5) * 60;
      const mix = cap < 3 && b !== 'sea' && y > 515 && y < 580; for (let j = y; j < H; j++) m[j * W + x] = j - y < th ? (mix ? (y - 545 + (this.n2[((j & 255) << 8) | (x & 255)] - .5) * 34 + (j - y) * .22 > 0 ? 1 : 2) : cap) : 3;
    }
    // Echo Cave, under the rocky rise between the woods and the meadow
    this.carve([[2060, 440, 16], [2010, 520, 24], [1960, 610, 30], [1880, 680, 40], [1740, 700, 56], [1620, 690, 40], [1540, 620, 30], [1470, 560, 26], [1400, 500, 22], [1340, 446, 16]], 30); this.carve([[1650, 740, 34], [1730, 780, 48], [1830, 770, 40]], 40); this.carve([[1740, 640, 30], [1720, 560, 34]], 30);
    // ways out of the cave, and planks across its two mouths (Down + Jump drops through)
    this.carve([[1835, 768], [1890, 722], [1935, 672], [1972, 640], [2004, 606]], 30);
    for (const [x, y1] of [[2000, 630], [1430, 545]]) { this.carve([[x, this.g[x] - 6, 15], [x, y1 - 20, 15]], 15); let b = y1 - 20; while (!this.solid(x, b) && b < 760) b++; while (!this.solid(x - 6, b) || !this.solid(x + 6, b)) { if (++b > 700) break; } this.ladders.push({ x, y0: this.g[x], y1: b }); }
    for (const [a, b] of [[1280, 1480], [1940, 2130]]) for (let x = a; x < b; x++) if (!this.solid(x, this.g[x] + 3)) { const x0 = x; while (x < b && x - x0 < 30 && !this.solid(x, this.g[x] + 3)) x++; this.plats.push({ x0: x0 - 3, x1: x + 3, y: Math.round((this.g[x0] + this.g[x]) / 2) }); }
    // The Drowned Choir: a sunken hall of pillars and bells
    this.rect(5720, 948, 760, 16, 8); for (const [x, h] of [[5760, 110], [5900, 150], [6060, 180], [6220, 180], [6360, 120]]) { this.rect(x, 948 - h, 14, h, 8); } this.rect(5890, 790, 190, 10, 8); this.rect(6215, 762, 160, 10, 8);
    // Shrine Isle pillar (Song of Roots grows a vine up it)
    this.rect(8300, 330, 62, 160, 3); this.carve([[8300, 326, 5], [8362, 328, 5]], 5, 0);
    // Frozen lake lid with Neve's window, and the ice gate past the peak
    this.rect(10395, 500, 120, 9, 6); this.rect(10590, 500, 130, 9, 6); this.rect(11240, 236, 22, 140, 6);
    // Hush Fortress: a keep of three floors
    const B = 4, bw = 128 + 4; this.rect(12580, 288, 600, 256, bw); this.rect(12580, 288, 14, 202, B); this.rect(13166, 288, 14, 256, B);
    this.rect(12580, 460, 510, 10, B); this.rect(13130, 460, 50, 10, B); this.rect(12580, 376, 46, 10, B); this.rect(12666, 376, 514, 10, B); this.rect(12580, 288, 510, 12, B); this.rect(13130, 288, 50, 12, B); this.rect(12580, 536, 600, 14, B);
    for (let i = 0; i < 25; i++) this.rect(12580 + i * 24, 280, 13, 8, B); this.rect(12420, 490, 34, 54, B); for (let i = 0; i < 3; i++) this.rect(12416 + i * 14, 482, 9, 8, B);
    this.ladders.push({ x: 13110, y0: 460, y1: 536 }, { x: 12646, y0: 376, y1: 460 }, { x: 13110, y0: 288, y1: 376 });
    // Organ stair: solid dark steps
    for (let i = 0; i < 8; i++) this.rect(14150 + i * 24, 560 - i * 10, 24 * (9 - i), 60, 9);
    // Lookout tower
    this.tower = { x: 4080, y: this.g[4080] }; const ty = this.tower.y - 160; this.plats.push({ x0: 4046, x1: 4114, y: ty }); this.ladders.push({ x: 4080, y0: ty - 2, y1: this.tower.y });
    // Docks
    this.plats.push({ x0: 13088, x1: 13132, y: 460 }, { x0: 12624, x1: 12668, y: 376 }, { x0: 13088, x1: 13132, y: 288 });
    this.docks = [{ x0: 4540, x1: 4780, y: 584, d: 1, boat: 4850 }, { x0: 7470, x1: 7640, y: 584, d: -1, boat: 7400 }, { x0: 8610, x1: 8800, y: 584, d: 1, boat: 8870 }, { x0: 9760, x1: 9930, y: 584, d: -1, boat: 9690 }, { x0: 11560, x1: 11730, y: 584, d: 1, boat: 11800 }, { x0: 12010, x1: 12160, y: 584, d: -1, boat: 11940 }, { x0: 13350, x1: 13500, y: 584, d: 1, boat: 13570 }, { x0: 13960, x1: 14080, y: 584, d: -1, boat: 13890 }];
    for (const d of this.docks) { if (d.d > 0) while (d.x0 > 0 && this.groundAt(d.x0) > d.y - 1) d.x0--; else while (d.x1 < this.W - 2 && this.groundAt(d.x1) > d.y - 1) d.x1++; this.plats.push({ x0: d.x0, x1: d.x1, y: d.y, dock: d }); }
    this.plats.push({ x0: 1690, x1: 1770, y: 590 }, { x0: 12480, x1: 12540, y: 470 }, { x0: 10960, x1: 11010, y: 330 });
    for (let x = 0; x < W; x++) this.retop(x);
  }
  retop(x) { let y = 0; while (y < this.H && !this.m[y * this.W + x]) y++; this.top[x] = y; }
  dirty(x0, y0, x1, y1) { const C = this.C; for (const [k, c] of this.chunks) if (c.x * C < x1 && (c.x + 1) * C > x0 && c.y * C < y1 && (c.y + 1) * C > y0) this.chunks.delete(k); for (let x = x0; x < x1; x++) this.retop(x); }
  plant(n, x, o = {}) { (o.front ? this.fronts : this.backs).push({ n, x, y: o.y ?? this.groundAt(x) + 1, f: !!o.flip, a: o.a || 0, k: o.k, c: o.c, l: o.l }); }
  decorate() {
    const r = this.r, pick = a => a[r() * a.length | 0], clear = [[3130, 3300], [400, 960], [2440, 2660], [4020, 4140], [1310, 1400], [2010, 2120], [8280, 8380], [2990, 3110]]; const ok = x => !clear.some(c => x > c[0] && x < c[1]);
    for (let x = 150; x < 4300; x += 26 + r() * 44) { const b = this.biome(x); if (!ok(x)) continue; const wood = b === 'woods', v = b === 'village'; if (r() < (wood ? .85 : v ? .12 : .32)) this.plant(wood ? pick(['pine0', 'pine1', 'pine2', 'tree2', 'pine1']) : pick(['tree0', 'tree1', 'tree4', 'tree3']), x, { flip: r() < .5 }); if (r() < .5) this.plant('bush' + (r() * 4 | 0), x + r() * 20, { flip: r() < .5 }); }
    for (let x = 140; x < 4480; x += 9 + r() * 15) { const w = this.groundAt(x) > 548; if (!w && !(x > 2030 && x < 2090) && !(x > 1320 && x < 1364)) this.plant(w ? 'grass3' : pick(['grass0', 'grass1', 'grass0', 'grass2']), x, { front: r() < .55, a: 5, k: x }); }
    for (let x = 3190; x < 3290; x += 6) this.plant('grass2', x, { front: r() < .7, a: 5, k: x });
    for (const [n, x] of [['house0', 3500], ['house2', 3690], ['house1', 3890]]) this.plant(n, x); this.plant('songtree', 3370, { y: this.groundAt(3370) + 5 }); this.plant('fence', 3585); this.plant('fence', 3795); this.plant('fence', 3985); this.plant('sign', 4160); this.plant('sign', 2130, { flip: true });
    for (const x of [3440, 3600, 3830, 4000, 4500]) { this.plant('lamp', x); this.lamps.push([x + 6, this.groundAt(x) - 38, 1.15, .78, .4]); } for (const [n, x] of [['house0', 3509], ['house2', 3705], ['house1', 3880]]) this.lamps.push([x, this.groundAt(x) - 22, .9, .62, .3]);
    this.plant('tower', 4080); this.plant('crate', 4456); this.plant('crate', 4478); this.plant('crate', 4466, { y: this.groundAt(4466) - 18 });
    for (const [n, x] of [['palm0', 4270], ['palm1', 4350], ['palm0', 4420], ['palm1', 4230]]) this.plant(n, x, { flip: r() < .5 });
    // under the sea
    for (let x = 4640; x < 9960; x += 14 + r() * 30) { const y = this.groundAt(x); if (y < 612 || (x > 5710 && x < 6490)) continue; const q = r(), d = y - SEA; if (q < .34) { const ci = r() * 3 | 0; this.plant('coralfan' + ci, x, { front: r() < .3 }); if (d > 90) this.lamps.push([x, y - 14, ...(ci === 1 ? [.35, .4, 1.2] : [1.1, .3, .95]), 3]); } else if (q < .6) { if (d > 110 && r() < .6) this.lamps.push([x, y - 9, .95, .7, .25, 3]); this.plant('corallump' + (r() * 3 | 0), x, { front: r() < .4 }); } else if (q < .85) this.plant(d > 90 ? pick(['kelp1', 'kelp2']) : 'kelp0', x, { a: 3, k: x * .3, front: r() < .3 }); else this.plant('rock' + (r() * 3 | 0), x); if (r() < .3) this.plant('shell', x + 11, { front: true }); }
    for (const [n, x, y] of [['column2', 5830, 949], ['column0', 5990, 949], ['column2', 6140, 949], ['column1', 6300, 949], ['column0', 6430, 949], ['column1', 5960, 791]]) this.plant(n, x, { y }); for (let x = 11720; x < 14000; x += 40 + r() * 70) if (this.groundAt(x) > 640) this.plant(r() < .5 ? 'rock2' : 'kelp1', x, { a: 3, k: x });
    // Shrine Isle
    for (let x = 7860; x < 8560; x += 30 + r() * 40) if (ok(x)) this.plant(pick(['palm0', 'palm1', 'tree2', 'bush2', 'palm0']), x, { flip: r() < .5 }); for (let x = 7880; x < 8540; x += 10 + r() * 16) if (this.groundAt(x) < 546) this.plant(pick(['grass0', 'grass2', 'grass1']), x, { front: r() < .5, a: 5, k: x }); this.plant('column0', 8130); this.plant('column1', 8180); this.plant('column0', 8230);
    // Frostcrown
    for (let x = 9990; x < 11520; x += 28 + r() * 46) { if (x > 10380 && x < 10740 || x > 11040 && x < 11290 || this.groundAt(x) > 580) continue; this.plant(pick(['snowpine0', 'snowpine1', 'snowpine2', 'snowpine1']), x, { flip: r() < .5 }); if (r() < .3) this.plant('ice' + (r() * 3 | 0), x + 16, { front: true }); } this.plant('snowhouse', 10270); this.lamps.push([10276, this.groundAt(10270) - 20, 1, .7, .35]); for (const x of [10400, 10716, 11222, 11282]) this.plant('ice2', x);
    // fortress and organ
    this.plant('fortress', 12270, { y: 578, l: 'far', c: [.72, .72, .8, 1] }); this.plant('organ', 14640, { y: 530, l: 'far', c: [.5, .5, .62, 1] }); for (const [x, y] of [[12700, 345], [12900, 345], [13040, 345], [12760, 430], [12960, 430], [12700, 515], [12860, 515], [13020, 515]]) this.plant('banner', x, { y }); for (const [x, y] of [[12790, 420], [13010, 340], [12650, 505], [12940, 505], [12640, 335], [12500, 470]]) this.lamps.push([x, y, 1.1, .62, .25, 1]); for (const x of [14380, 14500, 14780, 14900]) this.lamps.push([x, 430, 1.2, .7, .3, 1]);
    for (const [x, y] of [[1930, 640], [1800, 650], [1660, 660], [1700, 560], [1560, 650], [1450, 560]]) this.lamps.push([x, y, .15, .75, .8, 2]);
    for (const A of [this.backs, this.fronts]) A.sort((a, b) => a.x - b.x);
  }
  chunk(r, cx, cy, fast) {
    const key = cx + ',' + cy; let c = this.chunks.get(key); if (c) { c.u = performance.now(); return c; } if (fast && this.budget-- <= 0) return null;
    if (this.chunks.size > 90) { let o = null, k0; for (const [k, q] of this.chunks) if (!o || q.u < o.u) { o = q; k0 = k; } if (o.t) r.gl.deleteTexture(o.t); if (o.b) r.gl.deleteTexture(o.b); this.chunks.delete(k0); }
    const C = this.C, X0 = cx * C, Y0 = cy * C, A = new Uint8Array(C * C * 4), Bk = new Uint8Array(C * C * 4), { n1, n2, n3, n4, n5 } = this; let anyA = 0, anyB = 0;
    for (let i = 0; i < C; i++) {
      const x = X0 + i; let dep = 0; for (let k = 1; k <= 22; k++) { if (this.solid(x, Y0 - k)) dep++; else break; }
      const big = this.T(n5, x >> 2, 77), tuft = 1 + (n4[(x * 7) & 255] * 3.4 | 0);
      for (let j = 0; j < C; j++) {
        const y = Y0 + j, m = this.mat(x, y), o = (j * C + i) * 4; const f = n4[((y & 255) << 8) | (x & 255)], a = this.T(n1, x, y), b = this.T(n2, x + 31, y), c2 = this.T(n3, x, y + 9);
        if (m > 0 && m < 128) {
          dep++; const rp = RAMP[m]; let v = .46 + (a - .5) * .17 + (b - .5) * .16 + (c2 - .5) * .22 + (f - .5) * .20, col; const L = this.solid(x - 1, y), Rr = this.solid(x + 1, y), D = this.solid(x, y + 1), side = !L || !Rr || !D, near = !this.solid(x - 3, y) || !this.solid(x + 3, y) || !this.solid(x, y + 3);
          if (m === 1) { v += Math.max(0, .34 - dep * .02); if (f > .972) v -= .42; else if (f < .022) v += .3; }
          else if (m === 2) { if (f > .97) v -= .3; if (b > .74 && c2 > .5) v += .2; }
          else if (m === 3) { const e = this.T(this.cob, x, y), s = this.T(this.cobS, x, y); v = e < .1 ? .06 : .17 + Math.min(e, .5) * .22 + s * .26 + (c2 - .5) * .14 + (f - .5) * .1; }
          else if (m === 4 || m === 8 || m === 9) { const bh = 10, bw = 22, row = Math.floor(y / bh), q = (x + (row & 1) * 11) % bw, yy = y % bh; v = .46 + (((row * 37 + Math.floor((x + (row & 1) * 11) / bw) * 91) % 17) / 17 - .5) * .22 + (c2 - .5) * .2 + (f - .5) * .1; if (yy === 0 || q === 0) v = .1; else if (yy === 1 || q === 1) v += .13; else if (yy === bh - 1) v -= .1; }
          else if (m === 5) { v = .62 + (a - .5) * .3 + (c2 - .5) * .14 - Math.min(.3, dep * .012); if (f > .985) v = 1; } else if (m === 6) { v = .5 + (a - .5) * .5 + (((x + y * 2 + (b * 30 | 0)) % 23) < 2 ? .3 : 0); }
          if (dep <= 1) v += .3; else if (dep <= 3) v += .17; else if (dep <= 7) v += .06; if (side && dep > 2) v -= .22; else if (near && dep > 3) v -= .09;
          const vi = Math.max(0, Math.min(5.99, v * 7 - .5)), v0 = vi | 0, vf = Math.round((vi - v0) * 3) / 3; col = [0, 1, 2].map(z => rp[v0][z] + (rp[v0 + 1][z] - rp[v0][z]) * vf); let r0 = col[0], g0 = col[1], b0 = col[2];
          if (m === 1 || m === 2) { const h = (big - .5) * 2.4 + (this.T(n5, x >> 1, y >> 1) - .5) * 1.3; if (h > 0) { r0 *= 1 + .20 * Math.min(1, h); g0 *= 1 - .07 * Math.min(1, h); b0 *= 1 - .26 * Math.min(1, h); } else { const q = Math.min(1, -h); r0 *= 1 - .10 * q; g0 *= 1 + .015 * q; b0 *= 1 + .17 * q; } }
          if (m === 2 && dep <= 5 + (n4[(x * 3) & 255] * 5 | 0) && dep + 1 >= y - this.g[x]) { const gv = .72 - dep * .085 + (f - .5) * .4; const q = RAMP.g[Math.max(0, Math.min(6, gv * 7 | 0))]; r0 = q[0]; g0 = q[1]; b0 = q[2]; }
          if (m === 9 && dep <= 2) { r0 = r0 * .8 + 40; g0 = g0 * .8 + 34; b0 = b0 * .8 + 20; }
          A[o] = Math.min(255, r0); A[o + 1] = Math.min(255, g0); A[o + 2] = Math.min(255, b0); A[o + 3] = 255; anyA = 1;
        } else {
          dep = 0; const gy = this.g[Math.min(this.W - 1, Math.max(0, x))];
          if (!m && y < gy && gy - y <= tuft && this.mat(x, gy) === 2 && gy < 546) { const q = RAMP.g[3 + (n4[(x * 5) & 255] * 4 | 0)]; A[o] = q[0]; A[o + 1] = q[1]; A[o + 2] = q[2]; A[o + 3] = 255; anyA = 1; }
          if (m >= 128) { const rp = RAMP[m - 128]; let v; if (m === 132) { const bh = 12, bw = 26, row = Math.floor(y / bh), q = (x + (row & 1) * 13) % bw; v = .26 + (((row * 31 + Math.floor((x + (row & 1) * 13) / bw) * 57) % 13) / 13 - .5) * .14 + (c2 - .5) * .14; if (y % bh === 0 || q === 0) v = .04; } else { const e = this.T(this.cob, x + 90, y + 40), s = this.T(this.cobS, x + 90, y + 40); v = e < .09 ? .02 : .12 + s * .16 + (a - .5) * .12; } const q = rp[Math.max(0, Math.min(6, v * 7 | 0))]; Bk[o] = q[0] * .8; Bk[o + 1] = q[1] * .8; Bk[o + 2] = q[2] * .86; Bk[o + 3] = 255; anyB = 1; }
        }
      }
    }
    c = { x: cx, y: cy, t: anyA ? r.tex(C, C, A) : null, b: anyB ? r.tex(C, C, Bk) : null, u: performance.now() }; this.chunks.set(key, c); return c;
  }
  draw(r, layer, camx, camy) { const C = this.C; for (let cy = Math.max(0, Math.floor(camy / C)); cy <= (camy + r.VH) / C; cy++) for (let cx = Math.max(0, Math.floor(camx / C)); cx <= (camx + r.VW) / C; cx++) { const c = this.chunk(r, cx, cy); if (c && c[layer]) { const x = cx * C - camx, y = cy * C - camy; r.quad(c[layer], x, y, x + C, y, x + C, y + C, x, y + C, 0, 0, C, C); } } }
}
