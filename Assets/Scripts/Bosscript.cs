// System.Collections.Generic gives us List<...>, a list that can grow and shrink.
using System.Collections.Generic;
// UnityEngine = all Unity types (MonoBehaviour, Rigidbody2D, Vector2, Time, Random, ...).
using UnityEngine;

// ============================================================================
// Bosscript
// Goes on the ROOT Boss GameObject.
//  - Sleeps until Wake() is called (BossRoomTrigger does that when you enter the room).
//  - Keeps its distance from the player and ALWAYS turns to face the player
//    (the whole boss rotates, in any direction).
//  - Picks a random attack (never the same one twice in a row):
//      SLAM   - arms up, warning ring on the floor, then a shockwave
//      CHARGE - aims a red lane at you, then rushes along it
//      SUMMON - raises its arms and spawns small enemies
//  - Gets stronger in PHASES as his health drops (66 % and 33 %): faster, shorter
//    cooldowns, and COMBOS (a second attack right after the first one).
//
// How the script is organised: the boss is always in exactly ONE "state"
// (see the State list below), like a traffic light that is either red, yellow or green.
// Update() and FixedUpdate() look at the current state and decide what to do.
//
//   Asleep -> Moving -> (SlamWindUp | ChargeWindUp | SummonWindUp) -> Recovering -> Moving ...
//                        ChargeWindUp -> Rushing -> Recovering
// ============================================================================

// [RequireComponent] tells Unity this script needs a Rigidbody2D on the same object,
// because we move the boss with physics.
[RequireComponent(typeof(Rigidbody2D))]
public class Bosscript : MonoBehaviour
{
    // An "enum" is a list of names, so we can write State.Moving instead of a number.
    // These are all the things the boss can be busy with.
    private enum State
    {
        Asleep,         // waiting in the room until the player enters
        Moving,         // walking around and keeping his distance
        SlamWindUp,     // arms raised, the warning ring fills up
        ChargeWindUp,   // aiming the red lane at the player
        Rushing,        // running along the lane
        SummonWindUp,   // arms raised, about to spawn enemies
        BoulderWindUp,  // arms raised, about to throw a boulder
        SwipeWindUp,    // short-range spin attack
        Recovering      // short pause after an attack
    }

    // The three attacks. The numbers (0, 1, 2) let us remember the last attack as an int.
    private enum Attack { Slam = 0, Charge = 1, Summon = 2, Boulder = 3, Swipe = 4 }

    // ------------------------------------------------------------------------
    // WAKE UP
    // ------------------------------------------------------------------------

    // [Header("...")] only affects the Inspector: it shows a bold title above the
    // following fields, to keep the settings grouped and easy to read.
    [Header("Wake Up")]
    // True = the boss does nothing until Wake() is called (by BossRoomTrigger).
    public bool startAsleep = true;

    // Seconds after waking up before the first attack.
    public float firstAttackDelay = 1f;

    // ------------------------------------------------------------------------
    // MOVEMENT (keeps its distance)
    // ------------------------------------------------------------------------

    [Header("Movement")]
    // How fast the boss walks (world units per second). The player has speed 5.
    public float moveSpeed = 2.5f;

    // Closer than this: the boss backs away.
    public float minDistance = 4.5f;

    // Farther than this: the boss walks towards the player.
    public float maxDistance = 7.5f;

    // Between min and max the boss slowly circles around the player.
    // [Range(0, 1)] turns the field into a slider. 0.5 = circles at half his walking speed.
    [Range(0f, 1f)] public float strafeSpeedFactor = 0.5f;

    // How many seconds he circles one way before he switches direction.
    public float strafeSwitchTime = 3f;

    // ------------------------------------------------------------------------
    // ATTACK SETTINGS
    // ------------------------------------------------------------------------

    [Header("Attack (general)")]
    // The boss only starts an attack when the player is closer than this.
    public float attackRange = 10f;

    // Time between two attacks (counted from when the previous one starts).
    public float attackCooldown = 2f;

    [Header("Slam")]
    // The slam is only used when the player is this close (the shockwave reaches ~5).
    public float slamRange = 5.5f;

    // How long the boss raises his arms before slamming (the warning ring fills up).
    public float chargeDuration = 1.5f;

    // The shockwave that is created by the slam (BossShockwave prefab).
    public GameObject shockwavePrefab;

    // How long the boss shows the arms-up picture when the shockwave goes out (seconds).
    public float shockwavePoseTime = 0.4f;
    // The running "arms up" coroutine, kept so it can be stopped and restarted.
    private Coroutine shockwavePoseRoutine;

    [Header("Charge (rush)")]
    // Only used when the player is at least this far away.
    public float chargeMinDistance = 3f;

    // How long the boss aims before he runs (seconds).
    public float chargeWindUp = 1f;

    // The lane follows the player until this part of the wind-up, then it is locked.
    // 0.6 = it locks after 60 % of the wind-up time, so you can still dodge sideways.
    [Range(0.1f, 1f)] public float chargeLockFraction = 0.6f;

    // How fast the boss runs while rushing.
    public float chargeSpeed = 14f;

    // The rush is never longer than this.
    public float chargeMaxDistance = 14f;

    // How far past the player's position the rush goes.
    public float chargeOvershoot = 2f;

    // How wide the red lane is drawn.
    public float chargeLaneWidth = 3f;

    // Hearts the player loses when the rushing boss touches him.
    public int chargeDamage = 1;

    // How close the boss' collider must get to the player's collider to count as a hit.
    public float chargeContactDistance = 0.2f;

    // Pause after the rush before the boss walks again.
    public float chargeRecoverTime = 0.8f;

    [Header("Summon")]
    // Drag the Enemy prefab here.
    public GameObject enemyPrefab;

    // Each summon creates a random number of enemies between these two values.
    public int summonMin = 2;
    public int summonMax = 3;

    // The boss will not summon while this many summoned enemies are alive.
    public int maxMinions = 5;

    // How long the boss raises his arms before the enemies appear.
    public float summonWindUp = 1f;

    // The enemies appear at a random distance between these two values around the boss.
    public float summonRadiusMin = 3f;
    public float summonRadiusMax = 5f;

    // Spawn points overlapping these layers (walls) are skipped. Set this to your wall layer.
    // A LayerMask is a list of layers you can tick in the Inspector.
    public LayerMask blockedLayers;

    // ------------------------------------------------------------------------
    // VISUALS
    // ------------------------------------------------------------------------

    [Header("Phase 1 (easier) - phases 2 and 3 use the normal settings above")]
    // Charge: hearts lost, red lane width, how early the aim locks, wind-up and speed.
    public int phase1ChargeDamage = 1;
    public float phase1ChargeLaneWidth = 3f;
    [Range(0.1f, 1f)] public float phase1ChargeLockFraction = 0.5f;
    public float phase1ChargeWindUp = 1.5f;
    public float phase1ChargeSpeed = 11f;

    // Pause after a rush (a window for you to hit him).
    public float phase1ChargeRecoverTime = 1.2f;

    // Summon: fewer enemies, and fewer alive at the same time.
    public int phase1SummonMin = 1;
    public int phase1SummonMax = 2;
    public int phase1MaxMinions = 3;

