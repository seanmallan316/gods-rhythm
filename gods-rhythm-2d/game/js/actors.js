// Everyone Asa meets: villagers, creatures, enemies, bosses, the boat.
import { M } from './world.js';
const R = Math.random, clamp = (v, a, b) => Math.max(a, Math.min(b, v)), sgn = v => v < 0 ? -1 : 1;
export const COL = [[.98, .36, .33], [.99, .80, .25], [.30, .62, .98], [.36, .86, .45]];
export class Npc { // o: sprite, id, name, lift (hover), face
  constructor(g, id, name, spr, x, o = {}) { Object.assign(this, { g, id, name, spr, x, y: o.y ?? g.world.groundAt(x), face: o.face || 1, t: R() * 9, fps: g.at.s[spr].fps, o, hide: o.hide || 0, vx: 0, r: o.r || 34, npc: 1 }); }
  update(dt) { this.t += dt; const p = this.g.pl; if (this.away) { const gy = this.g.world.groundAt(this.x); if (this.y < gy) this.y = Math.min(gy, this.y + 110 * dt); else this.away = 0; } if (this.to != null) { const d = this.to - this.x; if (Math.abs(d) < 3) { this.to = null; this.vx = 0; } else { this.x += sgn(d) * (this.sp || 70) * dt; this.face = sgn(d); this.y = this.g.world.groundAt(this.x) - Math.abs(Math.sin(this.t * 13)) * 3; } } else if (!this.o.still && Math.abs(p.x - this.x) < 90 && !this.g.cut) this.face = sgn(p.x - this.x); }
  draw(at, c) { if (this.hide >= 1) return; const flo = this.o.lift ? Math.sin(this.t * 1.3) * 3 - this.o.lift : 0; at.draw(this.spr, this.t * this.fps, this.x - c.x, this.y - c.y + flo + 1, this.face < 0, null, [0, 0, 0, this.hide]); }
  over(at, c) { if (this.hide > .5) return; const g = this.g; if (g.story.news(this.id) && !g.cut) { const y = this.y - (this.o.h || 46) + Math.sin(this.t * 4) * 2 - c.y | 0, x = this.x - c.x | 0; at.r.rect(x - 2, y - 11, 5, 13, [.15, .1, .05, 1]); at.r.rect(x - 1, y - 10, 3, 7, [1, .84, .3, 1], [0, 0, 1, 0]); at.r.rect(x - 1, y - 2, 3, 3, [1, .84, .3, 1], [0, 0, 1, 0]); } }
  light(l) { if (this.o.light && this.hide < .5) l.add(this.x, this.y - (this.o.h || 40) * .6, ...this.o.light); }
}
class Foe {
  constructor(g, x, y, hp, name) { Object.assign(this, { g, x, y, hp, max: hp, name, face: -1, t: R() * 5, st: 'idle', s: 0, sat: 0, fl: 0, kx: 0, hx: x, hy: y, freed: 0, id: name + '@' + Math.round(x), rad: 18, cy: -22 }); }
  set(s) { this.st = s; this.s = 0; }
  base(dt) { this.t += dt; this.s += dt; this.fl = Math.max(0, this.fl - dt * 6); if (!this.freed) this.sat = Math.max(.08 + .14 * (1 - this.hp / this.max), this.sat - dt * 1.2); else this.sat = Math.min(1.1, this.sat + dt * .8); this.kx *= Math.exp(-8 * dt); }
  hurt(n, from, gr, heavy) { if (this.freed || this.hp <= 0) return false; this.hp -= n; this.fl = .7; this.sat = Math.min(1, this.sat + .45); this.kx = sgn(this.x - from) * (heavy ? 190 : 110) * (this.wt ?? 1); this.g.audio.play(gr === 3 ? 'sfx_hit_2' : 'sfx_hit_1', .7, gr === 3 ? 1.25 : .95 + R() * .1); this.g.sparksAt(this.x, this.y + this.cy, gr === 3 ? 16 : 9, gr === 3); if (this.hp <= 0) this.free(); return true; }
  free() { this.hp = 0; this.freed = 1; this.set('freed'); const g = this.g; g.freed(this); }
  mm() { return [clamp(1 - this.sat, 0, 1), this.fl, 0, 0]; }
  bar(at, c) { if (this.freed || this.hp >= this.max || this.boss) return; const x = this.x - 11 - c.x | 0, y = this.y + this.cy * 2 - 8 - c.y | 0; at.r.rect(x - 1, y - 1, 24, 4, [.05, .05, .08, 1]); at.r.rect(x, y, Math.ceil(22 * this.hp / this.max), 2, [.95, .8, .35, 1], [0, 0, 1, 0]); }
  over(at, c) { this.bar(at, c); }
}
export class Husk extends Foe {
  constructor(g, x) { super(g, x, g.world.groundAt(x), 5, 'Silent Husk'); this.cy = -22; this.an = 0; }
  update(dt) {
    this.base(dt); const g = this.g, p = g.pl, d = p.x - this.x, ad = Math.abs(d), near = Math.abs(p.y - this.y) < 60; let v = 0;
    if (this.freed) { if (R() < dt * .7) g.notes(this.x, this.y - 40, 1); } else if (this.stun > 0) { this.stun -= dt; } else switch (this.st) {
      case 'idle': if (this.s > 2.5) { this.s = 0; this.dir = R() < .5 ? 0 : sgn(this.hx - this.x + (R() - .5) * 120); } v = (this.dir || 0) * 18; if (this.dir) this.face = this.dir; if (ad < 150 && near && !p.dead) { this.set('chase'); g.audio.play('husk_alert', .6); } break;
      case 'chase': this.face = sgn(d); v = ad > 40 ? this.face * 46 : ad < 26 ? -this.face * 30 : 0; if (ad < 48 && near && this.s > .5 && g.token(this)) { this.set('wind'); g.audio.play('husk_windup', .6); } if (ad > 260) this.set('idle'); break;
      case 'wind': if (this.s > .62) { this.set('strike'); this.did = 0; g.audio.play('sfx_swing_1', .5, .7); } break;
      case 'strike': v = this.face * 120 * Math.max(0, 1 - this.s * 5); if (!this.did && this.s < .16 && ad < 52 && d * this.face > -8 && Math.abs(p.y - this.y) < 38) { this.did = 1; p.hurtBy(2, this.x); } if (this.s > .22) this.set('rest'); break;
      case 'rest': if (this.s > .75) this.set('chase'); }
    const nx = this.x + (v + this.kx) * dt; if (Math.abs(g.world.groundAt(nx) - this.y) < 9 && Math.abs(nx - this.hx) < 330) this.x = nx; this.y = g.world.groundAt(this.x); this.an += Math.abs(v) * dt * .16; this.v = v;
  }
  parry() { if (this.st === 'wind' && this.s > .22 && Math.abs(this.g.pl.x - this.x) < 62) { this.stun = 1.6; this.set('rest'); this.hurt(2, this.g.pl.x, 3); return true; } }
  draw(at, c) { const f = this.st === 'wind' ? 6 : this.st === 'strike' ? 7 : this.v ? this.an : 8; at.draw('husk', f, this.x - c.x + (this.stun > 0 ? Math.sin(this.t * 40) : 0), this.y - c.y + 1, this.face < 0, null, this.mm()); }
  light(l) { l.add(this.x + this.face * 14, this.y - 34, .7, .5, .25, this.freed ? .9 : .5); }
}
export class Wisp extends Foe {
  constructor(g, x, y) { super(g, x, y, 4, 'Mute Wisp'); this.cy = 0; this.rad = 20; this.nb = 0; this.shots = 2; this.wt = 1.2; }
  update(dt) {
    this.base(dt); const g = this.g, p = g.pl, d = p.x - this.x, b = g.audio.beat().n; const tick = b !== this.nb; this.nb = b; if (this.carry) return; let tx = this.hx, ty = this.hy;
    if (this.freed) { tx = this.hx + Math.sin(this.t * .7) * 60; ty = this.hy - 20 + Math.sin(this.t * 1.1) * 12; if (R() < dt) g.notes(this.x, this.y, 1); } else if (this.stun > 0) { this.stun -= dt; ty = Math.min(this.y + 40, g.world.groundAt(this.x) - 16); tx = this.x; } else if (Math.hypot(d, p.y - this.y) < 230 && !p.dead) { tx = p.x - sgn(d) * 105 + Math.sin(this.t * .8) * 24; ty = p.y - 78 + Math.sin(this.t * 1.7) * 10; this.face = sgn(d); if (tick) { if (this.orb) { if (--this.chg <= 0) { const o = this.orb; this.orb = null; const T = 1.25, L = Math.hypot(p.x - o.x, p.y - 18 - o.y); o.vx = (p.x - o.x) / T; o.vy = (p.y - 18 - o.y) / T; const m = Math.max(1, 75 / (L / T)); o.vx *= m; o.vy *= m; o.live = 1; g.audio.play('sfx_wisp_orb_1', .6); this.shots = 4; } } else if (--this.shots <= 0) { this.orb = g.orb(this, .1); this.chg = 2; g.audio.play('sfx_charge_1', .35); } } }
    if (Math.abs(tx - this.hx) > 260) tx = this.hx; this.x += clamp(tx - this.x, -1, 1) * Math.min(Math.abs(tx - this.x) * 1.6, 75) * dt + this.kx * dt; this.y += clamp(ty - this.y, -1, 1) * Math.min(Math.abs(ty - this.y) * 1.8, 70) * dt; if (g.world.solid(this.x, this.y + 14)) this.y -= 60 * dt; if (this.orb) { this.orb.x = this.x + this.face * 18; this.orb.y = this.y + 4; this.orb.r = Math.min(5, this.orb.r + dt * 4); }
  }
  hurt(...a) { const r = super.hurt(...a); if (r && !this.freed) { this.stun = 1.6; if (this.orb) { this.orb.dead = 1; this.orb = null; } } return r; }
  draw(at, c) { at.draw('wisp', this.t * (this.stun > 0 ? 20 : 11), this.x - c.x, this.y - c.y, this.face < 0, null, this.mm()); }
  light(l) { l.add(this.x, this.y, .9, .7, .35, this.freed ? 1 : .45); }
}
export class Warden extends Foe {
  constructor(g, x) { super(g, x, g.world.groundAt(x), 44, 'The Grey Warden'); this.boss = 1; this.rad = 34; this.cy = -46; this.wt = .15; this.st = 'sleep'; }
  update(dt) {
    this.base(dt); const g = this.g, p = g.pl, d = p.x - this.x, ad = Math.abs(d), f2 = this.hp <= 22; let v = 0; this.on = !this.freed && this.st !== 'sleep';
    if (this.freed) { if (R() < dt * 2) g.notes(this.x + (R() - .5) * 40, this.y - 60 - R() * 30, 1); return; } if (this.stun > 0) { this.stun -= dt; if (this.stun <= 0) this.set('walk'); return; }
    switch (this.st) { case 'sleep': if (g.stage >= 5 && ad < 130 && p.ground && !g.cut) { this.set('wake'); g.audio.play('warden_roar_1', 1); g.shake = 9; g.toast('The Grey Warden stirs. Free his song!'); } break;
      case 'wake': if (this.s > 1.3) this.set('walk'); break;
      case 'walk': this.face = sgn(d); v = ad > 58 ? this.face * (f2 ? 44 : 32) : 0; if (this.s > (f2 ? .7 : 1.1) && ad < 100) { this.set('wind'); this.kind = R() < (f2 ? .5 : .35) && ad > 60 ? 'leap' : 'slam'; g.audio.play('husk_windup', .9, .6); } if (this.s > 3.2 && ad >= 100) { this.kind = 'slam'; this.set('wind'); } break;
      case 'wind': if (this.s > (f2 ? .62 : .8)) { this.set('slam'); this.did = 0; g.audio.play('sfx_slam', 1); g.shake = 11; g.input.rumble(.9, .25); const X = this.x + this.face * 56; g.dust(X, this.y, 26); for (const s of [1, -1]) g.shocks.push({ x: X, y: this.y, v: s * (f2 ? 175 : 140), l: 2.1, d: 3 }); if (Math.abs(p.x - X) < 34 && p.y > this.y - 44) p.hurtBy(4, this.x); } break;
      case 'slam': if (this.s > (f2 ? .8 : 1.15)) this.set('walk'); }
    const nx = clamp(this.x + (v + this.kx) * dt, 440, 940); this.x = nx; this.y = g.world.groundAt(nx); }
  parry() { if (this.st === 'wind' && this.s > .4 && Math.abs(this.g.pl.x - this.x) < 100) { this.stun = 2.6; this.g.toast('Armour cracked! Strike now.'); this.set('walk'); this.hurt(2, this.g.pl.x, 3); return true; } }
  hurt(n, f, gr, h) { if (this.st === 'sleep' || this.st === 'wake') return false; const r = super.hurt(n, f, gr, h); if (this.hp <= 22 && !this.p2) { this.p2 = 1; this.g.audio.play('warden_roar_2', 1); this.g.shake = 8; } return r; }
  draw(at, c) { const f = this.freed || this.st === 'sleep' ? 7 : this.st === 'wind' ? (this.s > .3 ? 5 : 4) : this.st === 'slam' ? 6 : this.t * 4 % 4; at.draw('warden', f, this.x - c.x + (this.stun > 0 ? Math.sin(this.t * 50) * 1 : 0), this.y - c.y + 1, this.face < 0, null, this.mm()); }
  light(l) { const k = this.st === 'sleep' ? .3 : 1; l.add(this.x, this.y - 60, 1.3, .6, .2, k); l.add(this.x + this.face * 40, this.y - 24, 1.2, .55, .18, k * .8); }
}
export class Sentry extends Foe {
  constructor(g, x0, x1, y) { super(g, (x0 + x1) / 2, y, 99, 'Hush Sentry'); Object.assign(this, { x0, x1, m: 0, dir: 1, cy: -30, sentry: 1 }); this.face = 1; this.sat = .6; }
  hurt() { if (!this.freed) this.g.toast('Hush Sentries cannot be struck. Hide or slip past.'); return false; } free() { this.freed = 1; }
  update(dt) { this.base(dt); if (!this.freed) this.sat = .6; const g = this.g, p = g.pl; if (this.freed) { this.x += Math.sin(this.t) * 8 * dt; if (R() < dt * .5) g.notes(this.x, this.y - 40, 1); return; } const d = (p.x - this.x) * this.face, see = d > -14 && d < 132 && Math.abs(p.y - this.y) < 42 && !g.hidden && !g.cut && !p.dead; if (see) { this.m += dt * (d < 60 ? 2.4 : 1.35); if (!this.al) { this.al = 1; g.audio.play('sfx_sentry', .8); } } else { this.m = Math.max(0, this.m - dt * .7); if (this.m === 0) this.al = 0; }
    if (this.m >= 1) { this.m = 0; g.caught(); } if (this.wait > 0) { this.wait -= dt; } else if (!see) { this.x += this.face * 40 * dt; if (this.x > this.x1 || this.x < this.x0) { this.x = clamp(this.x, this.x0, this.x1); this.face *= -1; this.wait = 1.1; } } }
  draw(at, c) { at.draw('sentry', this.t * 7, this.x - c.x, this.y - c.y - 3 + Math.sin(this.t * 1.7) * 2, this.face < 0, null, this.mm()); }
  over(at, c) { if (this.m > 0) { const x = this.x - c.x | 0, y = this.y - 74 - c.y | 0; at.r.rect(x - 11, y, 22, 4, [.05, .05, .1, 1]); at.r.rect(x - 10, y + 1, 20 * this.m, 2, [1, .35, .3, 1], [0, 0, 1, 0]); } }
  light(l) { l.add(this.x - this.face * 2, this.y - 26, 1.1, .85, .4); if (!this.freed) for (let i = 1; i < 5; i++) l.add(this.x + this.face * i * 24, this.y - 28, .8, .72, .5, .9 - i * .13); }
}
export class Jelly extends Foe { constructor(g, x, y) { super(g, x, y, 2, 'Silence Jelly'); this.cy = -18; this.rad = 14; } update(dt) { this.base(dt); const g = this.g, p = g.pl; this.x = this.hx + Math.sin(this.t * .5) * 46; this.y = this.hy + Math.sin(this.t * .9) * 26; if (!this.freed && Math.abs(p.x - this.x) < 15 && p.y > this.y - 30 && p.y - 34 < this.y) p.hurtBy(1, this.x); } draw(at, c) { at.draw('jelly', this.t * 4, this.x - c.x, this.y - c.y, 0, null, this.mm()); } light(l) { l.add(this.x, this.y - 22, .45, .4, 1, this.freed ? 1 : .7); } }
export class Maestro extends Foe {
  constructor(g) { super(g, 14800, 430, 46, 'The Maestro'); Object.assign(this, { boss: 1, rad: 30, cy: -38, wt: .2, st: 'wait', nb: 0, k: 0, f: 1 }); this.sat = .7; }
  start() { this.on = 1; this.set('conduct'); }
  update(dt) {
    this.base(dt); if (!this.freed) this.sat = Math.max(.6, this.sat); const g = this.g, p = g.pl, ph = this.hp > 31 ? 1 : this.hp > 15 ? 2 : 3, b = g.audio.beat().n, tick = b !== this.nb; this.nb = b; if (!this.on || g.cut) return; const flo = 480 - 34;
    if (this.stun > 0) { this.stun -= dt; this.y += (480 - this.y) * Math.min(1, dt * 6); this.x += this.kx * dt; if (this.stun <= 0) { this.set('conduct'); this.k = 0; for (const s of [1, -1]) g.shocks.push({ x: this.x, y: 480, v: s * 190, l: 2.4, d: 2 }); g.shake = 6; } this.x = clamp(this.x, 14380, 14920); return; }
    const tx = this.side || 14800; this.x += clamp(tx - this.x, -110, 110) * dt * 1.6; this.y += (flo - 14 + Math.sin(this.t * 1.4) * 9 - this.y) * dt * 3; this.face = sgn(p.x - this.x);
    if (ph === 3 && !this.ch) { this.ch = 1; g.story.chorus(this); return; } if (g.chor && tick && b % 12 === 0) { this.hitByOrb(2); g.ring(this.x, this.y - 40, 90, [1, .9, .5]); g.notes(this.x, this.y - 40, 14); g.toast('Your friends break his beat!', 1.6); return; }
    if (tick) { this.k++; const n = ph === 3 ? 2 : 3; if (this.k % n === 0) { const o = g.orb(this, 5); o.x = this.x + this.face * 26; o.y = this.y - 44; const T = ph === 1 ? 1.25 : 1.0, dx = p.x - o.x, dy = p.y - 18 - o.y, L = Math.hypot(dx, dy) || 1, v = Math.max(110, L / T); o.vx = dx / L * v; o.vy = dy / L * v; o.live = 1; o.c = this.k / n % 4 | 0; g.audio.note(o.c, .2); g.audio.play('sfx_organ', .3, [1, 1.5, 1.19, .89][o.c]); }
      if (ph > 1 && this.k % 8 === 5) { for (let i = 0; i < (ph === 3 ? 4 : 3); i++) g.wx.warn(clamp(p.x + (i - 1) * 84 + (R() - .5) * 30, 14370, 14930), .95); } if (this.k % 16 === 0) this.side = this.x > 14650 ? 14440 : 14860; if (ph === 3 && this.k % 8 === 1) for (const s of [1, -1]) g.shocks.push({ x: this.x, y: 480, v: s * 165, l: 2.2, d: 2 }); }
  }
  hitByOrb(n) { this.stun = 3.2; this.g.toast('His beat is broken! Strike him now.'); this.hurt(n, this.g.pl.x, 3); }
  hurt(n, f, gr, h) { if (!this.on || this.g.cut) return false; if (!(this.stun > 0)) { n = Math.min(1, n); } return super.hurt(n, f, gr, h); }
  free() { this.hp = 0; this.on = 0; this.g.story.maestroDown(this); }
  draw(at, c) { at.draw('maestro', this.t * 6, this.x - c.x, this.y - c.y + 1, this.face < 0, null, [clamp(1 - this.sat, 0, 1), this.fl, 0, this.gone || 0]); }
  light(l) { l.add(this.x, this.y - 50, .75, .4, 1.2, this.freed ? 1.3 : 1); }
}
export class Boat {
  constructor(g, x) { Object.assign(this, { g, x, y: 600, vx: 0, want: 0, slope: 0, t: 0 }); }
  update(dt) {
    const g = this.g, W = g.water, w = g.world; this.t += dt; const wd = g.wx.windTo * (g.flag('breathWind') ? 1 : .4); let max = 165 + 55 * wd * (this.want || 0); if (this.want) this.vx += clamp(this.want * max - this.vx, -190 * dt, 190 * dt); else this.vx *= Math.exp(-.9 * dt);
    if (this.x > 8960 && this.x < 9700 && !g.flag('still') && this.vx > -90) { this.vx -= 420 * dt; if (!this.told && g.pl.boat) { this.told = 1; g.toast('The storm throws you back. Something must calm these waters...'); setTimeout(() => this.told = 0, 9000); } }
    const nx = this.x + this.vx * dt, sh = w.groundAt(nx + sgn(this.vx) * 52); if (sh < 634) { this.vx = 0; } else this.x = nx; let y = 0; for (const k of [-44, -22, 0, 22, 44]) y += W.surfaceAt(this.x + k) / 5; this.vy ??= 0; const air = this.y < y - 5; if (air) { this.vy += 560 * dt; this.airT = (this.airT || 0) + dt; } else { if (this.airT > .28) { W.splash(this.x - 30, 60 + this.vy * .5); W.splash(this.x + 34, 60 + this.vy * .5); g.audio.play('sfx_boat_slam', Math.min(1, .35 + this.airT * .6)); g.shake = Math.max(g.shake, Math.min(9, this.vy / 32)); if (this.airT > .75 && g.pl.boat) g.toast(this.airT > 1.2 ? 'Magnificent!' : 'Air time!', 1.2); } this.airT = 0; this.vy += (y - this.y) * 95 * dt; this.vy *= Math.exp(-6.5 * dt); if (this.hop && this.want !== undefined) { this.vy = -235; this.y -= 6; g.audio.play('sfx_jump', .5, .7); } } this.hop = 0; this.y += this.vy * dt; if (this.y > y + 16) { this.y = y + 16; } const s = air ? clamp(this.vy / 620, -.32, .42) * (g.boatFace || 1) : clamp((W.surfaceAt(this.x + 46) - W.surfaceAt(this.x - 46)) / 92, -.6, .6); this.slope += (s - this.slope) * Math.min(1, dt * 6);
    if (Math.abs(this.vx) > 30 && !air) { const f = sgn(this.vx); W.push(this.x + f * 58, -Math.abs(this.vx) * .075, 4); W.push(this.x + f * 40, Math.abs(this.vx) * .05, 5); for (let i = 0; i < 2; i++) W.foam[W.idx(this.x + f * (60 - R() * 130))] = 1.4; if (R() < dt * Math.abs(this.vx) * .22) W.drops.push({ x: this.x + f * (56 + R() * 8), y: this.y - 2, vx: f * (20 + R() * 50), vy: -40 - R() * 80 * (1 + g.wx.storm), s: R() < .5 ? 1 : 2, l: 2 }); }
  }
  draw(at, c) { at.draw('boat', 0, this.x - c.x, this.y - c.y + 21, this.g.boatFace < 0, null, null, 1, this.slope * .8); }
  light(l) { l.add(this.x + 48, this.y - 30, 1.1, .75, .35, .4 + .6 * Math.max(this.g.wx.night, this.g.wx.storm)); }
}
export class Horse extends Npc {
  constructor(g, x) { super(g, 'darach', 'Darach', 'darach', x, { h: 66, r: 50 }); this.vx = 0; this.vy = 0; this.an = 0; this.gr = 1; this.want = 0; }
  update(dt) { this.t += dt; const g = this.g, w = g.world, ridden = g.pl.horse === this; if (!ridden) { this.want = 0; if (g.flag('darach') && g.call > 0 && Math.abs(g.pl.x - this.x) > 60) this.want = sgn(g.pl.x - this.x); } const sp = 270; this.vx += clamp(this.want * sp - this.vx, -420 * dt, 420 * dt); if (!this.want) this.vx *= Math.exp(-2.4 * dt); if (Math.abs(this.vx) > 8) this.face = sgn(this.vx); const nx = clamp(this.x + this.vx * dt, 170, 4540); if (w.solid(nx + this.face * 20, this.y - 24)) this.vx = 0; else this.x = nx; const gy = Math.min(w.groundAt(this.x - 14), w.groundAt(this.x + 14)) + 1; if (this.jump && this.gr) { this.vy = -330; this.gr = 0; g.audio.play('sfx_jump', .5, .7); } this.jump = 0; if (!this.gr) { this.vy += 900 * dt; this.y += this.vy * dt; if (this.y >= gy) { this.y = gy; this.gr = 1; this.vy = 0; g.dust(this.x, gy, 8); g.audio.play('sfx_land_2', .5); } } else this.y = gy; const o = this.an; this.an += Math.abs(this.vx) * dt * .055; this.bob = this.gr ? -Math.abs(Math.sin(this.an / 6 * 6.28)) * 2 : 0; if ((o / 3 | 0) !== (this.an / 3 | 0) && this.gr) { g.audio.play('sfx_hoof', .6, .88 + R() * .24); g.dust(this.x - this.face * 20, this.y, 2); } }
  draw(at, c) { const run = Math.abs(this.vx) > 12 || !this.gr; at.draw('darach', run ? 1 + (this.gr ? this.an % 6 : 4) : 0, this.x - c.x, this.y - c.y + 1, this.face < 0); }
  light(l) { l.add(this.x, this.y - 34, .25, .8, .35, .8); }
}
export class Bell { constructor(g, i, x, y) { Object.assign(this, { g, i, x, y, a: 0, v: 0, cy: 20, rad: 18, bell: 1 }); } update(dt) { this.v += (-this.a * 50 - this.v * .8) * dt; this.a += this.v * dt; } hurt(n, f) { const g = this.g; this.v = sgn(this.x - f) * 3; g.audio.play('sfx_bell', 1, [1, 1.19, .89][this.i]); g.audio.note([0, 2, 3][this.i], .3); g.ring(this.x, this.y + 20, 60, [.5, .9, 1]); if (!g.flag('bell' + this.i)) { g.setFlag('bell' + this.i); g.notes(this.x, this.y, 8); g.story.bell(); } return true; } draw(at, c) { at.draw('bell', 0, this.x - c.x, this.y - c.y + 36, 0, this.g.flag('bell' + this.i) ? [1.3, 1.25, 1.1, 1] : null, null, 1, this.a * .4); } light(l) { if (this.g.flag('bell' + this.i)) l.add(this.x, this.y + 20, .9, .85, .5); else l.add(this.x, this.y + 20, .15, .35, .45); } }
export class Prop { // chest, pot, dummy, pickups
  constructor(g, kind, x, y, o = {}) { Object.assign(this, { g, kind, x, y: y ?? g.world.groundAt(x), t: R() * 6, cy: -14, rad: 13, ...o }); }
  update(dt) { this.t += dt; this.w = Math.max(0, (this.w || 0) - dt * 2.5); const g = this.g, p = g.pl; if (this.vy != null && !this.rest) { this.vy += 600 * dt; this.y += this.vy * dt; this.x += (this.vx || 0) * dt; if (g.world.solid(this.x, this.y)) { while (g.world.solid(this.x, this.y - 1)) this.y--; this.rest = 1; } } if (this.kind === 'shard' || this.kind === 'heartp') { const d = Math.hypot(p.x - this.x, p.y - 18 - this.y); if (d < 50 && (this.t > .5 || !this.vy)) { this.x += (p.x - this.x) * dt * 6; this.y += (p.y - 18 - this.y) * dt * 6; this.rest = 1; } if (d < 15) { this.gone = 1; if (this.kind === 'shard') { p.shards++; g.audio.play('sfx_pickup_shard_1', .5, .95 + R() * .15); if (this.key) g.setFlag(this.key); g.ui.hearts(); if (p.shards % 25 === 0) { p.max += 4; p.hp = p.max; g.ui.hearts(); g.toast('25 song shards: a new heart!'); g.audio.play('sfx_learned_1', .8); } } else { p.heal(4); g.audio.play('sfx_pickup_heart_1', .6); } } } }
  hurt(n, f, gr) { const g = this.g; if (this.kind === 'dummy') { this.w = 1; this.wd = sgn(this.x - f); g.audio.play('sfx_hit_1', .6, .8); g.sparksAt(this.x, this.y - 22, 8, gr === 3); g.event('dummy', gr); return true; } if (this.kind === 'pot') { this.gone = 1; g.audio.play('sfx_pot_' + (1 + (R() * 2 | 0)), .6); g.sparksAt(this.x, this.y - 8, 10); g.drop(this.x, this.y - 8, R() < .3 ? 'heartp' : 'shard'); return true; } return false; }
  draw(at, c) { const n = { shard: 'shard', heartp: 'heart', chest: 'chest', pot: 'pot', dummy: 'dummy', salt: 'saltpot', net: 'net', jar: 'jar', cage: 'cage', crate: 'crate' }[this.kind]; const fl = this.kind === 'shard' || this.kind === 'heartp'; at.draw(n, this.kind === 'chest' ? (this.open ? 1 : 0) : this.kind === 'heartp' ? 4 : this.kind === 'cage' ? this.t * 6 : 0, this.x - c.x, this.y - c.y + 1 + (fl ? Math.sin(this.t * 3) * 2 - 3 : this.lift ? Math.sin(this.t * 1.5) * 3 - this.lift : 0), 0, null, [0, 0, 0, this.fade || 0], 1, this.w ? Math.sin(this.w * 14) * this.w * .25 * this.wd : 0); }
  light(l) { if (this.kind === 'shard') l.add(this.x, this.y - 6, .5, .42, .2); if (this.kind === 'jar') l.add(this.x, this.y - 16, 1.4, 1.1, .8); if (this.kind === 'cage') l.add(this.x, this.y - 26, .5, .45, .9, .8); }
}
export class Purr { constructor(g) { Object.assign(this, { g, x: g.pl.x, y: g.pl.y, t: 0, vy: 0 }); } update(dt) { this.t += dt; const p = this.g.pl, tx = p.x - p.face * 26, ty = p.y; this.x += (tx - this.x) * Math.min(1, dt * 3.5); this.y += (ty - this.y) * Math.min(1, dt * 8); this.face = Math.abs(tx - this.x) > 3 ? sgn(tx - this.x) : p.face; this.mv = Math.abs(tx - this.x) > 6; } draw(at, c) { at.draw('purr', this.t * 3, this.x - c.x, this.y - c.y + 1 - (this.mv ? Math.abs(Math.sin(this.t * 12)) * 5 : 0), this.face < 0); } light(l) { l.add(this.x, this.y - 12, 1.05, .85, .4, .9); } }
