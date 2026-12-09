using System.Collections.Generic;
using Hollow.Core;
using UnityEngine;

namespace Hollow.BossSide.Boss
{
    /// <summary>
    /// The Hallowed Summoner: a floating caster driven by an explicit finite state machine.
    ///
    ///   Dormant -> Intro -> Idle -> (choose attack)
    ///     Flame Throw:  ThrowCharge (floats down) -> ThrowRelease -> ThrowRecover -> Idle (drifts back up)
    ///     Rising Slam:  Rise -> SlamCharge -> SlamDrop -> Slam -> SlamRecover -> Return -> Idle
    ///     Dash:         DashCharge (sinks to the Knight's height, shimmers) -> Dash (lunges sideways
    ///                   past the Knight, hurting on contact) -> DashRecover -> Idle
    ///   any  -> PhaseShift -> Idle   (once, the moment it reaches half health: untouchable, the
    ///                                 Knight is held and the camera turns to it while it cries out)
    ///   any  -> Dead                 (health 0)
    ///
    /// Phase 2 shortens every charge-up and changes the slam's flame pattern from fixed
    /// spots with safe gaps to random marked spots. The boss talks to the rest of the game
    /// only through GameEvents (intro finished, health, phase, death). Its sounds (SummonerAudio)
    /// listen to the C# events below.
    ///
    /// Transform origin = the tip of the tail while floating, the floor while slamming.
    /// Sprites face right; the visual is mirrored to face the Knight.
    /// </summary>
    public class HallowedSummoner : MonoBehaviour, IDamageable
    {
        public enum State
        {
            Dormant, Intro, Idle, ThrowCharge, ThrowRelease, ThrowRecover,
            Rise, SlamCharge, SlamDrop, Slam, SlamRecover, Return, PhaseShift, Dead,
            DashCharge, Dash, DashRecover
        }

        enum Attack { None, Throw, Slam, Dash }

        [Header("Parts (set by the setup tool)")]
        [SerializeField] BossSprites sprites;
        [SerializeField] SpriteAnimator anim;
        [SerializeField] SpriteRenderer body;
        [SerializeField] BoxCollider2D hurtCollider;
        [SerializeField] Hitbox contactHitbox;
        [SerializeField] BossFlame flameTemplate;
        [SerializeField] SpriteRenderer chargeGlow;
        [SerializeField] SpriteRenderer markerTemplate;

        [Header("Health")]
        [Tooltip("Only used if Difficulty By Run is empty.")]
        [SerializeField] int maxHealth = 40;
        [Tooltip("Phase 2 starts when health drops to this fraction of max health.")]
        [SerializeField, Range(0.1f, 0.9f)] float phase2At = 0.5f;

        [System.Serializable]
        public struct RunTier
        {
            [Tooltip("The boss's max health in this fight.")]
            public int health;
            [Tooltip("Masks the Knight loses per hit (contact and flames).")]
            public int damage;
            public RunTier(int health, int damage) { this.health = health; this.damage = damage; }
        }

        [Header("Difficulty by run")]
        [Tooltip("Row 1 is the first fight of a run, row 2 the rematch after the first kill, and so on. " +
                 "Past the last row, the last row repeats. Dying starts a new run, back at row 1.")]
        [SerializeField] RunTier[] difficultyByRun =
        {
            new RunTier(40, 1), new RunTier(60, 1), new RunTier(80, 1),
            new RunTier(100, 2), new RunTier(140, 2), new RunTier(160, 2),
            new RunTier(180, 3), new RunTier(220, 3), new RunTier(260, 3),
        };

        [Header("Arena (world units)")]
        [SerializeField] float arenaMinX = 3f;
        [SerializeField] float arenaMaxX = 43f;
        [SerializeField] float hoverY = 0.5f;
        [SerializeField] float riseY = 7.5f;

        [Header("Intro")]
        [SerializeField] float introWait = 0.8f;
        [SerializeField] float descendTime = 1.6f;

        [Header("Movement")]
        [SerializeField] float driftSpeed = 3.5f;
        [SerializeField] Vector2 preferredDistance = new Vector2(6f, 10f);
        [SerializeField] Vector2 idleTime = new Vector2(0.9f, 1.5f);

