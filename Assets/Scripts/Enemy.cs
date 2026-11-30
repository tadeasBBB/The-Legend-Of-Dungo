
// The brain of every normal enemy, bowman and tank: seeing the player, walking to
// them with path finding, attacking, being pushed, losing health and dying.
// UnityEngine.AI provides the NavMesh (path finding) types.
using UnityEngine;
using UnityEngine.AI;

public class Enemy : MonoBehaviour
{
    // An enum is a list of named choices. Unaware = standing still, Aggressive = hunting.
    public enum AIState
    {
        Unaware,
        Aggressive
    }

    [Header("AI")]
    public AIState currentState = AIState.Unaware;
    // How far the enemy can see, how long it keeps hunting after losing sight, and
    // which layers (walls) block its view.
    public float detectionRadius = 6f;
    public float losePlayerTime = 4f;
    public LayerMask visionBlockingLayer;

    [Header("Movement")]
    // Walking speed, and how close it walks before stopping.
    public float speed = 2f;
    public float stopDistance = 0.8f;

    [Header("Keep Distance (ranged enemies, e.g. the Bowman)")]
    // When the player is closer than this (and visible), the enemy backs away.
    // 0 = off (normal enemies always walk up to the player).
    public float retreatDistance = 0f;
    public float retreatSpeed = 3f;

    [Header("NavMesh")]
    // How often the path is recalculated, how far the player must move to force a new
    // path, and how far to search for walkable ground at the start.
    public float pathUpdateInterval = 0.4f;
    public float targetMoveThreshold = 0.5f;
    public float navMeshSampleDistance = 1f;

    [Header("Attack")]
    // Distance from which it can hurt you, seconds between attacks and hearts taken.
    public float attackReach = 0.4f;
    public float attackCooldown = 1f;
    public int attackDamage = 1;

    [Header("Dash Combat")]
    // How hard and how long it is pushed by a dash, and how close a dash must come.
    public float knockbackSpeed = 12f;
    public float knockbackDuration = 0.25f;
    public float dashContactDistance = 0.15f;
    // false = the player's dash does NOT hurt this enemy (e.g. the Tank). It is still pushed back.
    public bool dashDamagesEnemy = true;
    // false = the dash does not push this enemy back either.
    public bool dashPushesEnemy = true;
    // false = the player's fireball does NOT hurt this enemy (e.g. the Tank).
    public bool fireballDamagesEnemy = true;

    [Header("Health (not shown on screen)")]
    // Hits it can take, and the short protection after each hit.
    public int maxHealth = 2;
    public float invincibleTime = 0.4f;

    [Header("Hurt Look")]
    // Damage pictures, mildest first, spread evenly over the health
    // (1 picture = at 50 %, 2 pictures = at 2/3 and 1/3).
    // Left empty = the normal picture is only tinted with Hurt Color at 50 %.
    public Sprite[] hurtSprites;
    public Color hurtColor = new Color(1f, 0.4f, 0.4f, 1f);

    // The old heart pictures above the head. They are removed when the game starts.
    public Transform heartsHolder;

    [Header("Death")]
    // The body that is left behind, and the XP the player gets.
    public GameObject deadPrefab;
    // Picture of the body. Left empty = the dead prefab's own picture.
    public Sprite deadSprite;
    public int xpReward = 10;

    [Header("Sound")]
    public AudioClip hurtSound;      // grunt when hit
    public AudioClip deathSound;     // when it dies
    [Range(0f, 1f)] public float soundVolume = 0.6f;

    // The frame a sound was last started, shared by all enemies ("static"), so
    // ten enemies hit at once don't play ten times as loud.
    private static int hurtFrame, deathFrame;

    [Header("Drop")]
    [Range(0f, 1f)] public float potionDropChance = 0.3f;   // 0.3 = 30 %
    // Left empty = Assets/Resources/HealthPotion.prefab is used.
    public GameObject healthPotionPrefab;

    // Where the XP goes, and a guard so an enemy can only die once.
    private PlayerProgression playerProgression;
    private bool hasDied = false;

    // Components
    // Physics body, collider and path finder of this enemy.
    private Rigidbody2D rb;
    private Collider2D myCollider;
    private NavMeshAgent agent;