    // Pacing: seconds between attacks, and the wait before the very first attack.
    public float phase1AttackCooldown = 3.5f;
    public float phase1FirstAttackDelay = 2f;

    [Header("Phases: what he can do")]
    // PHASE 1: summon (small enemies appear and attack you) + charge (red lane rush).
    //          The boss has no touch attack of his own.
    // PHASE 2: adds the slam shockwave and the boulder throw.
    // PHASE 3: same attacks, but EVERY hit takes this many hearts.
    public int phase3Damage = 5;

    // True = the summon attack is used (all phases).
    public bool useSummon = true;

    [Header("Boulder throw (phase 2 and 3)")]
    // Only thrown when the player is at least this far away, and not farther than the max.
    public float boulderMinDistance = 3f;
    public float boulderMaxDistance = 14f;
    public float boulderWindUp = 1f;

    // The boulder rolls in a STRAIGHT line along the red lane, and explodes when it
    // touches you, hits a wall, or has flown "boulderTravelRange" units.
    public float boulderSpeed = 11f;
    public float boulderTravelRange = 30f;

    // The red lane follows you until this part of the wind-up, then it is locked.
    // Lower = locks earlier = easier to dodge.
    [Range(0.1f, 1f)] public float boulderLockFraction = 0.6f;

    // Hearts lost (in phase 3 every hit takes "phase3Damage" instead).
    public int boulderDamage = 2;

    // The explosion where it lands also hurts if you stand inside this radius.
    public float boulderBlastRadius = 2.5f;

    // YOUR picture of the boulder: drag a sprite here. Empty = a plain brown circle.
    public Sprite boulderSprite;

    // How big the boulder is (world units). It is also how wide the red lane is.
    public float boulderSize = 2.2f;

    // Show the red warning lane before the throw? Off = no line, the boulder just flies.
    public bool boulderShowLane = false;

    [Header("Boulder sounds + particles")]
    // Played when the boss throws the boulder, and when it lands. Empty = silent.
    public AudioClip boulderThrowSound;
    [Range(0f, 1f)] public float boulderThrowVolume = 1f;
    public AudioClip boulderImpactSound;
    [Range(0f, 1f)] public float boulderImpactVolume = 1f;

    // The dust/rock burst where the boulder lands.
    public Color impactParticleColor = new Color(0.55f, 0.45f, 0.35f, 1f);
    public int impactParticleCount = 40;

    [Header("Boss Models")]
    // The normal picture, and the picture with the raised arms.
    public GameObject normalModel;
    public GameObject chargeModel;

    [Header("Sounds")]
    // Played when the boss starts to rush along the red lane.
    // Empty = loaded from Assets/Audio/charge.mp3 in the Unity Editor.
    public AudioClip chargeSound;
    [Range(0f, 1f)] public float chargeVolume = 1f;

    // The evil laugh. Empty = loaded from Assets/Audio/evillaugh.mp3 in the Unity Editor.
    public AudioClip evilLaughSound;
    [Range(0f, 1f)] public float laughVolume = 1f;

    // The laugh plays again and again after this many seconds (while the boss is awake).
    public float laughInterval = 30f;

    // True = the boss also laughs the moment he wakes up (when you enter the room).
    public bool laughOnWake = true;

    [Header("Facing")]
    // The direction the boss picture looks when it is NOT rotated, in degrees:
    // right = 0, up = 90, left = 180, down = -90. Your boss looks DOWN (-90).
    // If he turns the wrong way, change this number.
    public float spriteAngleOffset = -90f;

    // How fast he turns towards the player (degrees per second). High = always faces you.
    public float turnSpeed = 720f;

    [Header("Phases (by health)")]
    // The boss enters phase 2 when his health is at or below this (1 = 100 %).
    // 0.667 = after 20 sword hits (a sword hit takes 1.667 %). A tiny bit above 2/3
    // so rounding can never make phase 2 start one hit late.
    [Range(0f, 1f)] public float phase2At = 0.667f;

    // ... and phase 3 at or below this (after 40 sword hits).
    [Range(0f, 1f)] public float phase3At = 0.334f;

    // He walks faster in the later phases (1 = normal speed).
    public float phase2SpeedMultiplier = 1.15f;
    public float phase3SpeedMultiplier = 1.3f;

    // He attacks more often in the later phases (smaller = shorter cooldown).
    public float phase2CooldownMultiplier = 0.8f;
    public float phase3CooldownMultiplier = 0.6f;

    // When a new phase starts he stops, laughs and shakes the screen for this long (seconds).
    public float phaseChangeTime = 1.2f;
    public float phaseShakeStrength = 0.4f;

    [Header("Phase extras")]
    // Phase 3 only: the slam sends a SECOND shockwave this many seconds after the first.
    public bool echoSlamInPhase3 = true;
    public float echoSlamDelay = 0.6f;

    // Phase 3: wind-ups are this much shorter (0.8 = 20 % faster, so less time to react).
    [Range(0.4f, 1f)] public float phase3WindUpMultiplier = 1f;

    // Phase 3: the rush is this much faster.
    public float phase3ChargeSpeedMultiplier = 1f;

    // Phase 3: each summon creates this many extra enemies.
    public int phase3ExtraSummons = 0;

    [Header("Combos")]
    // Chance (0 - 1) that an attack is followed by a second attack right away.
    // Phase 1 never does combos.
    [Range(0f, 1f)] public float phase2ComboChance = 0.3f;
    [Range(0f, 1f)] public float phase3ComboChance = 0.6f;

    // The short pause between the two attacks of a combo (seconds).
    public float comboGap = 0.3f;

    // True = in phase 3 a charge can be followed by another charge (a double charge).
    public bool doubleChargeInPhase3 = true;

    [Header("Warning Drawing")]
    // The color of the warning ring and the red lane (alpha is set by the script).
    public Color warningColor = new Color(1f, 0.15f, 0.1f, 1f);

    // Higher = drawn on top of more sprites. Raise it if the warnings hide behind the floor.
    public int warningSortingOrder = 3;

    // ------------------------------------------------------------------------
    // EXTRAS (switched on by EndBossFight, off everywhere else)
    // ------------------------------------------------------------------------

    // [HideInInspector] = public so other scripts can set it, but not shown in Unity.
    [HideInInspector] public bool useSwipe;               // phase 1: short-range spin
    [HideInInspector] public bool tripleChargeInPhase3;   // phase 3: three charges in a row
    [HideInInspector] public bool bouldersDeflectable;    // the sword knocks boulders back
    [HideInInspector] public bool unlitWarnings;          // warnings stay bright in the dark

    // Size of the spin attack and how long its warning lasts. "const" never changes.
    const float SwipeRadius = 4.8f;
    const float SwipeWindUp = 0.7f;

    // Charges still to come in a triple charge.
    private int chargesLeft;

    // The time until which the boss is stunned. "=>" makes IsStunned a read-only
    // property that is true while that time has not passed.
    private float stunnedUntil;
    public bool IsStunned => Time.time < stunnedUntil;

