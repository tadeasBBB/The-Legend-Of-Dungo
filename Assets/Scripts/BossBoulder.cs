using UnityEngine;

// ============================================================================
// BossBoulder
// A boulder the boss throws (phase 2 and 3). Created from code by Bosscript:
//   BossBoulder.Throw(...)
//
// It rolls in a STRAIGHT line (the direction the red warning lane showed) and
// EXPLODES when it
//   - touches the player (not while the player is dashing: dashing goes through),
//   - hits a wall, or
//   - has flown its maximum distance.
// The explosion hurts the player if they are inside the blast circle, so even a
// near miss can hurt.
// With "deflectTo" set (ENDLEVEL), a sword swing knocks it back at the boss,
// which stuns and hurts him.
// ============================================================================
public class BossBoulder : MonoBehaviour
{
    // Where it flies, how fast, how far it may go and how far it has gone.
    private Vector2 direction;
    private float speed;
    private float travelRange;
    private float travelled;
    // Size of the rock and the explosion, and hearts taken.
    private float bodyRadius;      // size of the rock itself
    private float blastRadius;     // size of the explosion
    private int damage;

    // Whether and when it exploded.
    private bool exploded;
    private float explodedTime;

    // The two pictures (rock and blast circle) and the disc made in code for them.
    private SpriteRenderer rock;
    private SpriteRenderer blast;
    private Texture2D discTexture;
    private Sprite discSprite;

    // Optional own picture, its size and its normal scale.
    private Sprite rockSprite;
    private float rockSize = 2f;
    private float baseScale = 1f;

    // Look and sound of the explosion.
    private AudioClip impactSound;
    private float impactVolume = 1f;
    private Color particleColor = new Color(0.55f, 0.45f, 0.35f, 1f);
    private int particleCount = 40;
    private Color warningColor = Color.red;

    // The player parts needed for hit checks.
    private PlayerHealth playerHealth;
    private PlayerMovement playerMovement;
    private Collider2D playerCollider;
    private Transform player;

    private Bosscript thrower;     // set = the sword can knock it back at him
    private bool deflected;
    private Collider2D sword;

    // "static" so the boss can call BossBoulder.Throw(...). The parameters with "= value"
    // are optional. "Color?" means the colour may be left empty (null).
    // Creates a boulder at "from" that flies in "direction".
    public static void Throw(Vector2 from, Vector2 direction, float speed,
                             float travelRange, float size, float blastRadius,
                             int damage, Color warningColor, int sortingOrder,
                             Sprite rockSprite = null, AudioClip impactSound = null,
                             float impactVolume = 1f, Color? particleColor = null,
                             int particleCount = 40, Bosscript deflectTo = null)
    {
        GameObject go = new GameObject("BossBoulder");
        go.transform.position = from;

        // Create the object, then copy all settings onto it. Max(...) guards against
        // values that are too small.
        BossBoulder b = go.AddComponent<BossBoulder>();
        b.direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        b.speed = Mathf.Max(0.5f, speed);
        b.travelRange = Mathf.Max(1f, travelRange);
        b.rockSize = Mathf.Max(0.2f, size);
        b.bodyRadius = b.rockSize * 0.5f;
        b.blastRadius = Mathf.Max(b.bodyRadius, blastRadius);
        b.damage = damage;
        b.thrower = deflectTo;
        b.warningColor = warningColor;
        b.rockSprite = rockSprite;
        b.impactSound = impactSound;
        b.impactVolume = impactVolume;
        if (particleColor.HasValue) b.particleColor = particleColor.Value;
        b.particleCount = Mathf.Max(0, particleCount);
        b.Setup(sortingOrder);
    }

    // Finds the player and builds the pictures.
    void Setup(int sortingOrder)
    {
        GameObject p = GameObject.FindWithTag("Player");
        if (p != null)
        {
            player = p.transform;
            playerHealth = p.GetComponent<PlayerHealth>();
            playerMovement = p.GetComponent<PlayerMovement>();
            playerCollider = p.GetComponent<Collider2D>();

            SwordHitbox hitbox = p.GetComponentInChildren<SwordHitbox>(true);
            if (hitbox != null) sword = hitbox.GetComponent<Collider2D>();
        }

        discTexture = MakeDisc();
        discSprite = Sprite.Create(
            discTexture, new Rect(0, 0, discTexture.width, discTexture.height),
            new Vector2(0.5f, 0.5f), discTexture.width / 2f);   // 2 world units wide

        // The rock.
        GameObject r = new GameObject("BoulderRock");
        r.transform.SetParent(transform, false);
        rock = r.AddComponent<SpriteRenderer>();
        rock.sortingOrder = sortingOrder + 2;

        if (rockSprite != null)
        {
            // Your own picture: scaled so its width/height is "rockSize" world units.
            rock.sprite = rockSprite;
            rock.color = Color.white;
            Vector3 picture = rockSprite.bounds.size;
            baseScale = rockSize / Mathf.Max(0.0001f, Mathf.Max(picture.x, picture.y));
        }
        else
        {
            // No sprite given: a plain brown circle (the disc is 2 units wide).
            rock.sprite = discSprite;
            rock.color = new Color(0.45f, 0.33f, 0.22f, 1f);
            baseScale = rockSize / 2f;
        }

        r.transform.localScale = new Vector3(baseScale, baseScale, 1f);

        // The explosion circle (hidden until the boulder explodes).
        GameObject b = new GameObject("BoulderBlast");
        b.transform.SetParent(transform, false);
        blast = b.AddComponent<SpriteRenderer>();
        blast.sprite = discSprite;
        blast.sortingOrder = sortingOrder + 1;
        blast.enabled = false;
    }