    // Things belonging to the player, looked up once in Start.
    private Transform player;
    private Collider2D playerCollider;
    private PlayerHealth playerHealth;
    private PlayerMovement playerMovement;
    private HitFlash flash;

    // Health
    // Current health and the times of the last hit taken and last attack made.
    private int health;
    private float lastHitTime = -999f;
    private float lastAttackTime = -999f;

    // AI
    // Memory: where and when the player was last seen.
    private Vector2 lastKnownPlayerPosition;
    private float lastSeenPlayerTime;
    private bool hasSeenPlayer;

    // NavMesh
    // Path finding bookkeeping.
    private float nextPathUpdate;
    private Vector2 lastPathTarget;
    private bool navMeshReady;

    // Knockback
    // State of the push (knockback).
    private bool isKnockedBack;
    private Vector2 knockbackDirection;
    private float knockbackTimer;

    // Dash
    // Makes sure one dash only counts once.
    private bool dashHitApplied;

    // Start runs once: collect components and set everything up.
    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        myCollider = GetComponent<Collider2D>();
        agent = GetComponent<NavMeshAgent>();

        flash = GetComponent<HitFlash>();

        if (flash == null)
            flash = gameObject.AddComponent<HitFlash>();

        if (GetComponent<WalkAnimation>() == null)
            gameObject.AddComponent<WalkAnimation>();

        GameObject playerObject = GameObject.FindWithTag("Player");

        if (playerObject != null)
        {
            player = playerObject.transform;
            playerCollider = playerObject.GetComponent<Collider2D>();
            playerProgression = playerObject.GetComponent<PlayerProgression>();
            playerHealth = playerObject.GetComponent<PlayerHealth>();
            playerMovement = playerObject.GetComponent<PlayerMovement>();
        }

        health = maxHealth;

        if (heartsHolder != null)
            Destroy(heartsHolder.gameObject);

        // No gravity in a top-down game, and the body must not spin.
        if (rb != null)
        {
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
        }

        if (agent == null)
        {
            Debug.LogError("Enemy needs a NavMeshAgent component!", this);
            enabled = false;
            return;
        }

        // The Rigidbody2D controls physical movement.
        // The NavMeshAgent calculates the route.
        agent.updatePosition = false;
        agent.updateRotation = false;
        agent.updateUpAxis = false;

        agent.speed = speed;
        agent.stoppingDistance = stopDistance;
        agent.acceleration = 20f;
        agent.autoBraking = true;

        // Put the agent onto the nearest NavMesh position.
        NavMeshHit hit;

        // SamplePosition finds the closest walkable point. Warp moves the agent there.
        // "out hit" means the method fills in that variable.
        if (NavMesh.SamplePosition(
            transform.position,
            out hit,
            navMeshSampleDistance,
            agent.areaMask))
        {
            agent.Warp(hit.position);
            agent.nextPosition = transform.position;
            navMeshReady = true;
        }
        else
        {
            Debug.LogWarning(
                "Enemy could not find a nearby NavMesh. Check its position and the baked NavMesh.",
                this
            );

            navMeshReady = false;
        }

        agent.isStopped = true;