        [Header("Flame Throw")]
        [SerializeField] float throwChargeTime = 0.9f;
        [SerializeField] float throwRecoverTime = 0.9f;
        [SerializeField] float flameSpeed = 15f;
        [Tooltip("Size of the thrown flame (1 = the slam's flames).")]
        [SerializeField] float throwFlameSize = 1.8f;
        [Tooltip("Height the thrown flame flies at. The boss lowers itself during the charge so its hand is at this height.")]
        [SerializeField] float throwLaneY = 1.0f;
        [Tooltip("Seconds the boss takes to float down at the start of the charge (never longer than the charge).")]
        [SerializeField] float throwDescendTime = 0.35f;
        [Tooltip("Where the flame appears, relative to the origin, when facing right.")]
        [SerializeField] Vector2 handOffset = new Vector2(2.2f, 2.4f);
        [Tooltip("Where the charging flame glows, relative to the origin, when facing right.")]
        [SerializeField] Vector2 glowOffset = new Vector2(0.9f, 2.3f);
        [SerializeField] float glowScale = 0.3f;

        [Header("Rising Slam")]
        [SerializeField] float riseTime = 0.6f;
        [SerializeField] float slamChargeTime = 1.1f;
        [SerializeField] float dropSpeed = 32f;
        [SerializeField] float slamRecoverTime = 1.0f;
        [SerializeField] float returnTime = 0.35f;
        [SerializeField] float eruptSpeed = 16f;
        [SerializeField] float slamShake = 0.7f;
        [Tooltip("Phase 1: flames on both sides at this spacing (the gaps between them are safe).")]
        [SerializeField] float patternSpacing = 2.6f;
        [SerializeField] int patternPerSide = 4;
        [Tooltip("Phase 2: number of random flame spots (one is always under the Knight).")]
        [SerializeField] int randomCount = 8;
        [SerializeField] float randomMinGap = 2.2f;

        [Header("Dash (frames 11-16)")]
        [Tooltip("How often the boss picks the dash; the throw and the slam share the rest.")]
        [SerializeField, Range(0f, 1f)] float dashWeight = 0.3f;
        [Tooltip("Seconds of warning (the boss sinks and shimmers). Phase 2 shortens it like the other charge-ups.")]
        [SerializeField] float dashChargeTime = 0.75f;
        [Tooltip("Height of the boss's body during the dash: low enough to hit a Knight on the ground, low enough to jump over.")]
        [SerializeField] float dashLaneY = 1.3f;
        [SerializeField] float dashSpeed = 30f;
        [Tooltip("The dash aims this far past the Knight...")]
        [SerializeField] float dashOvershoot = 5f;
        [Tooltip("...but always travels between these distances (and stops at the arena's edge).")]
        [SerializeField] Vector2 dashDistance = new Vector2(8f, 18f);
        [SerializeField] float dashRecoverTime = 0.6f;
        [Tooltip("The boss's hit area during the dash, relative to its origin when facing right (the body is horizontal).")]
        [SerializeField] Vector2 dashHurtSize = new Vector2(3f, 1.3f);
        [SerializeField] Vector2 dashHurtOffset = new Vector2(-0.6f, 2.4f);

        [Header("Phase 2")]
        [Tooltip("Charge-ups take this fraction of their phase 1 time.")]
        [SerializeField, Range(0.3f, 1f)] float phase2ChargeScale = 0.6f;
        [SerializeField, Range(0.3f, 1f)] float phase2IdleScale = 0.75f;
        [Tooltip("The transition at half health: the boss can't be hurt, the Knight is held and the camera looks at the boss this long.")]
        [SerializeField] float phaseShiftTime = 2.6f;

        [Header("Look")]
        [Tooltip("With the Hollow/Sprite Lit FX material on the body, a hit flashes it white for this long.")]
        [SerializeField] float hitFlashTime = 0.12f;
        [SerializeField, Range(0f, 1f)] float hitFlashAmount = 0.8f;
        [Tooltip("Without that material: a hit tints the body this colour instead.")]
        [SerializeField] Color hitTint = new Color(0.55f, 0.55f, 0.68f);
        [SerializeField] float hitTintTime = 0.07f;
        [SerializeField] float bobAmount = 0.1f;

        [Header("Debug")]
        [SerializeField] bool logStates = true;

        // ---------- runtime ----------

