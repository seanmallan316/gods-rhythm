using GodsRhythm.Core.Combat;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// Shared enemy hit reaction, owned by each enemy script (plain class, not a component):
    /// - knockback along the hit direction (eased out, stopped by walls), with a small hop for light enemies,
    /// - a squash-and-stretch wobble and a recoil tilt on the body,
    /// - a colour bleed: the creature's true colour flashes through the grey on each hit, stronger as HP falls.
    ///
    /// Usage from an enemy:
    ///   Awake:   _react = new HitReaction(transform, bodyRenderers, weight, hops);
    ///   Update:  _react.Tick(Time.deltaTime);              (moves the root for knockback, drives the bleed)
    ///   Animate: _react.StripPose(body); ...enemy's own body posing...; _react.ApplyPose(body);
    ///   Hit:     _react.Hit(from, swing, Health01);
    ///   Freed:   _react.Release();  (stop writing _Saturation, the enemy's own restore takes over)
    /// The white hit flash stays in each enemy (this never touches _EmissionColor).
    /// </summary>
    public sealed class HitReaction
    {
        private static readonly int SatId = Shader.PropertyToID("_Saturation");

        /// <summary>1 = light (husk, wisp), lower = heavier (the Warden ~0.25).</summary>
        public float Weight = 1f;
        /// <summary>Light enemies hop off the ground a little when struck.</summary>
        public bool Hops = true;
        /// <summary>Grey level when unhurt (matches the enemies' SetSaturation(0.05f)).</summary>
        public float BaseSaturation = 0.05f;
        /// <summary>Saturation added per hit flash at full health / at almost no health.</summary>
        public float BleedAtFullHp = 0.35f, BleedAtLowHp = 1.05f;
        /// <summary>A permanent hint of colour that stays as HP falls (0 at full HP).</summary>
        public float LingerAtLowHp = 0.14f;
        /// <summary>Layers the knockback is stopped by (scenery).</summary>
        public LayerMask WallMask = ~0;
        /// <summary>When false, hits are ignored (no knockback, wobble or bleed).</summary>
        public bool Enabled = true;

        private readonly Transform _root;
        private readonly Renderer[] _renderers;
        private readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();

        private Vector3 _knockVel;
        private float _hopT = 1f, _hopDur = 0.3f, _hopHeight;
        private float _wobbleT = 9f, _wobbleAmp;
        private Vector3 _tiltAxis = Vector3.right;
        private float _tiltAmp;
        private float _bleed;
        private float _hpLost;
        private bool _released;
        private bool _satDirty;

        // What ApplyPose last added, so StripPose can take exactly that off again.
        private Vector3 _appliedPos;
        private Vector3 _appliedScale = Vector3.one;
        private Quaternion _appliedRot = Quaternion.identity;

        public HitReaction(Transform root, Renderer[] renderers, float weight = 1f, bool hops = true)
        {
            _root = root;
            _renderers = renderers ?? new Renderer[0];
            Weight = Mathf.Max(0.05f, weight);
            Hops = hops;
        }

        /// <summary>Current body saturation written by the bleed (a freed-restore can start from here).</summary>
        public float Saturation => BaseSaturation + LingerAtLowHp * _hpLost + _bleed * Mathf.Lerp(BleedAtFullHp, BleedAtLowHp, _hpLost);

        /// <summary>True while a knockback is still carrying the enemy.</summary>
        public bool Knocked => _knockVel.sqrMagnitude > 0.04f;

        /// <summary>Knockback speed (m/s, before weight) for each kind of swing.</summary>
        public static float KnockFor(SwingInfo swing)
        {
            float k;
            switch (swing.Kind)
            {
                case SwingKind.Finisher: k = 6.5f; break;
                case SwingKind.Spin: k = 8f; break;
                case SwingKind.Plunge: k = 6f; break;
                default: k = 3.6f; break;
            }
            if (swing.Grade == GodsRhythm.Core.Music.BeatGrade.Perfect) k *= 1.2f;
            return k;
        }

        /// <summary>A sword hit from <paramref name="from"/>; health01 is the health left after it.</summary>
        public void Hit(Vector3 from, SwingInfo swing, float health01)
        {
            bool heavy = swing.Kind != SwingKind.Basic;
            Strike(from, KnockFor(swing), heavy, health01);
        }

        /// <summary>A generic hit (an orb, a parry) with a given knockback speed.</summary>
        public void Strike(Vector3 from, float knockSpeed, bool heavy, float health01)
        {
            if (!Enabled) return;
            Vector3 away = _root.position - from;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -_root.forward;
            away.Normalize();

            _knockVel = away * (knockSpeed * Weight);
            if (Hops)
            {
                _hopT = 0f;
                _hopDur = heavy ? 0.36f : 0.26f;
                _hopHeight = (heavy ? 0.32f : 0.13f) * Mathf.Clamp01(Weight);
            }
            _wobbleT = 0f;
            _wobbleAmp = (heavy ? 0.28f : 0.18f) * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(Weight));
            // Recoil: the top of the body is shoved away from the blow.
            Vector3 localAway = _root.InverseTransformDirection(away);
            localAway.y = 0f;
            _tiltAxis = localAway.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, localAway.normalized) : Vector3.right;
            _tiltAmp = (heavy ? 24f : 15f) * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(Weight));

            _hpLost = 1f - Mathf.Clamp01(health01);
            _bleed = 1f;
            _satDirty = true;
        }

        /// <summary>A blow that does no harm (armour, a guard): just a shudder, no knockback or colour.</summary>
        public void Jolt(Vector3 from, float amount)
        {
            if (!Enabled) return;
            Vector3 away = _root.position - from;
            away.y = 0f;
            Vector3 localAway = away.sqrMagnitude > 1e-4f ? _root.InverseTransformDirection(away.normalized) : Vector3.forward;
            localAway.y = 0f;
            _tiltAxis = localAway.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, localAway.normalized) : Vector3.right;
            _wobbleT = 0f;
            _wobbleAmp = 0.08f * amount;
            _tiltAmp = 8f * amount;
        }

        /// <summary>Stops the colour bleed for good (the enemy was freed and restores its own colour).</summary>
        public void Release()
        {
            _released = true;
            _bleed = 0f;
        }

        /// <summary>Advance timers; moves the root along its knockback (horizontal only).</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            if (_hopT < _hopDur) _hopT += dt;
            _wobbleT += dt;

            if (_knockVel.sqrMagnitude > 0.0004f && _root != null)
            {
                Vector3 step = _knockVel * dt;
                float len = step.magnitude;
                Vector3 origin = _root.position + Vector3.up * 0.6f;
                if (len > 1e-5f && Physics.SphereCast(origin, 0.3f, step / len, out RaycastHit hit, len + 0.05f, WallMask, QueryTriggerInteraction.Ignore) &&
                    !hit.transform.IsChildOf(_root) && hit.normal.y < 0.5f && hit.rigidbody == null)
                {
                    // Slammed into a wall: a little bump instead of sliding through.
                    _knockVel = Vector3.zero;
                    _wobbleAmp = Mathf.Max(_wobbleAmp, 0.12f);
                }
                else _root.position += step;
                _knockVel *= Mathf.Exp(-9f * dt);
            }

            if (!_released && (_bleed > 0f || _satDirty))
            {
                _bleed = Mathf.Max(0f, _bleed - dt * 3.2f);
                WriteSaturation(Saturation);
                _satDirty = _bleed > 0f;
            }
        }

        /// <summary>Removes the offsets added by the last <see cref="ApplyPose"/> (call before the enemy poses its body).</summary>
        public void StripPose(Transform body)
        {
            if (body == null) return;
            body.localPosition -= _appliedPos;
            body.localRotation = Quaternion.Inverse(_appliedRot) * body.localRotation;
            Vector3 s = body.localScale;
            body.localScale = new Vector3(s.x / _appliedScale.x, s.y / _appliedScale.y, s.z / _appliedScale.z);
            _appliedPos = Vector3.zero;
            _appliedRot = Quaternion.identity;
            _appliedScale = Vector3.one;
        }

        /// <summary>Adds the hop, wobble and recoil on top of the enemy's own body pose.</summary>
        public void ApplyPose(Transform body)
        {
            if (body == null) return;
            // Hop: a quick arc up and back down.
            float hop = 0f;
            if (Hops && _hopT < _hopDur) hop = Mathf.Sin(Mathf.Clamp01(_hopT / _hopDur) * Mathf.PI) * _hopHeight;
            // Wobble: a damped squash/stretch spring (squashed on impact, then jelly).
            float w = _wobbleAmp * Mathf.Exp(-_wobbleT * 7.5f) * Mathf.Cos(_wobbleT * 34f);
            if (Mathf.Abs(w) < 0.002f) w = 0f;
            Vector3 scale = new Vector3(1f + w * 0.55f, 1f - w, 1f + w * 0.55f);
            float tilt = _tiltAmp * Mathf.Exp(-_wobbleT * 9f) * Mathf.Cos(_wobbleT * 18f);
            Quaternion rot = Mathf.Abs(tilt) > 0.05f ? Quaternion.AngleAxis(tilt, _tiltAxis) : Quaternion.identity;

            _appliedPos = new Vector3(0f, hop, 0f);
            _appliedRot = rot;
            _appliedScale = scale;
            body.localPosition += _appliedPos;
            body.localRotation = _appliedRot * body.localRotation;
            Vector3 s = body.localScale;
            body.localScale = new Vector3(s.x * scale.x, s.y * scale.y, s.z * scale.z);
        }

        private void WriteSaturation(float s)
        {
            foreach (var r in _renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(SatId, s);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