    // Stops whatever he is doing and leaves him helpless for a while.
    // StopAllCoroutines cancels a running echo slam or pose, so nothing fires while stunned.
    public void Stun(float seconds)
    {
        StopAllCoroutines();
        shockwavePoseRoutine = null;
        HideWarnings();
        SetBossVisual(false);

        if (rb != null) rb.linearVelocity = Vector2.zero;
        comboPending = false;
        chargesLeft = 0;

        stunnedUntil = Time.time + seconds;
        state = State.Recovering;
        stateTimer = seconds;
    }

    // ------------------------------------------------------------------------
    // INTERNAL VARIABLES (private = only this script uses them)
    // ------------------------------------------------------------------------

    // The boss' physics body and his collider.
    private Rigidbody2D rb;
    private Collider2D myCollider;

    // The player: his position, his health script and his collider.
    private Transform player;
    private PlayerHealth playerHealth;
    private Collider2D playerCollider;

    // What the boss is doing right now.
    private State state = State.Asleep;
    public bool IsAwake => state != State.Asleep;
    // A countdown for the current state (wind-up time left, recover time left).
    private float stateTimer;

    // Countdown until the next attack may start.
    private float cooldownTimer;

    // The attack used last time (-1 = none yet), so we don't repeat it.
    private int lastAttack = -1;

    // Which way he circles around the player: +1 or -1.
    private float strafeSign = 1f;
    private float nextStrafeSwitch;

    // Slam: how far the shockwave reaches (read from the shockwave prefab).
    private float shockwaveRadius = 5f;

    // Charge: the direction and length of the rush, where it started, and how long it ran.
    private Vector2 rushDirection;
    private Vector2 rushStart;
    private float rushDistance;
    private float rushTime;

    // True once this rush has already hurt the player (one hit per rush).
    private bool rushHitPlayer;

    // Summon: the enemies this boss created, so we can count how many are still alive.
    private readonly List<GameObject> minions = new List<GameObject>();

    // Time.time when the evil laugh plays next.
    private float nextLaughTime;

    // The boss' health (to know which phase he is in).
    private BossHealth bossHealth;

    // The current phase: 1, 2 or 3.
    private int phase = 1;

    // Other scripts (like the health bar) can read the phase.
    public int Phase => phase;

    // The charge wind-up time used right now (shorter in phase 3).
    private float currentChargeWindUp = 1f;

    // Combos: is a second attack waiting, and how many follow-up attacks have been done.
    private bool comboPending;
    private int comboCount;

    // Warning drawings (created from code, so nothing has to be set up in Unity).
    private SpriteRenderer ringOutline;   // the thin circle at the full reach of the slam
    private SpriteRenderer ringFill;      // the disc that grows inside the circle
    private SpriteRenderer lane;          // the red rectangle for the charge
    private Texture2D ringTexture;
    private Texture2D discTexture;
    private Texture2D squareTexture;

    // ------------------------------------------------------------------------
    // START
    // ------------------------------------------------------------------------

    // Start is called by Unity once, just before the first frame.
    void Start()
    {
        // The scene may still hold old values from an earlier version of this script
        // (e.g. attackRange 2.22 / minDistance 0.97), which made the boss circle at ~7
        // units and never attack. Make sure the numbers fit together.
        minDistance = Mathf.Max(minDistance, 3f);
        maxDistance = Mathf.Max(maxDistance, minDistance + 2f);
        attackRange = Mathf.Max(attackRange, maxDistance + 1f);
        slamRange = Mathf.Max(slamRange, minDistance + 1f);
        moveSpeed = Mathf.Max(moveSpeed, 2.5f);

        // Get the Rigidbody2D and the collider from the root object.
        rb = GetComponent<Rigidbody2D>();
        myCollider = GetComponent<Collider2D>();

        // Top-down movement: no gravity.
        // The boss turns towards the player with code (see FaceTarget), so the rotation
        // must NOT be frozen. "&= ~" removes the FreezeRotation flag.
        rb.gravityScale = 0f;
        rb.constraints &= ~RigidbodyConstraints2D.FreezeRotation;

        // Add the health system (100 % health bar) if it is missing,
        // and keep it: the phases depend on the boss' health.
        bossHealth = GetComponent<BossHealth>();
        if (bossHealth == null)
        {
            bossHealth = gameObject.AddComponent<BossHealth>();
        }

        // Find the player automatically (the object with the tag "Player").
        GameObject playerObject = GameObject.FindWithTag("Player");

        if (playerObject != null)
        {
            player = playerObject.transform;
            playerHealth = playerObject.GetComponent<PlayerHealth>();
            playerCollider = playerObject.GetComponent<Collider2D>();
        }
        else
        {
            Debug.LogWarning("Boss: Could not find Player!");
        }

        // The slam needs the shockwave prefab. If we have it, read how big it gets
        // so the warning ring is exactly as big as the real shockwave.
        if (shockwavePrefab == null)
        {
            Debug.LogWarning("Boss: Shockwave Prefab is missing!");
        }
        else
        {
            BossShockwave wave = shockwavePrefab.GetComponent<BossShockwave>();
            if (wave != null) shockwaveRadius = wave.maxRadius;
        }

        if (enemyPrefab == null)
        {
            Debug.LogWarning("Boss: Enemy Prefab is missing, the boss will not summon.");
        }

#if UNITY_EDITOR
        // Editor convenience: fill empty sound slots from the Audio folder.
        // (A finished game build needs the clips dragged into the slots.)
        if (chargeSound == null)
        {
            chargeSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/Audio/charge.mp3");
        }

        if (evilLaughSound == null)
        {
            evilLaughSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/Audio/evillaugh.mp3");
        }
#endif

        // Create the warning ring and lane (hidden), and start with the normal picture.
        BuildWarnings();
        SetBossVisual(false);

        nextStrafeSwitch = Time.time + strafeSwitchTime;

        started = true;

        // Sleep until the player enters the room, or wake up right now.
        // (If the player was already inside the room before Start ran, wakeRequested is set.)
        if (startAsleep && !wakeRequested)
        {
            state = State.Asleep;
        }
        else
        {
            Wake();
        }

        Debug.Log("Boss ready. startAsleep=" + startAsleep + ", state=" + state +
                  ", attackRange=" + attackRange + ", minDistance=" + minDistance +
                  ", maxDistance=" + maxDistance + ", laughClip=" + (evilLaughSound != null) +
                  ", chargeClip=" + (chargeSound != null));
    }

    // True once Start has run; wakeRequested = Wake() was called before that.
    private bool started;
    private bool wakeRequested;

    // Called by BossRoomTrigger when the player enters the boss room.
    public void Wake()
    {
        // Called before Start ran (clips, player etc. not ready yet): do it in Start.
        if (!started)
        {
            wakeRequested = true;
            return;
        }

        // Already awake: nothing to do.
        if (state != State.Asleep) return;

        Debug.Log("Boss: woke up!");

        state = State.Moving;

        // A short delay before the first attack, so the player can look around.
        cooldownTimer = phase1FirstAttackDelay;

        // The laugh: right now (if wanted), then every "laughInterval" seconds.
        if (laughOnWake)
        {
            PlaySound2D(evilLaughSound, laughVolume);
            nextLaughTime = Time.time + laughInterval;
        }
        else
        {
            nextLaughTime = Time.time + laughInterval;
        }
    }