        State state = State.Dormant;
        float stateTime;
        int introStep;
        float stateDuration;
        Vector2 moveFrom, moveTo;

        int health;
        int phase2Health;
        int damage = 1;
        int phase = 1;
        float facing = 1f;
        Attack lastAttack;
        int sameAttackCount;
        float tintUntil;
        static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        MaterialPropertyBlock flashBlock;
        bool canFlash, shimmering;
        float flashStart = -1f, flashLength, flashPeak;
        float contactCycle;

        readonly List<BossFlame> flames = new List<BossFlame>();
        readonly List<SpriteRenderer> markers = new List<SpriteRenderer>();
        readonly List<float> eruptXs = new List<float>();
        Transform projectileRoot;
        Vector2 hoverHurtSize, hoverHurtOffset;

        /// <summary>Raised after every state change, with the state's planned length (the charge time for the charges).</summary>
        public event System.Action<State, float> StateEntered;
        /// <summary>Raised when the boss notices the Knight during its intro.</summary>
        public event System.Action Noticed;
        /// <summary>Raised when the thrown flame leaves the hand.</summary>
        public event System.Action<BossFlame> FlameThrown;

        public State CurrentState => state;
        public int Health => health;
        public int Phase => phase;
        /// <summary>Which fight of the run this is: 1 = the first, 2 = the first rematch, ...</summary>
        public int Run => GameSession.BossKills + 1;
        public int MaxHealth => maxHealth;
        public int Damage => damage;
        public Team Team => Team.Boss;
        public bool IsInvulnerable => state == State.Dormant || state == State.Intro ||
                                      state == State.PhaseShift || state == State.Dead;

        // ---------- setup ----------

        /// <summary>Health and damage for this fight of the run, from the Difficulty By Run table.</summary>
        void ApplyDifficulty()
        {
            if (difficultyByRun != null && difficultyByRun.Length > 0)
            {
                var tier = difficultyByRun[Mathf.Clamp(GameSession.BossKills, 0, difficultyByRun.Length - 1)];
                maxHealth = Mathf.Max(2, tier.health);
                damage = Mathf.Max(1, tier.damage);
            }
            phase2Health = Mathf.Clamp(Mathf.RoundToInt(maxHealth * phase2At), 1, maxHealth - 1);

            // Everything that hurts the Knight: touching the boss, and every flame (cloned from the template).
            if (contactHitbox != null) contactHitbox.Damage = damage;
            if (flameTemplate != null && flameTemplate.TryGetComponent(out Hitbox flameHitbox)) flameHitbox.Damage = damage;

            if (logStates) Debug.Log($"[Summoner] Run {Run}: {maxHealth} HP, phase 2 at {phase2Health}, {damage} damage per hit.", this);
        }

        void Awake()
        {
            ApplyDifficulty();
            health = maxHealth;
            projectileRoot = new GameObject("Summoner Projectiles").transform;
            if (flameTemplate != null) flameTemplate.gameObject.SetActive(false);
            if (markerTemplate != null) markerTemplate.gameObject.SetActive(false);
            if (chargeGlow != null) chargeGlow.enabled = false;
            if (contactHitbox != null) contactHitbox.gameObject.SetActive(false);
            if (hurtCollider != null) { hoverHurtSize = hurtCollider.size; hoverHurtOffset = hurtCollider.offset; }
            if (anim != null && sprites != null) anim.Play(sprites.idle);
            canFlash = body != null && body.sharedMaterial != null && body.sharedMaterial.HasProperty(FlashAmountId);
            flashBlock = new MaterialPropertyBlock();
        }

        void OnEnable() => GameEvents.EncounterStarted += OnEncounterStarted;
        void OnDisable() => GameEvents.EncounterStarted -= OnEncounterStarted;

        void OnDestroy()
        {
            if (projectileRoot != null) Destroy(projectileRoot.gameObject);
        }

        void OnEncounterStarted()
        {
            if (state == State.Dormant) Enter(State.Intro);
        }

        // ---------- state machine ----------

