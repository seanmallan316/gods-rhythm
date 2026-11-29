using System.Collections;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>
    /// The optional side beat where Asa finds Starlight Purr. When the Grey Warden is freed during Chapter One's
    /// night rescue (and the reunion has finished), a shooting star streaks across the sky and falls into the north
    /// woods nearby, leaving a softly glowing crater with a ball of starlight in it. Walking up to it (or pressing
    /// Interact at it) plays a tiny scene: the ball uncurls into the kitten, she sniffs Asa, purrs a Helix note and
    /// follows him from then on. Nothing in Chapter One waits for this.
    ///
    /// Saves already past the rescue (or scenes without Chapter One): the star falls the next time it is night.
    /// The crater itself isn't saved; only the adoption is (StarlightPurr's "pet:purr-adopted" flag).
    /// Watches ChapterOne / GreyWarden from outside, so ChapterOne needs no changes.
    /// </summary>
    [DefaultExecutionOrder(1011)]
    public sealed class PurrStarfall : MonoBehaviour
    {
        [Header("Parts (assigned by the builder)")]
        public StarlightPurr pet;
        public GameObject crater;
        public Transform craterGlow;
        public Transform starBall;
        [Tooltip("Additive material for the shooting star's trail.")]
        public Material trailMaterial;
        [Tooltip("Preferred landing spot (north woods clearing). Re-checked at runtime.")]
        public Vector3 fallbackSite = new Vector3(-3f, 0f, 33f);

        [Header("Feel")]
        public float promptRadius = 3.2f;
        public float autoRadius = 1.3f;

        // Other spots to try, relative to the Grey Warden (north-west of his arena, away from the cage and paths).
        private static readonly Vector3[] WardenOffsets =
        {
            new Vector3(-7f, 0f, 5f), new Vector3(-6f, 0f, -3f), new Vector3(-4f, 0f, 8f), new Vector3(-9f, 0f, 1f), new Vector3(2f, 0f, 8f),
        };

        private enum State { Waiting, Pending, Falling, Landed, Adopting, Done }
        private State _state = State.Waiting;
        private bool _sawRescue;
        private float _pendingAt = -1f;
        private Vector3 _site;
        private GreyWarden _warden;
        private Transform _anchor;
        private Light _light;
        private Vector3 _ballScale = Vector3.one, _glowScale = Vector3.one;
        private float _sparkT;
        private bool _hinted, _prompt;

        private void Start()
        {
            if (pet == null) pet = GetComponent<StarlightPurr>();
            if (pet == null) pet = StarlightPurr.Instance;
            _warden = FindFirstObjectByType<GreyWarden>(FindObjectsInactive.Include);
            if (starBall != null) _ballScale = starBall.localScale;
            if (craterGlow != null) _glowScale = craterGlow.localScale;
            if (crater != null) crater.SetActive(false);
            _anchor = new GameObject("Starfall Shot").transform;
            _anchor.SetParent(transform, false);
        }

        private void Update()
        {
            _prompt = false;
            if (pet == null) pet = StarlightPurr.Instance;
            if (pet == null) return;
            if (pet.Adopted && _state != State.Adopting)
            {
                if (_state != State.Done) { _state = State.Done; HideCrater(); }
                return;
            }
            if (_state == State.Done || _state == State.Falling || _state == State.Adopting) return;
            if (TitleScreen.Active || IntroCutscene.Playing) return;
            if (SaveSystem.Instance != null && !SaveSystem.Loaded) return;
            var pc = PlayerController.Instance;
            if (pc == null) return;

            bool chapter = ChapterOne.Instance != null && ChapterOne.Instance.isActiveAndEnabled;
            if (chapter && !ChapterOne.Active && ChapterOne.CurrentStage < ChapterOne.Stage.Complete) return; // not started yet
            if (chapter && ChapterOne.CurrentStage == ChapterOne.Stage.RescuePip) _sawRescue = true;
            bool wardenFreed = _warden != null && _warden.Current == GreyWarden.State.Freed;
            bool rescueDone = !chapter || ChapterOne.CurrentStage >= ChapterOne.Stage.Sailors || wardenFreed;

            switch (_state)
            {
                case State.Waiting:
                    if (!rescueDone) return;
                    if (_sawRescue) { _state = State.Pending; _pendingAt = -1f; }
                    else if (Night() > 0.5f) StartCoroutine(Fall(false));
                    break;
                case State.Pending:
                    // Let the reunion finish (and give its "Singing at the east dock!" card a moment).
                    if (ChapterOne.CutscenePlaying || DialogueBox.IsOpen) { _pendingAt = -1f; return; }
                    if (_pendingAt < 0f) _pendingAt = Time.time + 6f;
                    if (Time.time >= _pendingAt && Night() > 0.3f) StartCoroutine(Fall(true));
                    break;
                case State.Landed:
                    UpdateCrater(pc);
                    break;
            }
        }

        private static float Night() => DayNightCycle.Instance != null ? DayNightCycle.Instance.NightAmount : 1f;

        // ------------------------------------------------------------ the shooting star

        private IEnumerator Fall(bool fresh)
        {
            _state = State.Falling;
            _site = ChooseSite();
            var pc = PlayerController.Instance;
            Vector3 asa = pc != null ? pc.transform.position : _site;
            bool near = (asa - _site).magnitude < 70f;
            bool shot = near && pc != null && !pc.InputLocked && !pc.IsOnBoat && !ChapterOne.CutscenePlaying && !DialogueBox.IsOpen;
            bool lockedHere = false;

            Vector3 toSite = asa - _site;
            toSite.y = 0f;
            toSite = toSite.sqrMagnitude > 0.01f ? -toSite.normalized : Vector3.forward; // from Asa towards the site
            Vector3 side = Vector3.Cross(Vector3.up, toSite);
            Vector3 start = _site + toSite * 60f - side * 45f + Vector3.up * 70f;

            if (shot)
            {
                lockedHere = true;
                pc.InputLocked = true;
                _anchor.SetPositionAndRotation(asa, Quaternion.LookRotation(toSite, Vector3.up));
                ThirdPersonCamera.Instance?.PlayCinematic(_anchor, new Vector3(-0.9f, 1.3f, -2.6f), new Vector3(-0.7f, 1.1f, -2.1f), 2.2f, 4.6f);
                yield return Wait(0.5f);
            }

            // Streak down across the sky.
            var star = new GameObject("Shooting Star");
            star.transform.position = start;
            var trail = star.AddComponent<TrailRenderer>();
            if (trailMaterial != null) trail.sharedMaterial = trailMaterial;
            trail.time = 0.9f;
            trail.minVertexDistance = 0.5f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            trail.widthMultiplier = 0.9f;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.97f, 0.85f), 0f), new GradientColorKey(new Color(1f, 0.75f, 0.35f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            GameAudio.Play(GameAudio.Sfx.Swing, _site, 0.6f, 0.45f);
            const float travel = 1.7f;
            for (float t = 0f; t < travel; t += Time.deltaTime)
            {
                float u = t / travel;
                Vector3 p = Vector3.Lerp(start, _site + Vector3.up * 0.2f, u * u * (1.4f - 0.4f * u));
                star.transform.position = p;
                StarlightPurr.Sparkle(p, 2, 0.4f, 0f, Mathf.Lerp(1.4f, 0.35f, u));
                yield return null;
            }
            star.transform.position = _site + Vector3.up * 0.2f;

            // Impact: a soft flash and a ring of gold, and the crater is there.
            ShowCrater();
            GameFX.Ring(_site + Vector3.up * 0.05f, new Color(1f, 0.85f, 0.5f), 4f, 40, 0.35f);
            StarlightPurr.Sparkle(_site + Vector3.up * 0.3f, 30, 0.4f, 1.6f, 0.08f);
            GameAudio.Play(GameAudio.Sfx.Bonk, _site, 0.7f, 0.5f);
            GameAudio.Play(GameAudio.Sfx.Restore, _site, 0.5f, 1.5f);
            if (near) ThirdPersonCamera.Instance?.Shake(0.06f);
            Destroy(star, 1.2f);

            if (fresh || near) HUD.ShowMessage("A shooting star fell into the north woods, close by!", 3.5f);
            else HUD.ShowMessage("A shooting star streaks down into Home Island's north woods...", 3.5f);
            if (shot) yield return Wait(1.6f);
            if (lockedHere && pc != null && !DialogueBox.IsOpen && !ChapterOne.CutscenePlaying) pc.InputLocked = false;
            _state = State.Landed;
        }

        private Vector3 ChooseSite()
        {
            Vector3 cage = Vector3.positiveInfinity;
            var c = FindFirstObjectByType<SilenceCage>(FindObjectsInactive.Include);
            if (c != null) cage = c.transform.position;
            Vector3 w = _warden != null ? _warden.transform.position : fallbackSite;
            for (int i = -1; i < WardenOffsets.Length; i++)
            {
                Vector3 cand = i < 0 ? fallbackSite : w + WardenOffsets[i];
                if (!OpenGround(cand, out Vector3 g)) continue;
                if (Flat(g - cage).magnitude < 4.5f || Flat(g - w).magnitude < 3.5f) continue;
                return g;
            }
            return OpenGround(fallbackSite, out Vector3 f) ? f : fallbackSite;
        }

        /// <summary>The island's own ground (nothing standing on it), above the sea, with room around it.</summary>
        private static bool OpenGround(Vector3 p, out Vector3 ground)
        {
            ground = p;
            var hits = Physics.RaycastAll(new Vector3(p.x, p.y + 40f, p.z), Vector3.down, 90f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Collider top = null;
            foreach (var h in hits)
            {
                if (h.collider == null || h.collider.GetComponentInParent<PlayerController>() != null) continue;
                if (h.distance < best) { best = h.distance; ground = h.point; top = h.collider; }
            }
            if (top == null || top.GetComponentInParent<IslandGenerator>() == null) return false;
            var o = OceanSystem.Instance;
            if (o != null && ground.y < o.HeightAt(ground) + 0.3f) return false;
            foreach (var col in Physics.OverlapSphere(ground + Vector3.up * 0.75f, 0.85f, ~0, QueryTriggerInteraction.Ignore))
                if (col != null && col.GetComponentInParent<IslandGenerator>() == null && col.GetComponentInParent<PlayerController>() == null) return false;
            return true;
        }

        // ------------------------------------------------------------ the crater

        private void ShowCrater()
        {
            if (crater == null) return;
            crater.transform.position = _site;
            crater.SetActive(true);
            if (starBall != null) { starBall.gameObject.SetActive(true); starBall.localScale = _ballScale; }
            if (craterGlow != null) craterGlow.localScale = _glowScale;
            if (_light == null)
            {
                var go = new GameObject("Starfall Light");
                go.transform.SetParent(crater.transform, false);
                go.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                _light = go.AddComponent<Light>();
                _light.type = LightType.Point;
                _light.range = 4.5f;
                _light.color = new Color(1f, 0.82f, 0.5f);
                _light.shadows = LightShadows.None;
            }
            _light.intensity = 1.3f;
            _light.enabled = true;
        }

        private void HideCrater()
        {
            if (crater != null) crater.SetActive(false);
        }

        private void UpdateCrater(PlayerController pc)
        {
            float t = Time.time;
            if (starBall != null) starBall.localScale = _ballScale * (1f + 0.06f * Mathf.Sin(t * 2.4f));
            if (_light != null) _light.intensity = 1.2f + 0.15f * Mathf.Sin(t * 2.4f);
            _sparkT -= Time.deltaTime;
            if (_sparkT <= 0f)
            {
                _sparkT = 0.18f;
                StarlightPurr.Sparkle(_site + Vector3.up * 0.15f + Random.insideUnitSphere * 0.5f, 1, 0.05f, 0.5f, 0.05f);
            }

            Vector3 d = pc.transform.position - _site;
            float dy = d.y;
            d.y = 0f;
            float dist = d.magnitude;
            if (!_hinted && dist < 18f)
            {
                _hinted = true;
                HUD.Caption("[A soft purring comes from the glowing crater]", 3f);
            }
            if (dist > promptRadius || Mathf.Abs(dy) > 2f || !StarlightPurr.InteractFree(pc)) return;
            _prompt = true;
            if (dist <= autoRadius || GameInput.Current.InteractPressed) StartCoroutine(Adopt(pc));
        }

        private IEnumerator Adopt(PlayerController pc)
        {
            _state = State.Adopting;
            _prompt = false;
            bool lockedHere = !pc.InputLocked;
            pc.InputLocked = true;

            Vector3 asa = pc.transform.position;
            Vector3 toAsa = asa - _site;
            toAsa.y = 0f;
            toAsa = toAsa.sqrMagnitude > 0.01f ? toAsa.normalized : Vector3.back;
            if (pc.visual != null) pc.visual.rotation = Quaternion.LookRotation(-toAsa, Vector3.up);
            _anchor.SetPositionAndRotation(_site, Quaternion.LookRotation(toAsa, Vector3.up));
            var cam = ThirdPersonCamera.Instance;
            var startOff = new Vector3(1.5f, 0.9f, 2.1f);
            var endOff = new Vector3(1.0f, 0.65f, 1.5f);
            cam?.PlayCinematic(_anchor, startOff, endOff, 0.25f, 12f);
            HUD.Caption("[The ball of starlight stirs]", 2.5f);

            // The ball brightens and rises a little...
            GameAudio.Play(GameAudio.Sfx.Restore, _site, 0.5f, 1.4f);
            for (float t = 0f; t < 0.7f; t += Time.deltaTime)
            {
                if (starBall != null) starBall.localScale = _ballScale * (1f + 0.3f * (t / 0.7f));
                yield return null;
            }

            // ...and uncurls into a kitten while it fades.
            if (pet != null) pet.StartCoroutine(pet.PlayBirth(_site, asa));
            for (float t = 0f; t < 1.3f; t += Time.deltaTime)
            {
                float u = t / 1.3f;
                if (starBall != null) starBall.localScale = _ballScale * Mathf.Lerp(1.3f, 0.05f, u * u);
                yield return null;
            }
            if (starBall != null) starBall.gameObject.SetActive(false);
            float guard = 0f;
            while (pet != null && pet.BirthPlaying && guard < 15f) { guard += Time.deltaTime; yield return null; }

            // "Starlight Purr has chosen you!"
            GameAudio.Play(GameAudio.Sfx.SongLearned, Vector3.zero, 0.8f, 1.1f);
            StarlightPurr.Sparkle(asa + Vector3.up * 0.6f, 24, 0.5f, 1.2f, 0.07f);
            HUD.ShowMessage("Starlight Purr has chosen you!", 4f);
            bool done = false;
            if (!DialogueBox.Open("Starlight Purr", new[]
                {
                    "A kitten made of starlight, fallen from the night sky. She has chosen you!",
                    "Asa calls her \"Purr\". She'll follow him everywhere, and her stars light the way after dark.",
                }, new Color(1f, 0.82f, 0.45f), this, 2.2f, () => done = true))
            {
                done = true;
                yield return Wait(2.5f);
            }
            while (!done) yield return null;

            // The crater fades away.
            if (cam != null && cam.InCinematic) cam.PlayCinematic(_anchor, endOff, endOff, 0.25f, 0.01f);
            if (lockedHere && !DialogueBox.IsOpen && !ChapterOne.CutscenePlaying) pc.InputLocked = false;
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                float u = 1f - t / 1.5f;
                if (craterGlow != null) craterGlow.localScale = _glowScale * Mathf.Max(0.01f, u);
                if (_light != null) _light.intensity = 1.2f * u;
                yield return null;
            }
            HideCrater();
            _state = State.Done;
        }

        private void OnGUI()
        {
            if (!_prompt || _state != State.Landed) return;
            StarlightPurr.DrawWorldPrompt("Look closer", _site + Vector3.up * 0.8f);
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