    // Every frame: either keep flying, or fade the explosion and then disappear.
    void Update()
    {
        if (rock == null || blast == null) return;

        if (!exploded)
        {
            Fly();
        }
        else
        {
            // Fade the blast circle out; stay alive until the particles are done
            // (they use this object's texture).
            float t = (Time.time - explodedTime) / 0.35f;
            Color c = blast.color;
            c.a = Mathf.Clamp01(1f - t) * 0.7f;
            blast.color = c;

            if (Time.time - explodedTime > 1.2f) Destroy(gameObject);
        }
    }

    // Moves the boulder and checks for hits.
    void Fly()
    {
        float step = speed * Time.deltaTime;
        Vector2 position = transform.position;

        // Check the whole step in small pieces, so a fast boulder cannot jump over a thin wall.
        // CeilToInt rounds up: how many small pieces this frame's movement is split into.
        int pieces = Mathf.Max(1, Mathf.CeilToInt(step / (bodyRadius * 0.5f)));
        float pieceLength = step / pieces;

        for (int i = 0; i < pieces; i++)
        {
            position += direction * pieceLength;
            travelled += pieceLength;
            transform.position = position;

            // A swinging sword in front of it knocks it back.
            if (!deflected && SwordReaches(position))
            {
                Deflect(position);
                return;
            }

            // A knocked-back boulder reaching the boss stuns him for 2.5 s and takes 5% health.
            if (deflected && TouchesThrower(position))
            {
                thrower.Stun(2.5f);
                StunStars.Show(thrower);
                if (thrower.TryGetComponent(out BossHealth health)) health.TakeDamage(5f);
                Explode();
                return;
            }

            if ((!deflected && TouchesPlayer(position)) || TouchesWall(position) || travelled >= travelRange)
            {
                Explode();
                return;
            }
        }

        // Spin while rolling.
        // Negative Z rotation = clockwise, 420 degrees per second.
        rock.transform.Rotate(0f, 0f, -420f * Time.deltaTime);
    }

    // The player is swinging and the rock is just in front of him.
    bool SwordReaches(Vector2 position)
    {
        // Only possible while the sword hitbox is switched on (during a swing).
        if (thrower == null || sword == null || !sword.enabled || playerMovement == null) return false;

        Vector2 toRock = position - (Vector2)player.position;
        // Close enough, and in front of the player: Dot above 0 means the same direction.
        return toRock.magnitude <= bodyRadius + 2f &&
               Vector2.Dot(playerMovement.FacingDirection, toRock) > 0f;
    }

    // Turn around toward the boss, faster and in a new colour.
    void Deflect(Vector2 position)
    {
        deflected = true;
        direction = ((Vector2)thrower.transform.position - position).normalized;
        speed *= 1.6f;
        travelled = 0f;
        rock.color = new Color(1f, 0.85f, 0.4f);
        EndBossFx.Burst(position, new Color(1f, 0.9f, 0.4f), 16, 9f, 0.25f);
    }

    // Is the rock touching the boss's body?
    bool TouchesThrower(Vector2 position)
    {
        if (thrower == null || !thrower.TryGetComponent(out Collider2D body)) return false;
        return Vector2.Distance(body.ClosestPoint(position), position) <= bodyRadius;
    }

    // True when the rock overlaps the player. A dashing player goes THROUGH the boulder.
    bool TouchesPlayer(Vector2 position)
    {
        if (player == null) return false;
        if (playerMovement != null && playerMovement.IsDashing) return false;

        if (playerCollider != null)
        {
            Vector2 closest = playerCollider.ClosestPoint(position);
            return Vector2.Distance(closest, position) <= bodyRadius;
        }

        return Vector2.Distance(player.position, position) <= bodyRadius;
    }