        void Enter(State next)
        {
            if (logStates) Debug.Log($"[Summoner] {state} -> {next} (HP {health}/{maxHealth}, phase {phase})", this);
            state = next;
            stateTime = 0f;
            if (shimmering && next != State.DashCharge) SetShimmer(0f);

            switch (next)
            {
                case State.Intro:
                    introStep = 0;
                    anim.Play(sprites.idle);
                    break;

                case State.Idle:
                    anim.Play(sprites.idle, 1f, false);
                    SetGroundedPose(false);
                    stateDuration = Random.Range(idleTime.x, idleTime.y) * (phase == 2 ? phase2IdleScale : 1f);
                    break;

                case State.ThrowCharge:
                    FacePlayer();
                    anim.PlayOver(sprites.throwCharge, ChargeTime(throwChargeTime));
                    stateDuration = ChargeTime(throwChargeTime);
                    anim.transform.localPosition = Vector3.zero;   // no bobbing: the hand must line up with the lane
                    moveFrom = transform.position;
                    moveTo = new Vector2(transform.position.x, throwLaneY - handOffset.y);
                    if (chargeGlow != null) chargeGlow.enabled = true;
                    break;

                case State.ThrowRelease:
                    if (chargeGlow != null) chargeGlow.enabled = false;
                    anim.Play(sprites.throwRelease);
                    ThrowFlame();
                    break;

                case State.ThrowRecover:
                    anim.Play(sprites.throwRecover);
                    stateDuration = throwRecoverTime;
                    break;

                case State.Rise:
                    anim.PlayOver(sprites.rise, riseTime);
                    moveFrom = transform.position;
                    moveTo = new Vector2(transform.position.x, riseY);
                    break;

                case State.SlamCharge:
                    FacePlayer();
                    anim.PlayOver(sprites.slamCharge, ChargeTime(slamChargeTime));
                    stateDuration = ChargeTime(slamChargeTime);
                    PlaceMarkers();
                    break;

                case State.SlamDrop:
                    break;

                case State.Slam:
                    transform.position = new Vector3(transform.position.x, 0f, 0f);
                    SetGroundedPose(true);
                    anim.Play(sprites.slam);
                    Services.Feedback.Shake(Vector2.down, slamShake);
                    Erupt();
                    break;

                case State.SlamRecover:
                    stateDuration = slamRecoverTime;
                    break;

                case State.Return:
                    SetGroundedPose(false);
                    anim.Play(sprites.idle);
                    moveFrom = transform.position;
                    moveTo = new Vector2(transform.position.x, hoverY);
                    break;

                case State.PhaseShift:
                    // Interrupts whatever attack was under way: nothing may hit the held Knight.
                    phase = 2;
                    ClearProjectiles();
                    SetGroundedPose(false);
                    FacePlayer();
                    anim.Play(sprites.notice);
                    stateDuration = Mathf.Max(phaseShiftTime, sprites.notice.Duration + 0.3f);
                    moveFrom = transform.position;
                    moveTo = new Vector2(transform.position.x, hoverY);   // back to hovering from wherever the attack left it
                    Services.Feedback.Shake(Vector2.up, 0.4f);
                    Flash(0.6f, 1f);   // a white burst as it changes
                    GameEvents.BossPhaseChanged?.Invoke(2);
                    GameEvents.BossRoared?.Invoke();
                    GameEvents.BossSpotlight?.Invoke(transform, stateDuration);
                    break;

                case State.Dead:
                    Die();
                    break;

                case State.DashCharge:
                    FacePlayer();   // the direction is locked from here
                    anim.PlayOver(sprites.throwCharge, ChargeTime(dashChargeTime));
                    stateDuration = ChargeTime(dashChargeTime);
                    anim.transform.localPosition = Vector3.zero;
                    moveFrom = transform.position;
                    moveTo = new Vector2(transform.position.x, dashLaneY - dashHurtOffset.y);
                    break;

                case State.Dash:
                {
                    // Aim past the Knight, within the allowed distance and the arena.
                    Transform player = Services.Player;
                    float ahead = player != null ? Mathf.Max(0f, (player.position.x - transform.position.x) * facing) : 0f;
                    float distance = Mathf.Clamp(ahead + dashOvershoot, dashDistance.x, dashDistance.y);
                    float targetX = Mathf.Clamp(transform.position.x + facing * distance, arenaMinX, arenaMaxX);
                    moveFrom = transform.position;
                    moveTo = new Vector2(targetX, transform.position.y);
                    stateDuration = Mathf.Abs(targetX - transform.position.x) / Mathf.Max(1f, dashSpeed);
                    anim.PlayOver(sprites.throwRelease, Mathf.Max(0.15f, stateDuration));
                    SetDashPose();
                    Services.Feedback.Shake(new Vector2(facing, 0f), 0.25f);
                    break;
                }

                case State.DashRecover:
                    SetGroundedPose(false);   // back to the upright hit area
                    anim.Play(sprites.throwRecover);
                    stateDuration = dashRecoverTime;
                    break;
            }

            StateEntered?.Invoke(next, stateDuration);
        }

