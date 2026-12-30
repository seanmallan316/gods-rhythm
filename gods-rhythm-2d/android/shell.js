// Runs before the game inside the Android app: hands it the controller, the
// buzz of the phone and the Back button. The game itself is unchanged.
(() => {
  const D = window.Droid; if (!D) return; let last = '', seen = '', pad = null;
  const read = () => { const s = D.pad(); if (!s) { pad = null; return []; } if (s !== last || !pad) { last = s; const [id, b, a] = s.split('|'), v = b.split(',').map(Number); pad = { id, index: 0, connected: true, mapping: 'standard', timestamp: performance.now(), buttons: v.map(q => ({ pressed: q > .5, touched: q > 0, value: q })), axes: a.split(',').map(Number), vibrationActuator: { playEffect: (t, o) => { D.buzz(o.duration | 0, o.strongMagnitude || .5); return Promise.resolve('complete'); } } }; } return [pad]; };
  navigator.getGamepads = read;
  setInterval(() => { const g = read()[0], id = g ? g.id : ''; if (id === seen) return; const e = new Event(id ? 'gamepadconnected' : 'gamepaddisconnected'); e.gamepad = g || { id: seen }; seen = id; dispatchEvent(e); }, 700);
  window.onAndroidBack = () => { for (const t of ['keydown', 'keyup']) dispatchEvent(new KeyboardEvent(t, { code: 'Escape', key: 'Escape', bubbles: true })); };
})();