    // True when the rock overlaps something solid that is not the player, a fireball,
    // an enemy or the boss (so: a wall, a closed door, ...).
    bool TouchesWall(Vector2 position)
    {
        // All colliders overlapping a circle at the rock's position.
        Collider2D[] hits = Physics2D.OverlapCircleAll(position, bodyRadius * 0.8f);

        foreach (Collider2D c in hits)
        {
            if (c.isTrigger) continue;
            if (c.CompareTag("Player")) continue;
            if (c.GetComponentInParent<Enemy>() != null) continue;
            if (c.GetComponentInParent<Bosscript>() != null) continue;
            if (c.GetComponentInParent<BossBoulder>() != null) continue;
            if (c.GetComponentInParent<Fireball>() != null) continue;
            return true;
        }

        return false;
    }

    // Stops the rock, shows the blast, damages, and plays sound, particles and shake.
    void Explode()
    {
        exploded = true;
        explodedTime = Time.time;
        rock.enabled = false;

        Vector2 position = transform.position;

        // The blast circle.
        blast.enabled = true;
        blast.transform.position = position;
        blast.transform.localScale = new Vector3(blastRadius, blastRadius, 1f);
        blast.color = new Color(warningColor.r, warningColor.g, warningColor.b, 0.7f);

        // Hurt the player when he is inside the blast (PlayerHealth ignores damage
        // while the player dashes).
        if (!deflected && playerHealth != null && player != null)
        {
            float distance = Vector2.Distance(player.position, position);

            if (playerCollider != null)
                distance = Vector2.Distance(playerCollider.ClosestPoint(position), position);

            if (distance <= blastRadius)
                playerHealth.TakeDamage(damage);
        }

        PlayImpactSound();
        SpawnImpactParticles(position);

        // Screen shake, stronger than before.
        Camera cam = Camera.main;
        if (cam != null)
        {
            CameraFollow follow = cam.GetComponent<CameraFollow>();
            if (follow != null) follow.Shake(0.4f, 0.3f);
        }
    }

    // Plays the explosion sound as a plain 2D sound.
    void PlayImpactSound()
    {
        if (impactSound == null) return;

        GameObject go = new GameObject("BoulderImpactSound");
        AudioSource src = go.AddComponent<AudioSource>();
        src.clip = impactSound;
        src.volume = impactVolume;
        src.spatialBlend = 0f;
        src.Play();
        Destroy(go, impactSound.length + 0.1f);
    }

    // A burst of dust and rock bits that flies out from the explosion.
    // The particle system is built here in code, so nothing has to be set up.
    void SpawnImpactParticles(Vector2 position)
    {
        if (particleCount <= 0) return;

        GameObject go = new GameObject("BoulderImpactParticles");
        go.transform.position = position;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();

        // A system that is already playing must be stopped before its settings change.
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // "var" lets the compiler work out the type. A particle system's settings are
        // split into modules: main, emission, shape and so on.
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, Mathf.Max(3f, blastRadius * 3f));
        main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 0f;                        // top-down game: no falling
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;

        // Slightly different shades so it looks like dust and small rocks.
        Color dark = Color.Lerp(particleColor, Color.black, 0.3f);
        main.startColor = new ParticleSystem.MinMaxGradient(particleColor, dark);

        // One burst, no continuous emission.
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)particleCount) });

        // Starts as a ring and flies outwards.
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = blastRadius * 0.5f;
        shape.radiusThickness = 0.3f;

        // They slow down, shrink and fade out.
        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.dampen = 0.15f;
        limit.limit = 0.5f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        var colour = ps.colorOverLifetime;
        colour.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        colour.color = fade;

        // Round particles (the plain disc), drawn on top of the floor.
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        sheet.AddSprite(discSprite);

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.sortingOrder = rock.sortingOrder + 1;
        psr.sharedMaterial = rock.sharedMaterial;          // the same sprite material as the rock

        ps.Play();
    }

    // Textures made in code must be destroyed by hand, or they stay in memory.
    void OnDestroy()
    {
        if (discTexture != null) Destroy(discTexture);
    }

    // A white soft-edged disc, painted in code.
    static Texture2D MakeDisc()
    {
        const int size = 128;
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;

        // One array with all pixels: faster than setting them one by one.
        Color32[] pixels = new Color32[size * size];
        float half = size / 2f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float r = Vector2.Distance(
                    new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) / half;
                float alpha = 1f - Mathf.SmoothStep(0.94f, 1f, r);
                // Row y starts at position y * size in the array.
                pixels[y * size + x] = new Color32(
                    255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        t.SetPixels32(pixels);
        t.Apply();
        return t;
    }
}
