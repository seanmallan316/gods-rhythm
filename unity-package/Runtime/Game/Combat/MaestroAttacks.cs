using GodsRhythm.Core.Combat;
using GodsRhythm.Core.Music;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// A smoothed, continuous reading of the world's beat for the Maestro's attacks. The BeatClock follows the
    /// audio DSP clock, which advances in buffer-sized steps; projectiles keyed straight to it would stutter.
    /// This advances by real time every frame and is gently pulled back onto the DSP beat (snapping when far
    /// off), so motion is smooth and arrivals still land on the beat the sword grades against.
    /// </summary>
    public static class MaestroBeat
    {
        private const double FallbackSpb = 0.625;
        private static int _frame = -1;
        private static double _smooth;
        private static bool _init;

        private static BeatClock Clock
        {
            get
            {
                var gs = GameSession.Instance;
                return gs != null ? gs.Beat : null;
            }
        }

        public static double SecondsPerBeat
        {
            get
            {
                var c = Clock;
                return c != null ? c.SecondsPerBeat : FallbackSpb;
            }
        }

        /// <summary>The current beat as a continuous number (integer = exactly on a beat).</summary>
        public static double Now
        {
            get
            {
                if (Time.frameCount != _frame)
                {
                    _frame = Time.frameCount;
                    Advance();
                }
                return _smooth;
            }
        }

        private static void Advance()
        {
            var c = Clock;
            double target = c != null ? c.BeatAt(AudioSettings.dspTime) : Time.unscaledTime / FallbackSpb;
            if (!_init) { _smooth = target; _init = true; return; }
            double predicted = _smooth + Time.unscaledDeltaTime / SecondsPerBeat;
            double err = target - predicted;
            if (err > 0.2 || err < -0.2) predicted = target;
            else predicted += err * 0.15;
            _smooth = predicted;
        }
    }

    // =========================================================================================
    // Silence-notes
    // =========================================================================================

    /// <summary>
    /// One of the Maestro's silence-notes: an ink-dark orb in a pale violet haze. It gathers where it was
    /// spawned until its launch beat, then glides at Asa so it reaches the swing spot just in front of her
    /// exactly on a later beat. Batted on the beat (Perfect) it flies straight back into the Maestro; a Great
    /// swing also sends it home, weaker; anything else just knocks it away. Touching Asa it hurts.
    /// </summary>
    public sealed class MaestroNote : MonoBehaviour, IHittable
    {
        /// <summary>0 = deflected (harmless), 1 = Great (weak return), 2 = Perfect (full return).</summary>
        public int ReturnKind { get; private set; } = -1;
        public bool Returned => ReturnKind >= 0;
        public bool Launched { get; private set; }

        private MaestroBoss _boss;
        private Transform _halo;
        private double _launchBeat, _flightBeats;
        private int _damage;
        private Vector3 _start, _aim;
        private Vector3 _vel;
        private float _life, _trail, _size;
        private bool _dead;

        public static MaestroNote Create(MaestroBoss boss, Vector3 at, Material core, Material halo, float size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Silence Note";
            go.transform.position = at;
            go.transform.localScale = Vector3.one * 0.05f;
            var col = go.GetComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.85f; // generous (local, scaled by the orb): easier to bat back
            var mr = go.GetComponent<MeshRenderer>();
            if (core != null) mr.sharedMaterial = core;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var note = go.AddComponent<MaestroNote>();
            note._boss = boss;
            note._size = Mathf.Max(0.2f, size);
            if (halo != null)
            {
                var h = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(h.GetComponent<Collider>());
                h.name = "Halo";
                h.transform.SetParent(go.transform, false);
                h.transform.localScale = Vector3.one * 1.7f;
                var hr = h.GetComponent<MeshRenderer>();
                hr.sharedMaterial = halo;
                hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                note._halo = h.transform;
            }
            return note;
        }

        /// <summary>Fire at <paramref name="launchBeat"/>; it reaches the swing spot in front of Asa <paramref name="flightBeats"/> later.</summary>
        public void Schedule(double launchBeat, double flightBeats, int damage)
        {
            _launchBeat = launchBeat;
            _flightBeats = System.Math.Max(0.5, flightBeats);
            _damage = damage;
        }

        /// <summary>Moves the whole timetable by whole beats (after a pause), keeping it on the beat grid.</summary>
        public void ShiftBeats(int beats)
        {
            _launchBeat += beats;
        }

        private void Update()
        {
            if (_dead) return;
            float t = Time.time * 7f;
            double now = MaestroBeat.Now;
            var player = PlayerController.Instance;

            if (_boss == null || _boss.IsGone) { Pop(); return; }

            if (!Launched)
            {
                // Gathering: swells over the beat before it flies.
                float grow = Mathf.Clamp01((float)(1.0 - (_launchBeat - now)));
                transform.localScale = Vector3.one * Mathf.Lerp(0.08f, _size, Mathf.SmoothStep(0f, 1f, grow));
                if (_halo != null) _halo.localScale = Vector3.one * (1.6f + 0.25f * Mathf.Sin(t * 2f));
                if (now < _launchBeat) return;
                Launch(player);
            }

            _life += Time.deltaTime;
            Vector3 prev = transform.position;

            if (!Returned)
            {
                float u = (float)((now - _launchBeat) / _flightBeats);
                Vector3 p = Vector3.LerpUnclamped(_start, _aim, u);
                p.y += Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI) * 0.25f; // a little lilt, like a note on a stave
                transform.position = p;
                float dist = (_aim - _start).magnitude;
                if (u > 1f + 9f / Mathf.Max(1f, dist) || _life > 8f) { Pop(); return; }
            }
            else
            {
                if (ReturnKind > 0 && _boss != null && _boss.CanBeStruckByNotes)
                {
                    Vector3 want = (_boss.NoteTarget - transform.position).normalized * _vel.magnitude;
                    _vel = Vector3.Lerp(_vel, want, 1f - Mathf.Exp(-10f * Time.deltaTime));
                }
                transform.position += _vel * Time.deltaTime;
                if (ReturnKind == 0 && _life > 0.7f) { Pop(); return; }
                if (_life > 4f) { Pop(); return; }
            }

            transform.Rotate(0f, 360f * Time.deltaTime, 0f);
            if (_halo != null) _halo.localScale = Vector3.one * (1.6f + 0.2f * Mathf.Sin(t * 3f));
            _trail -= Time.deltaTime;
            if (_trail <= 0f)
            {
                _trail = 0.035f;
                Vector3 back = Returned ? -_vel : (_start - _aim);
                GameFX.Sparks(transform.position, transform.position - back, Returned ? new Color(1f, 0.85f, 0.45f) : new Color(0.55f, 0.5f, 0.75f), 1, 0.4f);
            }

            if (Returned)
            {
                if (ReturnKind > 0 && _boss != null && (transform.position - _boss.NoteTarget).sqrMagnitude < 1.2f * 1.2f)
                {
                    _boss.StruckByNote(ReturnKind);
                    Pop();
                    return;
                }
            }
            else if (player != null && Vector3.Distance(transform.position, player.transform.position + Vector3.up * 0.9f) < 0.45f)
            {
                player.TakeDamage(_damage, transform.position);
                Pop();
                return;
            }

            // Bursts on scenery (not on triggers, Asa, the Maestro or the arena's invisible walls on Ignore Raycast).
            if (Physics.Linecast(prev, transform.position, out RaycastHit hit, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                bool own = _boss != null && hit.transform.IsChildOf(_boss.transform);
                bool isPlayer = player != null && hit.transform.IsChildOf(player.transform);
                if (!own && !isPlayer) { Pop(); return; }
            }
        }

        private void Launch(PlayerController player)
        {
            Launched = true;
            _life = 0f;
            _start = transform.position;
            transform.localScale = Vector3.one * _size;
            // Aim at the swing spot: a little in front of Asa (towards the note), at staff height.
            Vector3 target = player != null ? player.transform.position : _start + (_boss != null ? _boss.transform.forward : Vector3.forward) * 8f;
            Vector3 toward = _start - target;
            toward.y = 0f;
            toward = toward.sqrMagnitude > 0.01f ? toward.normalized : Vector3.forward;
            // (1.6 m: inside the staff's reach, with a moment's grace after the beat before it touches her.)
            _aim = target + toward * 1.6f + Vector3.up * 0.95f;
            GameAudio.Play(GameAudio.Sfx.WispOrb, _start, 0.55f, 0.85f + Random.value * 0.2f);
            GameFX.Sparks(_start, _start - (_aim - _start), new Color(0.75f, 0.7f, 0.95f), 6, 2.5f);
        }

        public bool TakeHit(int damage, Vector3 from, SwingInfo swing, out bool killed)
        {
            killed = false;
            if (_dead || !Launched || Returned) return false;
            _life = 0f;
            Vector3 incoming = (_aim - _start);
            float speed = Mathf.Max(incoming.magnitude / (float)(_flightBeats * MaestroBeat.SecondsPerBeat), 8f);
            if (swing.Grade == BeatGrade.Perfect || swing.Grade == BeatGrade.Great)
            {
                ReturnKind = swing.Grade == BeatGrade.Perfect ? 2 : 1;
                Vector3 dir = _boss != null ? (_boss.NoteTarget - transform.position).normalized : (transform.position - from).normalized;
                _vel = dir * speed * (ReturnKind == 2 ? 2.4f : 1.9f);
                GameAudio.Play(GameAudio.Sfx.Parry, transform.position, 0.95f, ReturnKind == 2 ? 1.3f : 1.1f);
                GameFX.Ring(transform.position, new Color(1f, 0.85f, 0.45f), 4f, 24, 0.25f);
                if (ReturnKind == 2) HUD.ShowMessage("On the beat!", 0.8f);
            }
            else
            {
                // Off the beat: knocked aside, harmless, but it never reaches him.
                ReturnKind = 0;
                Vector3 away = transform.position - from;
                away.y = 0f;
                away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
                Vector3 side = Vector3.Cross(Vector3.up, away) * (Random.value < 0.5f ? -1f : 1f);
                _vel = (away + side * 0.8f + Vector3.up * 0.6f).normalized * speed;
                GameAudio.Play(GameAudio.Sfx.Parry, transform.position, 0.6f, 0.8f);
                if (_boss != null) _boss.HintOffBeat();
            }
            return true;
        }

        public void Pop()
        {
            if (_dead) return;
            _dead = true;
            Vector3 back = Returned ? -_vel : (_start - _aim);
            GameFX.Sparks(transform.position, transform.position + back, Returned ? new Color(1f, 0.85f, 0.5f) : new Color(0.6f, 0.55f, 0.8f), 14, 3.5f);
            GameAudio.Play(GameAudio.Sfx.HuskHurt, transform.position, 0.4f, 2f);
            Destroy(gameObject);
        }
    }

    // =========================================================================================
    // Descending columns of grey sound (phase 2)
    // =========================================================================================

    /// <summary>
    /// A column of grey sound that falls from the organ pipes. A ring on the floor telegraphs it one beat
    /// ahead (an outer ring closing in, an inner one filling out), then it slams down exactly on the beat.
    /// Optionally follows Asa until the telegraph starts (so a run of them chases her).
    /// </summary>
    public sealed class MaestroColumn : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly Color Tint = new Color(0.72f, 0.68f, 0.95f);

        private double _teleBeat, _impactBeat;
        private bool _track, _impacted, _hitDone, _dead;
        private float _radius, _floorY, _after;
        private int _damage;
        private LineRenderer _outer, _inner;
        private Transform _column;
        private MeshRenderer _columnR;
        private MaterialPropertyBlock _mpb;
        private Color _columnBase = Color.white;

        public static MaestroColumn Create(Vector3 at, float floorY, float radius, double telegraphBeat, double impactBeat, bool trackPlayer,
            int damage, Material ringMaterial, Material columnMaterial)
        {
            var go = new GameObject("Grey Sound Column");
            go.transform.position = new Vector3(at.x, floorY, at.z);
            var c = go.AddComponent<MaestroColumn>();
            c._floorY = floorY;
            c._radius = Mathf.Max(0.5f, radius);
            c._teleBeat = telegraphBeat;
            c._impactBeat = System.Math.Max(impactBeat, telegraphBeat + 0.25);
            c._track = trackPlayer;
            c._damage = damage;
            c._mpb = new MaterialPropertyBlock();
            c._outer = Ring(go.transform, "Telegraph Outer", ringMaterial, 0.12f);
            c._inner = Ring(go.transform, "Telegraph Fill", ringMaterial, 0.08f);

            var col = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(col.GetComponent<Collider>());
            col.name = "Column";
            col.transform.SetParent(go.transform, false);
            c._column = col.transform;
            c._columnR = col.GetComponent<MeshRenderer>();
            if (columnMaterial != null)
            {
                c._columnR.sharedMaterial = columnMaterial;
                if (columnMaterial.HasProperty(ColorId)) c._columnBase = columnMaterial.GetColor(ColorId);
            }
            c._columnR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            c._columnR.receiveShadows = false;
            col.SetActive(false);
            return c;
        }

        private static LineRenderer Ring(Transform parent, string name, Material mat, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.loop = true;
            lr.positionCount = 40;
            lr.useWorldSpace = true;
            lr.widthMultiplier = width;
            lr.numCapVertices = 0;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (mat != null) lr.sharedMaterial = mat;
            lr.enabled = false;
            return lr;
        }

        public void ShiftBeats(int beats)
        {
            if (_impacted) return;
            _teleBeat += beats;
            _impactBeat += beats;
        }

        /// <summary>Vanish without hitting (the fight ended or reset).</summary>
        public void Dismiss()
        {
            if (_dead) return;
            _dead = true;
            Destroy(gameObject);
        }

        private void Update()
        {
            if (_dead) return;
            double now = MaestroBeat.Now;
            var player = PlayerController.Instance;

            if (!_impacted)
            {
                if (now < _teleBeat)
                {
                    if (_track && player != null)
                    {
                        Vector3 p = player.transform.position;
                        transform.position = new Vector3(p.x, _floorY, p.z);
                    }
                    return;
                }
                float u = Mathf.Clamp01((float)((now - _teleBeat) / (_impactBeat - _teleBeat)));
                DrawRing(_outer, Mathf.Lerp(_radius * 1.35f, _radius, u), new Color(1.1f, 1f, 1.6f, 1f) * Mathf.Lerp(0.5f, 1.4f, u));
                DrawRing(_inner, Mathf.Max(0.05f, _radius * u), new Color(0.8f, 0.75f, 1.2f, 1f) * Mathf.Lerp(0.3f, 1f, u));
                if (now >= _impactBeat) Impact(player);
                return;
            }

            _after += Time.deltaTime;
            // The column drops from high above, hits, and fades.
            float drop = Mathf.Clamp01(_after / 0.08f);
            float height = 16f;
            _column.position = new Vector3(transform.position.x, _floorY + Mathf.Lerp(height * 1.6f, height * 0.5f, drop), transform.position.z);
            _column.localScale = new Vector3(_radius * 1.6f * (1f + _after * 0.6f), height * 0.5f, _radius * 1.6f * (1f + _after * 0.6f));
            float fade = 1f - Mathf.Clamp01((_after - 0.12f) / 0.4f);
            _columnR.GetPropertyBlock(_mpb);
            _mpb.SetColor(ColorId, _columnBase * fade);
            _columnR.SetPropertyBlock(_mpb);
            if (!_hitDone && _after < 0.15f && player != null)
            {
                Vector3 d = player.transform.position - transform.position;
                float dy = d.y;
                d.y = 0f;
                if (d.magnitude < _radius + 0.25f && dy > -1f && dy < 6f)
                {
                    _hitDone = true;
                    player.TakeDamage(_damage, transform.position);
                }
            }
            if (_after > 0.6f) { _dead = true; Destroy(gameObject); }
        }

        private void Impact(PlayerController player)
        {
            _impacted = true;
            _after = 0f;
            _outer.enabled = false;
            _inner.enabled = false;
            _column.gameObject.SetActive(true);
            Vector3 at = transform.position;
            GameAudio.Play(GameAudio.Sfx.Land, at, 0.9f, 0.55f);
            GameAudio.Play(GameAudio.Sfx.Bonk, at, 0.5f, 0.45f);
            GameFX.Dust(at, 10, 0.7f, 1.8f);
            GameFX.Ring(at + Vector3.up * 0.1f, Tint, 5f, 32, 0.32f);
            GameFX.Sparks(at + Vector3.up * 0.2f, at + Vector3.up * 3f, new Color(0.78f, 0.75f, 0.9f), 10, 4f);
            if (player != null && (player.transform.position - at).sqrMagnitude < 10f * 10f) ThirdPersonCamera.Instance?.Shake(0.08f);
        }

        private void DrawRing(LineRenderer lr, float r, Color c)
        {
            lr.enabled = true;
            Vector3 o = transform.position;
            for (int k = 0; k < lr.positionCount; k++)
            {
                float a = k / (float)lr.positionCount * Mathf.PI * 2f;
                lr.SetPosition(k, new Vector3(o.x + Mathf.Cos(a) * r, _floorY + 0.07f, o.z + Mathf.Sin(a) * r));
            }
            lr.startColor = lr.endColor = c;
        }
    }

    // =========================================================================================
    // Baton shockwave
    // =========================================================================================

    /// <summary>A ring of silence rolling out across the flat floor from the baton slam. Jump it.</summary>
    public sealed class MaestroShockwave : MonoBehaviour
    {
        private Vector3 _centre;
        private float _radius = 0.4f, _speed, _range;
        private int _damage;
        private bool _hitPlayer;
        private LineRenderer _line;
        private Color _colour;

        public static MaestroShockwave Create(Vector3 centre, float speed, float range, int damage, Material mat, Color colour)
        {
            var go = new GameObject("Maestro Shockwave");
            var w = go.AddComponent<MaestroShockwave>();
            w._centre = centre;
            w._speed = speed;
            w._range = range;
            w._damage = damage;
            w._colour = colour;
            var lr = go.AddComponent<LineRenderer>();
            lr.loop = true;
            lr.positionCount = 96;
            lr.useWorldSpace = true;
            lr.widthMultiplier = 0.5f;
            lr.numCapVertices = 0;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (mat != null) lr.sharedMaterial = mat;
            lr.startColor = lr.endColor = colour;
            w._line = lr;
            return w;
        }

        public void Dismiss() => Destroy(gameObject);

        private void Update()
        {
            _radius += _speed * Time.deltaTime;
            if (_radius > _range) { Destroy(gameObject); return; }
            float fade = 1f - Mathf.Clamp01(_radius / _range);
            for (int k = 0; k < _line.positionCount; k++)
            {
                float a = k / (float)_line.positionCount * Mathf.PI * 2f;
                _line.SetPosition(k, new Vector3(_centre.x + Mathf.Cos(a) * _radius, _centre.y + 0.15f, _centre.z + Mathf.Sin(a) * _radius));
            }
            _line.widthMultiplier = Mathf.Lerp(0.18f, 0.6f, fade);
            _line.startColor = _line.endColor = _colour * Mathf.Max(0.15f, fade);
            if (Random.value < 0.6f)
            {
                float a = Random.value * Mathf.PI * 2f;
                GameFX.Dust(_centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * _radius, 1, 0.6f, 0.6f);
            }

            var player = PlayerController.Instance;
            if (player == null || _hitPlayer) return;
            Vector3 d = player.transform.position - _centre;
            float dy = d.y;
            d.y = 0f;
            // Only feet on the ground get caught: jump it.
            if (Mathf.Abs(d.magnitude - _radius) < 0.6f && player.IsOnGround && Mathf.Abs(dy) < 1.5f)
            {
                _hitPlayer = true;
                player.TakeDamage(_damage, _centre);
            }
        }
    }

    // =========================================================================================
    // Greyed-out floor (phase 3)
    // =========================================================================================

    /// <summary>
    /// A patch of the arena floor drained of sound and colour: harmless while it fades in (flickering),
    /// then it stings and shoves Asa out whenever she stands in it. Dismissed with a fade.
    /// </summary>
    public sealed class MaestroGreyZone : MonoBehaviour
    {
        private const float FadeIn = 1.6f, FadeOut = 0.8f;
        private float _radius, _t, _outT = -1f;
        private int _damage;
        private Transform _disc;
        private LineRenderer _edge;
        private Vector3 _discScale;

        public bool Active => _t >= FadeIn && _outT < 0f;

        public static MaestroGreyZone Create(Vector3 at, float radius, int damage, Material discMaterial, Material edgeMaterial)
        {
            var go = new GameObject("Grey Silence");
            go.transform.position = at;
            var z = go.AddComponent<MaestroGreyZone>();
            z._radius = Mathf.Max(0.5f, radius);
            z._damage = damage;
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(disc.GetComponent<Collider>());
            disc.name = "Grey Floor";
            disc.transform.SetParent(go.transform, false);
            disc.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            z._discScale = new Vector3(z._radius * 2f, 0.012f, z._radius * 2f);
            disc.transform.localScale = new Vector3(0.01f, 0.012f, 0.01f);
            var mr = disc.GetComponent<MeshRenderer>();
            if (discMaterial != null) mr.sharedMaterial = discMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            z._disc = disc.transform;

            var eg = new GameObject("Edge");
            eg.transform.SetParent(go.transform, false);
            var lr = eg.AddComponent<LineRenderer>();
            lr.loop = true;
            lr.positionCount = 48;
            lr.useWorldSpace = true;
            lr.widthMultiplier = 0.1f;
            lr.numCapVertices = 0;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (edgeMaterial != null) lr.sharedMaterial = edgeMaterial;
            z._edge = lr;
            return z;
        }

        public void Dismiss()
        {
            if (_outT < 0f) _outT = 0f;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            float grow;
            if (_outT >= 0f)
            {
                _outT += Time.deltaTime;
                grow = 1f - Mathf.Clamp01(_outT / FadeOut);
                if (_outT >= FadeOut) { Destroy(gameObject); return; }
            }
            else grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t / FadeIn));

            float r = _radius * Mathf.Max(0.01f, grow);
            _disc.localScale = new Vector3(_discScale.x * Mathf.Max(0.01f, grow), _discScale.y, _discScale.z * Mathf.Max(0.01f, grow));
            Vector3 o = transform.position;
            for (int k = 0; k < _edge.positionCount; k++)
            {
                float a = k / (float)_edge.positionCount * Mathf.PI * 2f;
                _edge.SetPosition(k, new Vector3(o.x + Mathf.Cos(a) * r, o.y + 0.06f, o.z + Mathf.Sin(a) * r));
            }
            bool warming = _t < FadeIn;
            float flicker = warming ? (Mathf.Sin(_t * 30f) > 0f ? 1f : 0.35f) : 0.85f + 0.15f * Mathf.Sin(Time.time * 4f);
            _edge.startColor = _edge.endColor = new Color(0.85f, 0.82f, 1.1f, 1f) * flicker * grow;

            if (!Active) return;
            if (Random.value < Time.deltaTime * 3f)
            {
                Vector2 rc = Random.insideUnitCircle * _radius;
                GameFX.Dust(o + new Vector3(rc.x, 0.05f, rc.y), 1, 0.5f, 0.3f);
            }
            var player = PlayerController.Instance;
            if (player == null || !player.IsOnGround) return;
            Vector3 d = player.transform.position - o;
            float dy = d.y;
            d.y = 0f;
            if (d.magnitude < _radius && Mathf.Abs(dy) < 1.2f)
            {
                // Health's own invincibility spaces the stings out; the knockback shoves her clear.
                player.TakeDamage(_damage, o);
            }
        }
    }

    // =========================================================================================
    // Colour ribbons (the defeat)
    // =========================================================================================

    /// <summary>A ribbon of colour streaming out of a burst song jar and away over the sea, home.</summary>
    public sealed class MaestroRibbon : MonoBehaviour
    {
        private Vector3 _from, _to, _side;
        private float _t, _duration, _phase;
        private TrailRenderer _trail;

        public static MaestroRibbon Create(Vector3 from, Vector3 toward, Color colour, Material mat, float duration)
        {
            var go = new GameObject("Colour Ribbon");
            go.transform.position = from;
            var r = go.AddComponent<MaestroRibbon>();
            r._from = from;
            r._to = toward;
            r._duration = Mathf.Max(1f, duration);
            r._phase = Random.value * 10f;
            Vector3 d = toward - from;
            d.y = 0f;
            r._side = d.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, d.normalized) : Vector3.right;
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 1.6f;
            tr.minVertexDistance = 0.25f;
            tr.widthMultiplier = 0.55f;
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.numCapVertices = 2;
            if (mat != null) tr.sharedMaterial = mat;
            var g = new Gradient();
            Color hot = colour * 2.2f;
            hot.a = 1f;
            g.SetKeys(new[] { new GradientColorKey(hot, 0f), new GradientColorKey(colour, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = g;
            r._trail = tr;
            return r;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            float u = Mathf.Clamp01(_t / _duration);
            float e = 1f - (1f - u) * (1f - u);
            Vector3 p = Vector3.Lerp(_from, _to, e);
            p.y += Mathf.Sin(u * Mathf.PI) * 18f;
            p += _side * Mathf.Sin(_t * 2.3f + _phase) * 2.5f * (1f - u);
            transform.position = p;
            if (_trail != null) _trail.widthMultiplier = 0.55f * (1f - u * 0.7f);
            if (_t > _duration + 1.7f) Destroy(gameObject);
        }
    }
}