        void Update()
        {
            stateTime += Time.deltaTime;

            switch (state)
            {
                case State.Dormant:
                    Bob();
                    break;

                case State.Intro: UpdateIntro(); break;

                case State.Idle:
                    FacePlayer();
                    Drift();
                    Bob();
                    if (stateTime >= stateDuration) ChooseAttack();
                    break;

                case State.ThrowCharge:
                    MoveOver(Mathf.Min(throwDescendTime, stateDuration), true);
                    UpdateGlow();
                    if (stateTime >= stateDuration) Enter(State.ThrowRelease);
                    break;

                case State.ThrowRelease:
                    if (anim.IsDone) Enter(State.ThrowRecover);
                    break;

                case State.ThrowRecover:
                    Bob();
                    if (stateTime >= stateDuration) Enter(State.Idle);
                    break;

                case State.Rise:
                    MoveOver(riseTime, true);
                    if (stateTime >= riseTime) Enter(State.SlamCharge);
                    break;

                case State.SlamCharge:
                    Bob();
                    PulseMarkers();
                    if (stateTime >= stateDuration) Enter(State.SlamDrop);
                    break;

                case State.SlamDrop:
                {
                    PulseMarkers();
                    float y = transform.position.y - dropSpeed * Time.deltaTime;
                    if (y <= 0f) Enter(State.Slam);
                    else transform.position = new Vector3(transform.position.x, y, 0f);
                    break;
                }

                case State.Slam:
                    if (anim.IsDone) Enter(State.SlamRecover);
                    break;

                case State.SlamRecover:
                    if (stateTime >= stateDuration) Enter(State.Return);
                    break;

                case State.Return:
                    MoveOver(returnTime, true);
                    if (stateTime >= returnTime) Enter(State.Idle);
                    break;

                case State.DashCharge:
                    MoveOver(Mathf.Min(throwDescendTime, stateDuration), true);
                    SetShimmer(0.3f + 0.25f * Mathf.Sin(stateTime * 30f));   // the warning: a white flicker
                    if (stateTime >= stateDuration) Enter(State.Dash);
                    break;

                case State.Dash:
                    MoveOver(stateDuration, false);   // straight and at full speed
                    if (stateTime >= stateDuration) Enter(State.DashRecover);
                    break;

                case State.DashRecover:
                    if (stateTime >= stateDuration) Enter(State.Idle);   // Idle drifts it back up to hover height
                    break;

                case State.PhaseShift:
                    MoveOver(0.5f, true);
                    if (anim.IsDone && anim.Current == sprites.notice) anim.Play(sprites.idle);
                    if (stateTime >= stateDuration) Enter(State.Idle);
                    break;

                case State.Dead:
                    UpdateDeath();
                    break;
            }

            UpdateContactHitbox();
            UpdateTint();
            UpdateFlash();
        }

        void UpdateIntro()
        {
            switch (introStep)
            {
                case 0:   // floating, hasn't noticed the Knight yet
                    Bob();
                    if (stateTime >= introWait) { introStep = 1; stateTime = 0f; FacePlayer(); anim.Play(sprites.notice); Noticed?.Invoke(); }
                    break;
                case 1:   // notices
                    if (anim.IsDone) { introStep = 2; stateTime = 0f; anim.Play(sprites.idle); moveFrom = transform.position; moveTo = new Vector2(transform.position.x, hoverY); }
                    break;
                case 2:   // lowers itself
                    MoveOver(descendTime, true);
                    if (stateTime >= descendTime)
                    {
                        GameEvents.BossIntroFinished?.Invoke();
                        GameEvents.BossHealthChanged?.Invoke(health, maxHealth);
                        GameEvents.BossPhaseChanged?.Invoke(1);
                        Enter(State.Idle);
                    }
                    break;
            }
        }