    // ------------------------------------------------------------------------
    // UPDATE
    // ------------------------------------------------------------------------

    // Update is called by Unity once every frame. It handles timers and decisions;
    // the physics movement is done in FixedUpdate below.
    void Update()
    {
        // Nothing to do without a player, or while the boss is asleep.
        if (player == null || state == State.Asleep)
            return;

        // Stop everything if the player is dead.
        if (playerHealth != null && playerHealth.IsDead)
        {
            if (state != State.Moving) ResetToMoving();
            return;
        }

        // Evil laugh every "laughInterval" seconds (also while he attacks).
        if (laughInterval > 0f && Time.time >= nextLaughTime)
        {
            PlaySound2D(evilLaughSound, laughVolume);
            nextLaughTime = Time.time + laughInterval;
        }

        // Count the attack cooldown down.
        if (cooldownTimer > 0f)
            cooldownTimer -= Time.deltaTime;

        // A new phase starts (his health dropped far enough). Only between attacks.
        if (state == State.Moving && PhaseFromHealth() > phase)
            EnterNewPhase();

        // "switch" runs the part that belongs to the current state.
        switch (state)
        {
            case State.Moving:
                // Every few seconds he changes the direction he circles in.
                if (Time.time >= nextStrafeSwitch)
                {
                    strafeSign = -strafeSign;
                    nextStrafeSwitch = Time.time + strafeSwitchTime;
                }

                // Maybe start an attack.
                TryStartAttack(false);
                break;

            case State.SlamWindUp:
                // Count the wind-up down, grow the warning ring, slam when time is up.
                stateTimer -= Time.deltaTime;
                UpdateSlamWarning();
                if (stateTimer <= 0f) PerformSlam();
                break;

            case State.ChargeWindUp:
                // Count the wind-up down, aim the lane, start rushing when time is up.
                stateTimer -= Time.deltaTime;
                UpdateChargeWarning();
                if (stateTimer <= 0f) StartRush();
                break;

            case State.BoulderWindUp:
                // Count the wind-up down, aim the red lane, throw when time is up.
                stateTimer -= Time.deltaTime;
                UpdateBoulderWarning();
                if (stateTimer <= 0f) PerformBoulder();
                break;

            // Warning ring for the spin: it fills up, then PerformSwipe runs.
            case State.SwipeWindUp:
                stateTimer -= Time.deltaTime;
                float progress = 1f - Mathf.Clamp01(stateTimer / SwipeWindUp);
                PlaceDisc(ringOutline, transform.position, SwipeRadius, 0.9f);
                PlaceDisc(ringFill, transform.position, Mathf.Max(0.05f, SwipeRadius * progress), 0.35f);
                if (stateTimer <= 0f) PerformSwipe();
                break;

            case State.SummonWindUp:
                // Count the wind-up down, spawn the enemies when time is up.
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f) PerformSummon();
                break;

            case State.Recovering:
                // Short pause, then he walks again.
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f)
                {
                    state = State.Moving;

                    // A combo is waiting: start the second attack right away
                    // (no cooldown, no range check).
                    if (comboPending)
                    {
                        comboPending = false;
                        TryStartAttack(true);
                    }
                }
                break;
        }
    }

    // ------------------------------------------------------------------------
    // MOVEMENT
    // ------------------------------------------------------------------------

    // FixedUpdate is called at a fixed rate (the physics rate). Everything that sets
    // the Rigidbody's velocity belongs here.
    void FixedUpdate()
    {
        // Asleep or no player: stand still.
        if (player == null || state == State.Asleep)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        // The player is dead: stand still.
        if (playerHealth != null && playerHealth.IsDead)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        // Always turn towards the player (in every state).
        FaceTarget();

        switch (state)
        {
            case State.Moving:
                KeepDistance();
                break;

            case State.Rushing:
                UpdateRush();
                break;

            default:
                // Winding up or recovering: stand still.
                rb.linearVelocity = Vector2.zero;
                break;
        }
    }

    // Walk away when the player is too close, come closer when he is too far,
    // and slowly circle around him when the distance is just right.
    void KeepDistance()
    {
        // A vector from the boss to the player, and its length (= the distance).
        Vector2 toPlayer = (Vector2)player.position - rb.position;
        float distance = toPlayer.magnitude;

        // Direction of length 1 (we divide by the distance). The check avoids dividing by 0.
        Vector2 direction = distance > 0.001f ? toPlayer / distance : Vector2.right;

        // His walking speed, faster in the later phases.
        float speed = moveSpeed * SpeedMultiplier();

        Vector2 velocity;

        if (distance < minDistance)
        {
            // Too close: back away.
            velocity = -direction * speed;
        }
        else if (distance > maxDistance)
        {
            // Too far: come closer.
            velocity = direction * speed;
        }
        else
        {
            // Good distance: slowly circle around the player.
            // (-y, x) is the direction turned 90 degrees = "sideways".
            Vector2 sideways = new Vector2(-direction.y, direction.x) * strafeSign;
            velocity = sideways * speed * strafeSpeedFactor;
        }

        rb.linearVelocity = velocity;
    }

    // Values that are easier in phase 1 (phases 2 and 3 use the normal settings).
    // Each of these returns the phase 1 value or the normal one. "condition ? a : b"
    // means: a if the condition is true, otherwise b.
    int ChargeDamageNow()      { return phase == 1 ? phase1ChargeDamage : DamageFor(chargeDamage); }
    float LaneWidthNow()       { return phase == 1 ? phase1ChargeLaneWidth : chargeLaneWidth; }
    float LockFractionNow()    { return phase == 1 ? phase1ChargeLockFraction : chargeLockFraction; }
    float ChargeRecoverNow()   { return phase == 1 ? phase1ChargeRecoverTime : chargeRecoverTime; }
    int MaxMinionsNow()        { return phase == 1 ? phase1MaxMinions : maxMinions; }

    float ChargeWindUpNow()
    {
        return phase == 1 ? phase1ChargeWindUp : chargeWindUp * WindUpMultiplier();
    }

    float ChargeSpeedNow()
    {
        if (phase == 1) return phase1ChargeSpeed;
        return chargeSpeed * (phase == 3 ? phase3ChargeSpeedMultiplier : 1f);
    }

    float AttackCooldownNow()
    {
        if (phase == 1) return phase1AttackCooldown;
        return attackCooldown * CooldownMultiplier();
    }

    // Phase 3: every hit takes "phase3Damage" hearts. Otherwise the normal damage.
    int DamageFor(int normalDamage)
    {
        return phase == 3 ? phase3Damage : normalDamage;
    }

    // ------------------------------------------------------------------------
    // FACING
    // ------------------------------------------------------------------------

    // Turns the whole boss so he looks at the player, in every state EXCEPT the charge:
    // while aiming and rushing he looks along the red lane (it follows the player until
    // it locks, then it stays fixed, and so does his look direction).
    // Called every physics step.
    void FaceTarget()
    {
        bool charging = state == State.ChargeWindUp || state == State.Rushing ||
                        state == State.BoulderWindUp;

        // The direction he should look in.
        Vector2 direction = charging
            ? rushDirection
            : (Vector2)player.position - rb.position;

        // Standing exactly on top of the target: keep the current rotation.
        if (direction.sqrMagnitude < 0.01f) return;

        // Atan2 turns a direction into an angle (in radians), Rad2Deg into degrees.
        // Subtracting the offset accounts for the way the picture looks when it is not rotated.
        float targetAngle =
            Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - spriteAngleOffset;

        // MoveTowardsAngle turns a little each step (and takes the short way around).
        float newAngle = Mathf.MoveTowardsAngle(
            rb.rotation, targetAngle, turnSpeed * Time.fixedDeltaTime);

        // Physics must not spin him on its own (for example after bumping into a wall).
        rb.angularVelocity = 0f;
        rb.MoveRotation(newAngle);
    }

    // ------------------------------------------------------------------------
    // PHASES
    // ------------------------------------------------------------------------

    // Which phase should he be in, judging by his health?
    int PhaseFromHealth()
    {
        // HealthPercent goes from 0 to 1 (1 = full health).
        float health = bossHealth != null ? bossHealth.HealthPercent : 1f;

        if (health <= phase3At) return 3;
        if (health <= phase2At) return 2;
        return 1;
    }

    // A new phase begins: he stops, laughs and the screen shakes.
    void EnterNewPhase()
    {
        phase = PhaseFromHealth();

        // No combo from before the phase change.
        comboPending = false;
        comboCount = 0;
        chargesLeft = 0;

        rb.linearVelocity = Vector2.zero;

        // The roar: laugh + shake, then a short pause before he continues.
        PlaySound2D(evilLaughSound, laughVolume);
        nextLaughTime = Time.time + laughInterval;
        ShakeCamera(phaseShakeStrength, phaseChangeTime * 0.5f);

        state = State.Recovering;
        stateTimer = phaseChangeTime;

        Debug.Log("Boss phase " + phase);
    }

    // Walking speed multiplier of the current phase.
    float SpeedMultiplier()
    {
        if (phase == 3) return phase3SpeedMultiplier;
        if (phase == 2) return phase2SpeedMultiplier;
        return 1f;
    }

    // Cooldown multiplier of the current phase (smaller = attacks more often).
    float CooldownMultiplier()
    {
        if (phase == 3) return phase3CooldownMultiplier;
        if (phase == 2) return phase2CooldownMultiplier;
        return 1f;
    }

    // Wind-up multiplier of the current phase (phase 3 = shorter wind-ups).
    float WindUpMultiplier()
    {
        return phase == 3 ? phase3WindUpMultiplier : 1f;
    }

    // Chance that an attack is followed by a combo attack in the current phase.
    float ComboChance()
    {
        if (phase == 3) return phase3ComboChance;
        if (phase == 2) return phase2ComboChance;
        return 0f;
    }

    // Every attack ends here: a short pause, and maybe a combo is queued.
    void EnterRecovering(float time)
    {
        state = State.Recovering;
        stateTimer = time;

        // In phase 3 a combo can have two follow-up attacks, otherwise one.
        int maxFollowUps = phase == 3 ? 2 : 1;

        // The rest of a triple charge always follows.
        if (chargesLeft > 0 && lastAttack == (int)Attack.Charge)
        {
            comboPending = true;
            stateTimer = Mathf.Min(time, comboGap);
            return;
        }

        if (comboCount < maxFollowUps && Random.value < ComboChance())
        {
            // Attack again after a very short pause.
            comboPending = true;
            stateTimer = Mathf.Min(time, comboGap);
        }
        else
        {
            comboPending = false;
        }
    }

    // Asks the camera (CameraFollow) to shake.
    void ShakeCamera(float strength, float duration)
    {
        if (strength <= 0f) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        CameraFollow follow = cam.GetComponent<CameraFollow>();
        if (follow != null)
            follow.Shake(strength, duration);
    }

    // ------------------------------------------------------------------------
    // PICKING AN ATTACK
    // ------------------------------------------------------------------------

    // Called every frame while he is walking. Starts an attack when everything fits.
    // combo = true: this is the second attack of a combo, so the cooldown and the
    // attack range are ignored. Returns true when an attack was started.
    bool TryStartAttack(bool combo)
    {
        float distance = Vector2.Distance(transform.position, player.position);

        if (!combo)
        {
            // Still on cooldown.
            if (cooldownTimer > 0f) return false;

            // Too far away to attack.
            if (distance > attackRange) return false;
        }

        // Which attacks are possible right now?
        // Collect every attack that is allowed now, then choose one of them at random.
        List<Attack> options = new List<Attack>();

        // Slam (phase 2+): only when the player is close enough to be hit.
        if (phase >= 2 && shockwavePrefab != null && distance <= slamRange)
            options.Add(Attack.Slam);

        // Boulder (phase 2+): only when the player is far enough away.
        if (phase >= 2 && distance >= boulderMinDistance && distance <= boulderMaxDistance)
            options.Add(Attack.Boulder);

        // Swipe (phase 1): punishes a player who stays close.
        if (useSwipe && phase == 1 && distance <= SwipeRadius + 0.5f)
            options.Add(Attack.Swipe);

        // Charge: only when the player is not right next to the boss.
        if (distance >= chargeMinDistance)
            options.Add(Attack.Charge);

        // Summon: only when we have an enemy prefab and not too many minions are alive.
        if (useSummon && enemyPrefab != null && AliveMinions() < MaxMinionsNow())
            options.Add(Attack.Summon);

        // Phase 3 combo: a charge may be followed by a second charge (double charge).
        bool repeatCharge =
            combo && doubleChargeInPhase3 && phase == 3 &&
            lastAttack == (int)Attack.Charge &&
            options.Contains(Attack.Charge) &&
            Random.value < 0.5f;

        // Never do the same attack twice in a row (unless nothing else is possible,
        // or it is the double charge above).
        if (!repeatCharge && options.Count > 1)
            options.Remove((Attack)lastAttack);

        // "chained" = this is the next charge of a triple charge, which must happen.
        bool chained = combo && chargesLeft > 0 && lastAttack == (int)Attack.Charge;

        // Nothing possible: try again next frame.
        if (options.Count == 0 && !chained)
        {
            // A combo that finds nothing to do is simply dropped.
            return false;
        }

        // Pick one of the possible attacks by chance.
        Attack chosen = chained || repeatCharge
            ? Attack.Charge
            : options[Random.Range(0, options.Count)];

        if (chained) chargesLeft--;
        else chargesLeft = chosen == Attack.Charge && tripleChargeInPhase3 && phase == 3 ? 2 : 0;

        lastAttack = (int)chosen;

        // Count the follow-up attacks of a combo (a normal attack starts a new count).
        comboCount = combo ? comboCount + 1 : 0;

        // The cooldown is shorter in the later phases.
        cooldownTimer = AttackCooldownNow();

        // Stop walking and start the wind-up of the chosen attack.
        rb.linearVelocity = Vector2.zero;

        switch (chosen)
        {
            case Attack.Slam:
                state = State.SlamWindUp;
                stateTimer = chargeDuration * WindUpMultiplier();
                slamWindUpTotal = stateTimer;
                // The arms-up picture is only shown when the shockwave happens (see PerformSlam).
                break;

            case Attack.Charge:
                state = State.ChargeWindUp;
                currentChargeWindUp = ChargeWindUpNow();
                stateTimer = currentChargeWindUp;

                // Start aiming at the player right away (so he does not look at an old
                // direction in the first frame of the wind-up).
                Vector2 firstAim = (Vector2)player.position - (Vector2)transform.position;
                rushDirection = firstAim.sqrMagnitude > 0.0001f
                    ? firstAim.normalized
                    : Vector2.right;
                SetBossVisual(true);          // arms up
                break;

            case Attack.Boulder:
                state = State.BoulderWindUp;
                boulderWindUpTotal = boulderWindUp * WindUpMultiplier();
                stateTimer = boulderWindUpTotal;

                // Start aiming at the player right away.
                Vector2 boulderAim = (Vector2)player.position - (Vector2)transform.position;
                rushDirection = boulderAim.sqrMagnitude > 0.0001f
                    ? boulderAim.normalized
                    : Vector2.right;
                SetBossVisual(true);          // arms up
                break;

            case Attack.Swipe:
                state = State.SwipeWindUp;
                stateTimer = SwipeWindUp;
                SetBossVisual(true);          // arms up
                break;

            case Attack.Summon:
                state = State.SummonWindUp;
                stateTimer = summonWindUp * WindUpMultiplier();
                SetBossVisual(true);          // arms up
                break;
        }

        return true;
    }

    // ------------------------------------------------------------------------
    // SLAM
    // ------------------------------------------------------------------------

    // How long the current slam wind-up lasts in total (shorter in phase 3).
    private float slamWindUpTotal = 1.5f;

    // Draws the warning during the wind-up: a thin ring at the full reach of the
    // shockwave and a disc inside it that grows until the slam lands.
    void UpdateSlamWarning()
    {
        // progress goes from 0 (just started) to 1 (slam happens now).
        float progress = 1f - Mathf.Clamp01(stateTimer / Mathf.Max(0.01f, slamWindUpTotal));
        Vector3 center = transform.position;

        PlaceDisc(ringOutline, center, shockwaveRadius, 0.9f);
        PlaceDisc(ringFill, center, Mathf.Max(0.05f, shockwaveRadius * progress), 0.35f);
    }

    // The wind-up is over: hide the warning and create the real shockwave.
    void PerformSlam()
    {
        HideWarnings();

        // Show the other picture (arms up) while the shockwave goes out, then go back.
        ShowShockwavePose();

        // Instantiate = create a copy of the prefab in the scene, here at the boss.
        if (shockwavePrefab != null)
        {
            SpawnShockwave();

            // Phase 2+: a second shockwave follows (the boss' position at that moment).
            if (echoSlamInPhase3 && phase == 3)
                StartCoroutine(EchoSlam());
        }

        EnterRecovering(echoSlamInPhase3 && phase == 3 ? echoSlamDelay + 0.4f : 0.4f);
    }

    // Waits a moment, then sends the second shockwave of the slam.
    System.Collections.IEnumerator EchoSlam()
    {
        yield return new WaitForSeconds(echoSlamDelay);

        ShowShockwavePose();

        if (shockwavePrefab != null)
            SpawnShockwave();
    }

    // Switches to the arms-up picture for "shockwavePoseTime" seconds, then back to normal.
    void ShowShockwavePose()
    {
        if (shockwavePoseRoutine != null) StopCoroutine(shockwavePoseRoutine);
        shockwavePoseRoutine = StartCoroutine(ShockwavePoseRoutine());
    }

    // A coroutine: arms up, wait, arms down.
    System.Collections.IEnumerator ShockwavePoseRoutine()
    {
        SetBossVisual(true);
        yield return new WaitForSeconds(shockwavePoseTime);

        // Only go back if no new attack has started its own picture in the meantime.
        if (state == State.Moving || state == State.Recovering || state == State.Asleep)
            SetBossVisual(false);

        shockwavePoseRoutine = null;
    }

    // Creates a shockwave at the boss. In phase 3 it hurts for "phase3Damage" hearts.
    void SpawnShockwave()
    {
        GameObject go = Instantiate(shockwavePrefab, transform.position, Quaternion.identity);
        BossShockwave wave = go.GetComponent<BossShockwave>();
        if (wave != null) wave.damage = DamageFor(wave.damage);
    }

    // The wind-up is over: hurt everything inside the ring around him.
    void PerformSwipe()
    {
        HideWarnings();
        SetBossVisual(false);

        // The spin hurts if the closest point of the player is inside the circle.
        if (playerHealth != null && playerCollider != null &&
            Vector2.Distance(playerCollider.ClosestPoint(transform.position), transform.position) <= SwipeRadius)
        {
            playerHealth.TakeDamage(DamageFor(1));
        }

        // 24 spark bursts spread evenly around the circle.
        for (int i = 0; i < 24; i++)
        {
            float angle = i / 24f * Mathf.PI * 2f;
            Vector3 edge = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * (SwipeRadius * 0.85f);
            EndBossFx.Burst(transform.position + edge, new Color(1f, 0.6f, 0.3f), 1, 2f, 0.35f);
        }

        ShakeCamera(0.25f, 0.2f);

        // A long pause: your chance to hit back.
        EnterRecovering(0.9f);
    }

    // ------------------------------------------------------------------------
    // BOULDER
    // ------------------------------------------------------------------------

    // How long the current boulder wind-up lasts in total.
    private float boulderWindUpTotal = 1f;

    // Draws the red lane the boulder will roll along. It follows the player until it
    // is locked (so the player can still dodge sideways).
    void UpdateBoulderWarning()
    {
        float total = Mathf.Max(0.01f, boulderWindUpTotal);
        float elapsed = total - stateTimer;
        bool locked = elapsed >= total * boulderLockFraction;

        if (!locked)
        {
            Vector2 toPlayer = (Vector2)player.position - (Vector2)transform.position;
            if (toPlayer.sqrMagnitude > 0.0001f)
                rushDirection = toPlayer.normalized;
        }

        float angle = Mathf.Atan2(rushDirection.y, rushDirection.x) * Mathf.Rad2Deg;

        // No red lane unless "Boulder Show Lane" is ticked. The aim still follows the
        // player and locks, so the throw direction works exactly the same.
        lane.enabled = boulderShowLane;
        if (!boulderShowLane) return;

        lane.transform.position = transform.position;
        lane.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        lane.transform.localScale = new Vector3(boulderTravelRange, boulderSize, 1f);

        // Pale while it still follows you, stronger once it is locked.
        Color c = warningColor;
        c.a = locked ? 0.45f : 0.2f;
        lane.color = c;
    }

    // The wind-up is over: throw the boulder along the locked lane.
    void PerformBoulder()
    {
        HideWarnings();
        SetBossVisual(false);

        PlaySound2D(boulderThrowSound, boulderThrowVolume);

        // Start a little in front of the boss so it does not begin inside him.
        Vector2 start = rb.position + rushDirection * 1f;

        BossBoulder.Throw(
            start, rushDirection, boulderSpeed, boulderTravelRange, boulderSize,
            boulderBlastRadius, DamageFor(boulderDamage), warningColor,
            warningSortingOrder, boulderSprite, boulderImpactSound, boulderImpactVolume,
            impactParticleColor, impactParticleCount,
            // Passing "this" lets the sword knock the boulder back at this boss; null does not.
            bouldersDeflectable ? this : null);

        EnterRecovering(0.5f);
    }

    // ------------------------------------------------------------------------
    // CHARGE (RUSH)
    // ------------------------------------------------------------------------

    // Aims and draws the red lane during the wind-up.
    void UpdateChargeWarning()
    {
        float windUpTotal = Mathf.Max(0.01f, currentChargeWindUp);

        // How much of the wind-up has passed, and has the aim been locked yet?
        float elapsed = windUpTotal - stateTimer;
        bool locked = elapsed >= windUpTotal * LockFractionNow();

        // The lane follows the player until it is locked.
        if (!locked)
        {
            Vector2 toPlayer = (Vector2)player.position - (Vector2)transform.position;
            float distance = toPlayer.magnitude;

            rushDirection = distance > 0.001f ? toPlayer / distance : Vector2.right;

            // The rush goes a bit past the player, but never further than the maximum.
            rushDistance = Mathf.Clamp(
                distance + chargeOvershoot, 2f, chargeMaxDistance);
        }

        // Draw the lane: a long rectangle from the boss along the rush direction.
        // Atan2 turns a direction into an angle (in radians), Rad2Deg into degrees.
        float angle = Mathf.Atan2(rushDirection.y, rushDirection.x) * Mathf.Rad2Deg;

        lane.enabled = true;
        lane.transform.position = transform.position;
        lane.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        lane.transform.localScale = new Vector3(rushDistance, LaneWidthNow(), 1f);

        // Pale while it still follows you, stronger once it is locked.
        Color c = warningColor;
        c.a = locked ? 0.6f : 0.3f;
        lane.color = c;
    }

    // The wind-up is over: the boss starts running along the locked lane.
    void StartRush()
    {
        HideWarnings();
        SetBossVisual(false);

        state = State.Rushing;
        rushStart = rb.position;
        rushTime = 0f;
        rushHitPlayer = false;

        // The boss charges: play the charge sound.
        PlaySound2D(chargeSound, chargeVolume);
    }

    // Runs every physics step while rushing.
    void UpdateRush()
    {
        rushTime += Time.fixedDeltaTime;
        float speed = ChargeSpeedNow();
        rb.linearVelocity = rushDirection * speed;

        // Hurt the player once if the boss touches them (a dash through it is safe,
        // because PlayerHealth ignores damage while the player dashes).
        if (!rushHitPlayer && playerHealth != null &&
            myCollider != null && playerCollider != null &&
            myCollider.Distance(playerCollider).distance <= chargeContactDistance)
        {
            rushHitPlayer = true;
            playerHealth.TakeDamage(ChargeDamageNow());
        }

        // How far have we run already?
        float travelled = Vector2.Distance(rb.position, rushStart);

        // Stopped by something (a wall) after the first moments of the rush:
        // we want to move fast but our real speed is very low.
        bool blocked = rushTime > 0.2f &&
                       rb.linearVelocity.magnitude < speed * 0.25f;

        // Stop at the end of the lane, when blocked, or after 3 seconds at the latest.
        if (travelled >= rushDistance || blocked || rushTime > 3f)
            EndRush();
    }

    // The rush is over: stand still for a moment.
    void EndRush()
    {
        rb.linearVelocity = Vector2.zero;

        EnterRecovering(ChargeRecoverNow());
    }

    // OnCollisionEnter2D is called by Unity when the boss' (solid) collider hits another one.
    void OnCollisionEnter2D(Collision2D collision)
    {
        // Only matters while rushing.
        if (state != State.Rushing) return;

        // Ignore the player and the summoned enemies; stop at anything else (a wall).
        if (collision.collider.CompareTag("Player")) return;
        if (collision.collider.GetComponentInParent<Enemy>() != null) return;

        EndRush();

    }

    // ------------------------------------------------------------------------
    // SUMMON
    // ------------------------------------------------------------------------

    // The wind-up is over: create the enemies.
    void PerformSummon()
    {
        SetBossVisual(false);

        // How many may we still add, how many do we want, and the smaller of the two.
        int room = MaxMinionsNow() - AliveMinions();
        int minCount = phase == 1 ? phase1SummonMin : summonMin;
        int maxCount = phase == 1 ? phase1SummonMax : summonMax;
        int wanted = Random.Range(minCount, Mathf.Max(minCount, maxCount) + 1);   // the max value is not included, so +1
        if (phase == 3) wanted += phase3ExtraSummons;
        int count = Mathf.Min(wanted, room);

        for (int i = 0; i < count; i++)
        {
            // "out Vector2 point" = the method gives us the found position back in "point".
            if (TryFindSpawnPoint(out Vector2 point))
            {
                // Keep the prefab's own depth (z), like the EnemySpawner does.
                Vector3 spawnPosition = new Vector3(
                    point.x, point.y, enemyPrefab.transform.position.z);

                // Create the enemy and remember it in the list.
                // Instantiate returns the new enemy, so its settings can be changed.
                var minion = Instantiate(
                    enemyPrefab, spawnPosition, Quaternion.identity);
                minions.Add(minion);

                // No XP for minions: max level comes only from the placed enemies.
                if (minion.TryGetComponent(out Enemy minionEnemy))
                    minionEnemy.xpReward = 0;
            }
        }

        EnterRecovering(0.4f);
    }

    // Looks for a free spot around the boss (up to 10 tries). Returns false if none was found.
    bool TryFindSpawnPoint(out Vector2 point)
    {
        for (int i = 0; i < 10; i++)
        {
            // A random direction (length 1) times a random distance between min and max.
            Vector2 offset = Random.insideUnitCircle.normalized *
                             Random.Range(summonRadiusMin, summonRadiusMax);

            point = (Vector2)transform.position + offset;

            // Skip spots that overlap a wall (only if wall layers were set).
            if (blockedLayers.value != 0 &&
                Physics2D.OverlapCircle(point, 0.4f, blockedLayers) != null)
                continue;

            return true;
        }

        point = default;
        return false;
    }

    // How many of the summoned enemies are still alive?
    int AliveMinions()
    {
        // Killed enemies are destroyed objects (null in the list): remove them first.
        // "m => m == null" is a small test run on every item in the list.
        minions.RemoveAll(m => m == null);
        return minions.Count;
    }

    // ------------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------------

    // Back to walking (used when the player dies in the middle of an attack).
    void ResetToMoving()
    {
        HideWarnings();
        SetBossVisual(false);
        rb.linearVelocity = Vector2.zero;
        comboPending = false;
        chargesLeft = 0;
        state = State.Moving;
    }

    // Plays a sound as a plain 2D sound (not quiet because of distance).
    void PlaySound2D(AudioClip clip, float volume)
    {
        // No sound assigned: stay silent.
        if (clip == null) return;

        // A separate temporary object, so the sound keeps playing on its own.
        GameObject go = new GameObject("BossSound");
        AudioSource src = go.AddComponent<AudioSource>();

        src.clip = clip;
        src.volume = volume;
        src.spatialBlend = 0f;
        src.Play();

        // Remove the temporary object after the sound has finished.
        Destroy(go, clip.length + 0.1f);
    }

    // Switches between the normal picture and the picture with the raised arms.
    void SetBossVisual(bool charging)
    {
        // The boss object itself also has a SpriteRenderer with the normal picture
        // (besides the "Boss normal" child), so hide that one too while the arms are up.
        SpriteRenderer own = GetComponent<SpriteRenderer>();
        if (own != null)
        {
            own.enabled = !charging;
        }

        // Show normal model when not charging.
        if (normalModel != null)
        {
            normalModel.SetActive(!charging);
        }

        // Show raised arms when charging.
        if (chargeModel != null)
        {
            chargeModel.SetActive(charging);
        }
    }

    // ------------------------------------------------------------------------
    // WARNING DRAWINGS (built from code, no setup needed)
    // ------------------------------------------------------------------------

    // Creates the three warning objects once, at the start (they stay hidden until needed).
    void BuildWarnings()
    {
        ringTexture = MakeCircleTexture(false);
        discTexture = MakeCircleTexture(true);
        squareTexture = MakeSquareTexture();

        // Circle textures cover 2 world units, so scale = radius.
        // (pixels per unit = half the texture width, so the picture is 2 units wide)
        Sprite ringSprite = Sprite.Create(
            ringTexture, new Rect(0, 0, ringTexture.width, ringTexture.height),
            new Vector2(0.5f, 0.5f), ringTexture.width / 2f);

        Sprite discSprite = Sprite.Create(
            discTexture, new Rect(0, 0, discTexture.width, discTexture.height),
            new Vector2(0.5f, 0.5f), discTexture.width / 2f);

        // Pivot on the left edge so the lane starts at the boss. 1 world unit long.
        Sprite laneSprite = Sprite.Create(
            squareTexture, new Rect(0, 0, squareTexture.width, squareTexture.height),
            new Vector2(0f, 0.5f), squareTexture.width);

        ringOutline = NewWarning("BossWarningRing", ringSprite, warningSortingOrder + 1);
        ringFill = NewWarning("BossWarningFill", discSprite, warningSortingOrder);
        lane = NewWarning("BossWarningLane", laneSprite, warningSortingOrder);

        HideWarnings();
    }

    // Creates one empty object with a SpriteRenderer that shows the given picture.
    SpriteRenderer NewWarning(string objectName, Sprite sprite, int order)
    {
        // Not a child of the boss, so it is not flipped, scaled or hit-flashed with him.
        GameObject go = new GameObject(objectName);
        // A new empty object that gets a SpriteRenderer.
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        sr.color = warningColor;
        if (unlitWarnings) sr.sharedMaterial = EndBossFx.Unlit;
        return sr;
    }

    // Shows a circle picture at "center" with the given radius and transparency.
    void PlaceDisc(SpriteRenderer sr, Vector3 center, float radius, float alpha)
    {
        sr.enabled = true;
        sr.transform.position = center;
        sr.transform.localScale = new Vector3(radius, radius, 1f);

        Color c = warningColor;
        c.a = alpha;
        sr.color = c;
    }

    // Hides all warning drawings.
    void HideWarnings()
    {
        if (ringOutline != null) ringOutline.enabled = false;
        if (ringFill != null) ringFill.enabled = false;
        if (lane != null) lane.enabled = false;
    }

    // Paints a white circle picture in code. filled = true: a solid disc,
    // false: only a thin ring at the outer edge.
    static Texture2D MakeCircleTexture(bool filled)
    {
        const int size = 256;

        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;

        // One color for every pixel of the picture.
        Color32[] pixels = new Color32[size * size];
        float half = size / 2f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // r = distance from the middle, from 0 (middle) to 1 (edge of the picture).
                float r = Vector2.Distance(
                    new Vector2(x + 0.5f, y + 0.5f),
                    new Vector2(half, half)) / half;

                float alpha;

                if (filled)
                {
                    // Solid disc with a soft edge.
                    alpha = 1f - Mathf.SmoothStep(0.96f, 1f, r);
                }
                else
                {
                    // Thin ring at the outer edge.
                    alpha = Mathf.SmoothStep(0.92f, 0.95f, r) *
                            (1f - Mathf.SmoothStep(0.985f, 1f, r));
                }

                // White pixel; the alpha (0-255) decides how see-through it is.
                pixels[y * size + x] = new Color32(
                    255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        t.SetPixels32(pixels);
        t.Apply();
        return t;
    }

    // A tiny solid white picture, used (stretched) for the red lane.
    static Texture2D MakeSquareTexture()
    {
        Texture2D t = new Texture2D(4, 4, TextureFormat.RGBA32, false);

        Color32[] pixels = new Color32[16];
        // A loop that makes all 16 pixels white.
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new Color32(255, 255, 255, 255);

        t.SetPixels32(pixels);
        t.Apply();
        return t;
    }

    // OnDestroy is called by Unity when the boss is removed. Clean up what we created.
    void OnDestroy()
    {
        if (ringOutline != null) Destroy(ringOutline.gameObject);
        if (ringFill != null) Destroy(ringFill.gameObject);
        if (lane != null) Destroy(lane.gameObject);

        if (ringTexture != null) Destroy(ringTexture);
        if (discTexture != null) Destroy(discTexture);
        if (squareTexture != null) Destroy(squareTexture);
    }

    // ------------------------------------------------------------------------
    // INSPECTOR HELPERS
    // ------------------------------------------------------------------------

    // OnValidate is called by Unity when you change a value in the Inspector.
    // It keeps the numbers in a sensible range.
    void OnValidate()
    {
        moveSpeed = Mathf.Max(0f, moveSpeed);
        minDistance = Mathf.Max(0f, minDistance);
        maxDistance = Mathf.Max(minDistance, maxDistance);
        attackRange = Mathf.Max(0f, attackRange);
        slamRange = Mathf.Max(0f, slamRange);
        chargeDuration = Mathf.Max(0.1f, chargeDuration);
        chargeWindUp = Mathf.Max(0.1f, chargeWindUp);
        summonWindUp = Mathf.Max(0.1f, summonWindUp);
        attackCooldown = Mathf.Max(0f, attackCooldown);
        summonMin = Mathf.Max(1, summonMin);
        summonMax = Mathf.Max(summonMin, summonMax);
        summonRadiusMax = Mathf.Max(summonRadiusMin, summonRadiusMax);
        turnSpeed = Mathf.Max(0f, turnSpeed);
        phase3At = Mathf.Min(phase2At, phase3At);
        phaseChangeTime = Mathf.Max(0.1f, phaseChangeTime);
        comboGap = Mathf.Max(0f, comboGap);
    }

    // Draws helper circles in the Scene view while the boss is selected.
    void OnDrawGizmosSelected()
    {
        // Cyan = distance the boss tries to keep, red = slam range, yellow = attack range.
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, minDistance);
        Gizmos.DrawWireSphere(transform.position, maxDistance);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, slamRange);

        Gizmos.color = new Color(1f, 1f, 0f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}