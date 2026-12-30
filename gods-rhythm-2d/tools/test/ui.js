const M = process.argv[2] || 'desk'; const vp = { desk: { width: 1280, height: 720 }, phone: { width: 844, height: 390 }, port: { width: 390, height: 844 } }[M], mob = M !== 'desk';
require('./drive.js')(async h => {
 const U = s => h.ev(async s => { for (let i = 0; i < s * 60; i++) G.ui.update(1 / 60); }, s), shot = async n => { await U(1.2); await h.shot(`u_${M}_${n}`); };
 await h.ev(() => T.run(2)); await U(3); await shot('title');
 await h.ev(async () => { G.begin(false); G.cut = 0; G.talking = 0; G.tmr = []; G.look = null; G.ui.bars(0); G.ui.line(); G.fade = 0; for (const f of ['staff', 'helix', 'spark', 'stone', 'warden', 'saltask', 'netask', 'pipdone', 'moralith', 'purr', 'seen4', 'song:breath', 'song:mending', 'song:roots']) G.setFlag(f); G.pl.ab = { echo: 1, leap: 1, wall: 1, thunder: 1 }; G.stage = 7; G.silence = 1; G.reset(); T.tp(3580); await T.run(1); G.pl.harm = 62; G.ui.setGoal(); }); if (mob) await h.ev(() => { G.input.mode = 'touch'; });
 await U(1); await h.ev(() => { G.pl.hp = 9; G.ui.hearts(); G.ui.region('Asa\u2019s Village'); }); await U(.35); await h.shot(`u_${M}_hud`);
 await h.ev(() => { G.ui.reg = null; G.ui.toast('New move learned: Thunder Call. Hold {spark}, then let go.', 9); }); await shot('toast');
 await h.ev(async () => { G.ui.tst = null; G.say(['marigold_7797e920']); await T.run(.5); }); await U(2.4); await shot('dialog'); await h.ev(() => T.skip()); await h.ev(() => T.run(.5));
 await h.ev(async () => { await T.run(.2, { helix: 1 }); for (const c of [3, 0, 2]) await T.run(.15, { helix: 1 }, ['n' + c]); G.input.touch.helix = 1; }); await U(.7); await h.ev(() => G.ui.press(2)); await U(.08); await h.shot(`u_${M}_helix`); await h.ev(async () => { G.input.touch.helix = 0; await T.run(.4); G.pause(); });
 for (const t of ['map', 'songs', 'moves', 'friends', 'settings']) { await h.ev(t => { if (G.ui.menu.tab !== t) G.ui.tab(t); if (t === 'friends') { G.ui.menu.say = { i: 2, t: G.lines['old_teodor_e26ecdea'][1], c: 0 }; } }, t); await shot(t); }
 if (M === 'desk') { await h.ev(() => { G.resume(); G.story.warden.freed = 0; G.story.warden.hp = 30; G.story.warden.on = 1; G.foes.push(G.story.warden); G.pl.harm = 0; G.pl.tune(100); }); await shot('boss'); await h.ev(() => { G.ui.credits(); }); await U(2); await shot('end'); }
}, { vp, ctx: mob ? { deviceScaleFactor: 2, hasTouch: true, isMobile: true } : {} });