        void ChooseAttack()
        {
            Transform player = Services.Player;
            float dx = player != null ? player.position.x - transform.position.x : 8f;
            float distance = Mathf.Abs(dx);

            // Far away: mostly throws. Close: mostly slams. The dash needs room to run toward the Knight.
            float room = dx >= 0f ? arenaMaxX - transform.position.x : transform.position.x - arenaMinX;
            float throwW = (1f - dashWeight) * (distance > 7f ? 0.65f : 0.35f);
            float slamW = (1f - dashWeight) - throwW;
            float dashW = room >= dashDistance.x * 0.75f ? dashWeight : 0f;

            // Never the same attack more than twice in a row.
            if (sameAttackCount >= 2)
            {
                if (lastAttack == Attack.Throw) throwW = 0f;
                else if (lastAttack == Attack.Slam) slamW = 0f;
                else if (lastAttack == Attack.Dash) dashW = 0f;
            }

            float r = Random.value * (throwW + slamW + dashW);
            Attack pick = r < throwW ? Attack.Throw : r < throwW + slamW ? Attack.Slam : Attack.Dash;
            sameAttackCount = pick == lastAttack ? sameAttackCount + 1 : 1;
            lastAttack = pick;

            Enter(pick == Attack.Throw ? State.ThrowCharge : pick == Attack.Slam ? State.Rise : State.DashCharge);
        }

        float ChargeTime(float phase1Time) => phase == 2 ? phase1Time * phase2ChargeScale : phase1Time;

        // ---------- movement ----------

        void Drift()
        {
            Transform player = Services.Player;
            if (player == null) return;
            float px = player.position.x;
            float side = Mathf.Sign(transform.position.x - px);
            if (side == 0f) side = 1f;
            float wanted = px + side * Mathf.Clamp(Mathf.Abs(transform.position.x - px), preferredDistance.x, preferredDistance.y);
            if (wanted < arenaMinX || wanted > arenaMaxX)   // cornered: go to the other side of the Knight
                wanted = px - side * preferredDistance.x;
            wanted = Mathf.Clamp(wanted, arenaMinX, arenaMaxX);

            Vector3 p = transform.position;
            p.x = Mathf.MoveTowards(p.x, wanted, driftSpeed * Time.deltaTime);
            p.y = Mathf.MoveTowards(p.y, hoverY, driftSpeed * Time.deltaTime);
            transform.position = p;
        }

        void MoveOver(float seconds, bool smooth)
        {
            float t = seconds > 0f ? Mathf.Clamp01(stateTime / seconds) : 1f;
            if (smooth) t = t * t * (3f - 2f * t);
            transform.position = Vector2.Lerp(moveFrom, moveTo, t);
        }

