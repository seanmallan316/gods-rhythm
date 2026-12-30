// Light is a coarse grid flooded outward from its sources. Every substance
// passes light on differently: open air a little loss, rock a lot, and water
// far less loss but with a blue shift, which is why light spreads through it.
export class Light {
  constructor(world, water) { this.world = world; this.water = water; this.cell = 6; this.pts = []; this.w = this.h = 0; }
  add(x, y, r, g, b, k = 1) { this.pts.push(x, y, r * k, g * k, b * k); }
  compute(cx, cy, vw, vh, sky, gloom) {
    const C = this.cell, M = 14, x0 = this.x0 = Math.floor(cx / C) - M, y0 = this.y0 = Math.floor(cy / C) - M, w = Math.ceil(vw / C) + M * 2 + 1, h = Math.ceil(vh / C) + M * 2 + 1;
    if (w !== this.w || h !== this.h) { this.w = w; this.h = h; this.R = new Float32Array(w * h); this.G = new Float32Array(w * h); this.B = new Float32Array(w * h); this.k = new Uint8Array(w * h); this.out = new Float32Array(w * h * 4); }
    const { R, G, B, k, out } = this, W = this.world, S = this.water;
    for (let i = 0; i < w; i++) {
      const wx = (x0 + i) * C + 3, gy = W.groundAt(wx), sea = S.surfaceAt(wx), bot = S.bottomAt(wx); let open = !W.roofed(wx, y0 * C);
      for (let j = 0; j < h; j++) {
        const o = j * w + i, wy = (y0 + j) * C + 3, m = W.mat(wx, wy), sol = m > 0 && m < 128, wet = !sol && wy > sea && wy < bot; if (sol || m >= 128) open = false; if (!sol && m < 128 && wy < gy) open = true;
        k[o] = sol ? 2 : wet ? 1 : 0; let a = 0;
        if (open && !sol) { let q = 1; if (wet) { const d = wy - sea; q = Math.exp(-d / 420); R[o] = sky[0] * q * Math.exp(-d / 260); G[o] = sky[1] * q * Math.exp(-d / 700); B[o] = sky[2] * q; } else { R[o] = sky[0]; G[o] = sky[1]; B[o] = sky[2]; } } else R[o] = G[o] = B[o] = 0;
        if (sol) { const d = wy - gy; a = d < 0 ? .5 : Math.max(0, .92 - d / 1100); if (sea < gy) a *= Math.exp(-(gy - sea) / 600); } out[o * 4 + 3] = a * (1 - gloom);
      }
    }
    for (let p = 0; p < this.pts.length; p += 5) { const i = Math.floor(this.pts[p] / C) - x0, j = Math.floor(this.pts[p + 1] / C) - y0; if (i < 0 || j < 0 || i >= w || j >= h) continue; const o = j * w + i; R[o] = Math.max(R[o], this.pts[p + 2]); G[o] = Math.max(G[o], this.pts[p + 3]); B[o] = Math.max(B[o], this.pts[p + 4]); }
    this.pts.length = 0;
    //            air   water  solid      (straight, then diagonal)
    const tr = [.945, .950, .87], tg = [.945, .966, .87], tb = [.945, .974, .87], D = v => v.map(a => Math.pow(a, 1.41)), dr = D(tr), dg = D(tg), db = D(tb);
    for (let it = 0; it < 2; it++) {
      for (let j = 1; j < h; j++) for (let i = 1, o = j * w + 1; i < w - 1; i++, o++) { const q = k[o]; this.pull(R, o, o - 1, o - w, o - w - 1, o - w + 1, tr[q], dr[q]); this.pull(G, o, o - 1, o - w, o - w - 1, o - w + 1, tg[q], dg[q]); this.pull(B, o, o - 1, o - w, o - w - 1, o - w + 1, tb[q], db[q]); }
      for (let j = h - 2; j >= 0; j--) for (let i = w - 2, o = j * w + w - 2; i > 0; i--, o--) { const q = k[o]; this.pull(R, o, o + 1, o + w, o + w + 1, o + w - 1, tr[q], dr[q]); this.pull(G, o, o + 1, o + w, o + w + 1, o + w - 1, tg[q], dg[q]); this.pull(B, o, o + 1, o + w, o + w + 1, o + w - 1, tb[q], db[q]); }
    }
    for (let o = 0, n = w * h; o < n; o++) { out[o * 4] = R[o]; out[o * 4 + 1] = G[o]; out[o * 4 + 2] = B[o]; }
  }
  pull(A, o, a, b, c, d, s, g) { let v = A[o], t = Math.max(A[a], A[b]) * s; if (t > v) v = t; t = Math.max(A[c], A[d]) * g; if (t > v) v = t; A[o] = v; }
}