        // A random first delay, so not all enemies calculate paths in the same frame.
        nextPathUpdate =
            Time.time + Random.Range(0f, pathUpdateInterval);
    }

    // FixedUpdate runs every physics step: the whole AI happens here.
    void FixedUpdate()
    {
        // Stop early if something essential is missing.
        if (rb == null || agent == null)
            return;

        if (player == null)
        {
            rb.linearVelocity = Vector2.zero;
            StopAgent();
            return;
        }

        if (!navMeshReady || !agent.isOnNavMesh)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        // Keep the NavMesh simulation aligned with Rigidbody2D.
        agent.nextPosition = rb.position;

        // Once the dash is over, the next dash may hit again.
        if (playerMovement == null || !playerMovement.IsDashing)
            dashHitApplied = false;

        CheckDash();

        // While being pushed, the enemy cannot do anything else.
        if (isKnockedBack)
        {
            HandleKnockback();
            agent.nextPosition = rb.position;
            return;
        }

        UpdateAI();

        // Unaware enemies stand still.
        if (currentState == AIState.Unaware)
        {
            rb.linearVelocity = Vector2.zero;
            StopAgent();
            return;
        }

        ChasePlayer();

        // Synchronise after the Rigidbody movement.
        agent.nextPosition = rb.position;
    }

    // =========================================================
    // DETECTION
    // =========================================================

    // Decides between Unaware and Aggressive.
    void UpdateAI()
    {
        if (CanSeePlayer())
        {
            currentState = AIState.Aggressive;

            lastKnownPlayerPosition = player.position;
            lastSeenPlayerTime = Time.time;
            hasSeenPlayer = true;
        }
        else if (currentState == AIState.Aggressive)
        {
            if (hasSeenPlayer &&
                Time.time - lastSeenPlayerTime > losePlayerTime)
            {
                currentState = AIState.Unaware;
                rb.linearVelocity = Vector2.zero;
                StopAgent();
            }
        }
    }

    // True if the player is within range and no wall is in between.
    bool CanSeePlayer()
    {
        if (player == null)
            return false;

        Vector2 direction =
            (Vector2)player.position - rb.position;

        float distance = direction.magnitude;

        if (distance > detectionRadius)
            return false;

        if (distance <= 0.01f)
            return true;

        // A raycast is an invisible line; if it hits a wall, the view is blocked.
        RaycastHit2D hit = Physics2D.Raycast(
            rb.position,
            direction.normalized,
            distance,
            visionBlockingLayer
        );

        return hit.collider == null;
    }

    // =========================================================
    // CHASE
    // =========================================================

    // Moves toward the player, or toward where they were last seen.
    void ChasePlayer()
    {
        Vector2 target = lastKnownPlayerPosition;

        bool canSee = CanSeePlayer();

        if (canSee)
        {
            target = player.position;
            lastKnownPlayerPosition = target;
        }

        // Hit the player if they are close enough.
        TryAttack();

        float distance =
            Vector2.Distance(rb.position, target);

        // Too close: back away from the player (ranged enemies only).
        // Ranged enemies (retreatDistance above 0) back off when you come too close.
        if (canSee && retreatDistance > 0f && distance < retreatDistance)
        {
            RetreatFromPlayer();
            return;
        }

        // Close enough: stop.
        if (canSee && distance <= stopDistance)
        {
            rb.linearVelocity = Vector2.zero;
            StopAgent();
            return;
        }

        // Recalculate the destination only when necessary.
        bool targetMoved =
            Vector2.Distance(target, lastPathTarget) >
            targetMoveThreshold;

        if (Time.time >= nextPathUpdate ||
            targetMoved ||
            !agent.hasPath)
        {
            agent.speed = speed;
            agent.stoppingDistance = stopDistance;

            // SetDestination asks the NavMesh to calculate a route.
            bool destinationAccepted =
                agent.SetDestination(target);

            lastPathTarget = target;

            nextPathUpdate =
                Time.time + pathUpdateInterval;

            if (!destinationAccepted)
            {
                rb.linearVelocity = Vector2.zero;
                StopAgent();
                return;
            }
        }

        // The route may take a moment to calculate.
        if (agent.pathPending)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        // Do not move if Unity cannot find a complete route.
        if (agent.pathStatus != NavMeshPathStatus.PathComplete)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        agent.isStopped = false;

        // Use the NavMesh's calculated movement direction.
        // Rigidbody2D still handles physical movement.
        // desiredVelocity is the direction the route wants to go right now.
        Vector2 desiredVelocity = agent.desiredVelocity;

        if (desiredVelocity.sqrMagnitude > 0.01f)
        {
            rb.linearVelocity = desiredVelocity;
        }
        else
        {
            rb.linearVelocity = Vector2.zero;
        }
    }

    // Walks directly away from the player. If a wall is in the way, it tries to
    // slide away diagonally or sideways; if it is cornered it just stands still.
    void RetreatFromPlayer()
    {
        StopAgent();

        Vector2 away = rb.position - (Vector2)player.position;
        if (away.sqrMagnitude < 0.0001f)
            away = Vector2.right;
        away.Normalize();

        // Directions to try: straight away first, then diagonal, then sideways.
        float[] angles = { 0f, 45f, -45f, 90f, -90f };

        foreach (float angle in angles)
        {
            Vector2 direction = Quaternion.Euler(0f, 0f, angle) * away;

            // A CircleCast is a "thick" ray: is there room for the body in that direction?
            RaycastHit2D wall = Physics2D.CircleCast(
                rb.position, 0.3f, direction, 0.8f, visionBlockingLayer);

            if (wall.collider == null)
            {
                rb.linearVelocity = direction * retreatSpeed;
                return;
            }
        }

        rb.linearVelocity = Vector2.zero;
    }

    // Throws away the current route.
    void StopAgent()
    {
        if (agent == null ||
            !agent.enabled ||
            !agent.isOnNavMesh)
            return;

        agent.isStopped = true;
        agent.ResetPath();
    }

    // =========================================================
    // ATTACK
    // =========================================================

    // Attacks if in sight, in reach and the cooldown is over.
    void TryAttack()
    {
        if (playerHealth == null || !CanSeePlayer())
            return;

        float distance = Vector2.Distance(
            transform.position,
            player.position
        );

        if (myCollider != null && playerCollider != null)
        {
            // Distance between the edges of the two colliders, not between their centres.
            distance = myCollider.Distance(playerCollider).distance;
        }

        if (distance > attackReach)
            return;

        if (Time.time < lastAttackTime + attackCooldown)
            return;

        lastAttackTime = Time.time;

        playerHealth.TakeDamage(attackDamage);
    }

    // =========================================================
    // DASH
    // =========================================================

    // Checks whether a dashing player is touching this enemy.
    void CheckDash()
    {
        if (playerMovement == null ||
            playerCollider == null ||
            myCollider == null)
            return;

        if (!playerMovement.IsDashing || dashHitApplied)
            return;

        float distance =
            myCollider.Distance(playerCollider).distance;

        if (distance > dashContactDistance)
            return;

        dashHitApplied = true;

        // Normal enemies are hurt; the tank is only woken up and pushed.
        if (dashDamagesEnemy)
            TakeDashDamage();
        else
            BecomeAggressive();

        if (dashPushesEnemy)
            ApplyKnockback(knockbackSpeed * playerMovement.dashPushMultiplier);
    }

    // The "Sword push" skill.
    public void Push(float speed)
    {
        if (player != null && rb != null && agent != null && health > 0)
            ApplyKnockback(speed);
    }

    // Speed of the push that is happening now.
    private float currentKnockbackSpeed;

    // Starts a push directly away from the player.
    void ApplyKnockback(float speed)
    {
        currentKnockbackSpeed = speed;

        Vector2 direction =
            rb.position - (Vector2)player.position;

        if (direction.sqrMagnitude < 0.01f)
            direction = Vector2.right;

        knockbackDirection = direction.normalized;

        isKnockedBack = true;
        knockbackTimer = knockbackDuration;

        StopAgent();

        rb.linearVelocity =
            knockbackDirection * currentKnockbackSpeed;
    }

    // Keeps pushing until the timer runs out.
    void HandleKnockback()
    {
        knockbackTimer -= Time.fixedDeltaTime;

        rb.linearVelocity =
            knockbackDirection * currentKnockbackSpeed;

        if (knockbackTimer <= 0f)
        {
            isKnockedBack = false;
            rb.linearVelocity = Vector2.zero;

            // Synchronise after knockback and recalculate route.
            agent.nextPosition = rb.position;
            nextPathUpdate = 0f;
        }
    }

    // =========================================================
    // DAMAGE
    // =========================================================

    // Damage of one heart, with the short protection afterwards.
    public void TakeDamage()
    {
        if (health <= 0)
            return;

        if (Time.time < lastHitTime + invincibleTime)
            return;

        lastHitTime = Time.time;

        BecomeAggressive();
        ApplyDamage();
    }

    // Same, for several hearts at once (stronger sword or fireball). Two methods may
    // share a name if their parameters differ ("overloading").
    public void TakeDamage(int amount)
    {
        if (health <= 0)
            return;

        if (Time.time < lastHitTime + invincibleTime)
            return;

        lastHitTime = Time.time;

        BecomeAggressive();

        for (int i = 0; i < amount && health > 0; i++)
            ApplyDamage();
    }

    // Dash damage ignores the protection time.
    void TakeDashDamage()
    {
        if (health <= 0)
            return;

        BecomeAggressive();
        ApplyDamage();
    }

    // Being hurt makes the enemy notice you, even from behind.
    void BecomeAggressive()
    {
        if (player == null)
            return;

        currentState = AIState.Aggressive;

        lastKnownPlayerPosition = player.position;
        lastSeenPlayerTime = Time.time;
        hasSeenPlayer = true;

        nextPathUpdate = 0f;
    }

    // Removes one heart, flashes, then dies or shows the hurt picture.
    void ApplyDamage()
    {
        health--;

        if (flash != null)
            flash.Flash();

        if (health <= 0)
            Die();
        else
        {
            PlaySound(hurtSound, ref hurtFrame);
            ShowHurtLook();
        }
    }

    // Switches to the damaged look for the current health. The picture is on the
    // "Model" child or directly on the enemy.
    void ShowHurtLook()
    {
        // "stage" is how badly hurt it looks: 0 = healthy, higher = worse.
        int stages = hurtSprites != null ? Mathf.Max(1, hurtSprites.Length) : 1;
        int stage = Mathf.Min(stages, (maxHealth - health) * (stages + 1) / maxHealth);

        if (stage <= 0)
            return;

        Transform model = transform.Find("Model");
        SpriteRenderer picture = model != null
            ? model.GetComponent<SpriteRenderer>()
            : GetComponent<SpriteRenderer>();

        if (picture == null)
            return;

        if (hurtSprites != null && stage <= hurtSprites.Length && hurtSprites[stage - 1] != null)
            picture.sprite = hurtSprites[stage - 1];

        // HitFlash sets the color every frame, so it has to know the new one.
        flash.SetNormalColor(hurtColor);
    }
    // =========================================================
    // DEATH
    // =========================================================

    // Gives XP, leaves a body, maybe drops a potion and removes the enemy.
    // Plays a sound on its own temporary object, because the enemy itself may be
    // destroyed right away. "ref" lets this method change the variable passed in.
    void PlaySound(AudioClip clip, ref int lastFrame)
    {
        if (clip == null || lastFrame == Time.frameCount) return;
        lastFrame = Time.frameCount;

        GameObject go = new GameObject("EnemySound");
        AudioSource source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = soundVolume;
        source.pitch = Random.Range(0.9f, 1.1f);   // not exactly the same every time
        source.Play();

        Destroy(go, clip.length / source.pitch + 0.1f);
    }

    void Die()
    {
        if (hasDied)
            return;

        hasDied = true;
        PlaySound(deathSound, ref deathFrame);

        // Find the player if the reference is missing.
        if (playerProgression == null)
        {
            GameObject playerObject = GameObject.FindWithTag("Player");

            if (playerObject != null)
            {
                playerProgression =
                    playerObject.GetComponent<PlayerProgression>();
            }
        }

        // Award XP.
        if (playerProgression != null)
        {
            playerProgression.AddXP(xpReward);
        }

        // Keep the existing death effect.
        if (deadPrefab != null)
        {
            GameObject body = Instantiate(
                deadPrefab,
                transform.position,
                Quaternion.identity
            );

            if (deadSprite != null && body.TryGetComponent(out SpriteRenderer picture))
            {
                picture.sprite = deadSprite;
                picture.color = Color.white;
                body.transform.localScale = transform.localScale;
            }
        }

        DropPotion();

        Destroy(gameObject);
    }

    // Random.value is between 0 and 1, so a 0.3 chance succeeds 30% of the time.
    void DropPotion()
    {
        if (Random.value >= potionDropChance)
            return;

        if (healthPotionPrefab == null)
            healthPotionPrefab = Resources.Load<GameObject>("HealthPotion");

        if (healthPotionPrefab != null)
            Instantiate(healthPotionPrefab, transform.position, Quaternion.identity);
    }

    // =========================================================
    // DEBUG
    // =========================================================

    // Editor only: shows the sight radius and the current path.
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);

        Gizmos.color = Color.cyan;

        if (agent != null && agent.hasPath)
        {
            Vector3[] corners = agent.path.corners;

            for (int i = 0; i < corners.Length; i++)
            {
                Gizmos.DrawSphere(corners[i], 0.08f);

                if (i < corners.Length - 1)
                {
                    Gizmos.DrawLine(
                        corners[i],
                        corners[i + 1]
                    );
                }
            }
        }
    }
}