        void Bob()
        {
            if (anim == null) return;
            anim.transform.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 2.2f) * bobAmount, 0f);
        }

        void FacePlayer()
        {
            Transform player = Services.Player;
            if (player == null) return;
            float dx = player.position.x - transform.position.x;
            if (Mathf.Abs(dx) > 0.2f) facing = Mathf.Sign(dx);
            if (body != null) body.flipX = facing < 0f;
        }

        Vector2 Mirrored(Vector2 offset) => (Vector2)transform.position + new Vector2(offset.x * facing, offset.y);

        /// <summary>Floating and slamming poses need different hurtboxes (origin moves from tail tip to floor).</summary>
        void SetGroundedPose(bool grounded)
        {
            if (anim != null) anim.transform.localPosition = Vector3.zero;
            if (hurtCollider == null) return;
            if (grounded)
            {
                hurtCollider.size = new Vector2(2.4f, 2.6f);
                hurtCollider.offset = new Vector2(0f, 1.3f);
            }
            else
            {
                hurtCollider.size = hoverHurtSize;
                hurtCollider.offset = hoverHurtOffset;
            }
            if (contactHitbox != null && contactHitbox.TryGetComponent(out BoxCollider2D contact))
            {
                contact.size = hurtCollider.size * 0.75f;
                contact.offset = hurtCollider.offset;
            }
        }

        // ---------- Flame Throw ----------

        void UpdateGlow()
        {
            if (chargeGlow == null) return;
            float k = stateDuration > 0f ? Mathf.Clamp01(stateTime / stateDuration) : 1f;
            chargeGlow.transform.position = Mirrored(glowOffset);
            chargeGlow.transform.rotation = Quaternion.Euler(0f, 0f, facing > 0f ? 0f : 180f);
            float pulse = 1f + Mathf.Sin(Time.time * 30f) * 0.08f;
            chargeGlow.transform.localScale = Vector3.one * glowScale * Mathf.Lerp(0.2f, 1f, k) * pulse;
            chargeGlow.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.3f, 1f, k));
        }

        void ThrowFlame()
        {
            // The boss has floated down so its hand is at the lane height: the flame flies straight
            // sideways toward the Knight's side (facing was locked when the charge began). Jump over it.
            Vector2 from = Mirrored(handOffset);
            var flame = GetFlame();
            if (flame == null) return;
            flame.Launch(from, new Vector2(facing * flameSpeed, 0f), 4f, 0f, throwFlameSize);
            FlameThrown?.Invoke(flame);
        }

        // ---------- Rising Slam ----------

        void PlaceMarkers()
        {
            eruptXs.Clear();
            float bx = transform.position.x;

            if (phase == 1)
            {
                // Pattern A: fixed spots on both sides; the gaps between them are safe.
                for (int k = 1; k <= patternPerSide; k++)
                {
                    TryAddSpot(bx - k * patternSpacing);
                    TryAddSpot(bx + k * patternSpacing);
                }
            }
            else
            {
                // Pattern C: random spots, one always under the Knight, each marked first.
                Transform player = Services.Player;
                if (player != null) TryAddSpot(player.position.x);
                int guard = 0;
                while (eruptXs.Count < randomCount && guard++ < 200)
                {
                    float x = Random.Range(arenaMinX - 1.5f, arenaMaxX + 1.5f);
                    bool clear = true;
                    foreach (float e in eruptXs) if (Mathf.Abs(e - x) < randomMinGap) { clear = false; break; }
                    if (clear) TryAddSpot(x);
                }
            }

            for (int i = 0; i < eruptXs.Count; i++)
            {
                var m = GetMarker(i);
                if (m == null) continue;
                m.transform.position = new Vector3(eruptXs[i], 0.3f, 0f);
                m.gameObject.SetActive(true);
            }
        }

        void TryAddSpot(float x)
        {
            if (x < arenaMinX - 1.5f || x > arenaMaxX + 1.5f) return;
            eruptXs.Add(x);
        }

        void PulseMarkers()
        {
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 14f);
            foreach (var m in markers)
            {
                if (!m.gameObject.activeSelf) continue;
                var c = m.color; c.a = pulse; m.color = c;
            }
        }

        void HideMarkers()
        {
            foreach (var m in markers) m.gameObject.SetActive(false);
        }

        void Erupt()
        {
            HideMarkers();
            foreach (float x in eruptXs)
                GetFlame()?.Launch(new Vector2(x, 0.35f), new Vector2(0f, eruptSpeed), 2.5f, 0.1f);
            eruptXs.Clear();
        }

        // ---------- pools ----------

        BossFlame GetFlame()
        {
            if (flameTemplate == null) return null;
            foreach (var f in flames) if (!f.Active) return f;
            var copy = Instantiate(flameTemplate, projectileRoot);
            copy.name = "Flame";
            flames.Add(copy);
            return copy;
        }

        SpriteRenderer GetMarker(int index)
        {
            if (markerTemplate == null) return null;
            while (markers.Count <= index)
            {
                var copy = Instantiate(markerTemplate, projectileRoot);
                copy.name = "Flame Marker";
                markers.Add(copy);
            }
            return markers[index];
        }

        void ClearProjectiles()
        {
            foreach (var f in flames) f.Despawn();
            HideMarkers();
            eruptXs.Clear();
            if (chargeGlow != null) chargeGlow.enabled = false;
        }

        // ---------- damage ----------

        public void TakeDamage(DamageInfo info)
        {
            if (IsInvulnerable) return;
            health = Mathf.Max(0, health - Mathf.Max(1, info.Amount));

            // The hit that reaches half health stops there, and phase 2 begins at once.
            bool shift = phase == 1 && phase2Health > 0 && health <= phase2Health;
            if (shift) health = phase2Health;

            GameEvents.BossHealthChanged?.Invoke(health, maxHealth);
            if (canFlash) Flash(hitFlashTime, hitFlashAmount);
            else
            {
                tintUntil = Time.time + hitTintTime;
                if (body != null) body.color = hitTint;
            }

            if (health == 0) { Enter(State.Dead); return; }
            if (shift) Enter(State.PhaseShift);
        }

        void UpdateTint()
        {
            if (state == State.Dead || body == null || tintUntil <= 0f || Time.time < tintUntil) return;
            tintUntil = 0f;
            body.color = Color.white;
        }

        /// <summary>Sets the body's white flash directly (the dash warning's flicker). 0 turns it off.</summary>
        void SetShimmer(float amount)
        {
            if (!canFlash) return;
            shimmering = amount > 0f;
            body.GetPropertyBlock(flashBlock);
            flashBlock.SetFloat(FlashAmountId, amount);
            body.SetPropertyBlock(flashBlock);
        }

        /// <summary>The dash frames are horizontal: a long, low hit area instead of the upright one.</summary>
        void SetDashPose()
        {
            if (anim != null) anim.transform.localPosition = Vector3.zero;
            if (hurtCollider == null) return;
            hurtCollider.size = dashHurtSize;
            hurtCollider.offset = new Vector2(dashHurtOffset.x * facing, dashHurtOffset.y);
            if (contactHitbox != null && contactHitbox.TryGetComponent(out BoxCollider2D contact))
            {
                contact.size = dashHurtSize * 0.85f;
                contact.offset = hurtCollider.offset;
            }
        }

        /// <summary>Flashes the body toward white (needs the Hollow/Sprite Lit FX shader), fading over the given time.</summary>
        void Flash(float seconds, float amount)
        {
            if (!canFlash) return;
            flashStart = Time.time;
            flashLength = Mathf.Max(0.01f, seconds);
            flashPeak = amount;
        }

        void UpdateFlash()
        {
            if (!canFlash || flashStart < 0f) return;
            float k = 1f - (Time.time - flashStart) / flashLength;
            if (k <= 0f) { k = 0f; flashStart = -1f; }
            body.GetPropertyBlock(flashBlock);
            flashBlock.SetFloat(FlashAmountId, flashPeak * k);
            body.SetPropertyBlock(flashBlock);
        }

        void UpdateContactHitbox()
        {
            if (contactHitbox == null) return;
            bool armed = state != State.Dormant && state != State.Intro && state != State.Dead &&
                         state != State.PhaseShift;   // the Knight is held still during the transition
            if (!armed) { if (contactHitbox.gameObject.activeSelf) contactHitbox.gameObject.SetActive(false); return; }

            // Re-arm now and then, so staying inside the boss keeps hurting (the Knight's i-frames still apply).
            contactCycle += Time.deltaTime;
            if (!contactHitbox.gameObject.activeSelf || contactCycle >= 0.5f)
            {
                contactCycle = 0f;
                contactHitbox.gameObject.SetActive(false);
                contactHitbox.gameObject.SetActive(true);
            }
        }

        // ---------- death ----------

        void Die()
        {
            ClearProjectiles();
            if (hurtCollider != null) hurtCollider.enabled = false;
            if (contactHitbox != null) contactHitbox.gameObject.SetActive(false);
            moveFrom = transform.position;
            if (body != null) body.color = Color.white;
            Flash(0.5f, 1f);
            Services.Feedback.Shake(Vector2.down, 0.6f);
            GameEvents.BossDied?.Invoke();
        }

        void UpdateDeath()
        {
            // Freeze for a moment, then sink to the floor and fade away.
            if (stateTime < 0.4f || body == null) return;
            float t = Mathf.Clamp01((stateTime - 0.4f) / 1.6f);
            float y = Mathf.Lerp(moveFrom.y, 0f, t * t);
            transform.position = new Vector3(transform.position.x, y, 0f);
            body.color = new Color(1f, 1f, 1f, 1f - t);
            if (t >= 1f) gameObject.SetActive(false);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0.2f, 0.8f);
            Gizmos.DrawLine(new Vector3(arenaMinX, hoverY), new Vector3(arenaMaxX, hoverY));
            Gizmos.DrawLine(new Vector3(arenaMinX, riseY), new Vector3(arenaMaxX, riseY));
            Gizmos.DrawWireSphere(Mirrored(handOffset), 0.2f);
        }
    }
}
