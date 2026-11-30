using UnityEngine;
using UnityEngine.Rendering.Universal;

// ============================================================================
// Fireball
// The projectile. Flies straight, animating through the Fireball_1..5 pictures.
// Hits an enemy -> damage + explosion. Hits a wall (any solid collider) -> explosion.
// The explosion plays Fireball_Impact_1..3, then the object removes itself.
// Created by FireballAttack from Fireball.prefab; call Launch() right after Instantiate.
// ============================================================================
[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CircleCollider2D))]
public class Fireball : MonoBehaviour
{
    [Header("Pictures")]
    public Texture2D[] flightFrames;     // Fireball_1 .. Fireball_5
    public Texture2D[] impactFrames;     // Fireball_Impact_1 .. 3
    public float flightFps = 12f;
    public float impactFrameTime = 0.08f;

    [Header("Size (world units)")]
    public float flightSize = 2.4f;      // width of the whole picture
    public float impactSize = 6f;        // explosion picture; roughly 2 x explosionRadius

    [Header("Flight")]
    public float speed = 10f;
    public float lifetime = 2.5f;
    public int damage = 1;               // hearts, for everything inside the explosion

    [Header("Explosion (area damage)")]
    public float explosionRadius = 1.8f; // every enemy this close to the blast is hurt
    public int sortingOrder = 40;

    [Header("Glow")]
    public Color lightColor = new Color(1f, 0.55f, 0.15f, 1f);
    public float lightIntensity = 1.2f;
    public float lightRadius = 8f;

    // The picture, the physics body, the glow and the animation frames made into sprites.
    private SpriteRenderer sr;
    private Rigidbody2D rb;
    private Light2D glow;
    private Sprite[] flightSprites;
    private Sprite[] impactSprites;

    // Flight direction, age, whether it is exploding, time since the explosion began
    // and who shot it.
    private Vector2 direction = Vector2.right;
    private float age;
    private bool exploding;
    private float impactTimer;
    private Transform owner;

    // Prepare the components.
    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        sr.sortingOrder = sortingOrder;

        // Kinematic = moved only by its velocity; gravity and collisions do not push it.
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        CircleCollider2D col = GetComponent<CircleCollider2D>();
        col.isTrigger = true;

        // Turn the textures into sprites of the wanted size.
        flightSprites = MakeSprites(flightFrames, flightSize);
        impactSprites = MakeSprites(impactFrames, impactSize);
        if (flightSprites.Length > 0) sr.sprite = flightSprites[0];

        // Orange glow (walls stop it because the light has shadows on).
        GameObject g = new GameObject("FireballLight");
        g.transform.SetParent(transform, false);
        glow = g.AddComponent<Light2D>();
        glow.lightType = Light2D.LightType.Point;
        glow.color = lightColor;
        glow.intensity = lightIntensity;
        glow.pointLightOuterRadius = lightRadius;
        glow.pointLightInnerRadius = 0.5f;
        glow.shadowsEnabled = true;
        glow.shadowIntensity = 1f;
    }

    // Whole 512x512 pictures as sprites, centred, scaled to "worldWidth" units wide.
    // "static": uses no data of the object, only its inputs.
    static Sprite[] MakeSprites(Texture2D[] textures, float worldWidth)
    {
        if (textures == null) return new Sprite[0];
        Sprite[] result = new Sprite[textures.Length];
        for (int i = 0; i < textures.Length; i++)
        {
            Texture2D t = textures[i];
            // Sprite.Create cuts a sprite out of a texture. The last number is pixels per world
            // unit, which sets the size.
            result[i] = Sprite.Create(t, new Rect(0, 0, t.width, t.height),
                new Vector2(0.5f, 0.5f), t.width / worldWidth);
        }
        return result;
    }

    // Called by FireballAttack. "ownerTransform" (the shooter) is ignored when checking hits.
    public void Launch(Vector2 dir, Transform ownerTransform)
    {
        direction = dir.normalized;
        owner = ownerTransform;
        rb.linearVelocity = direction * speed;
    }

    // Every frame: animate either the explosion or the flight.
    void Update()
    {
        if (exploding)
        {
            impactTimer += Time.deltaTime;
            // Which explosion picture to show, from the time passed.
            int frame = Mathf.FloorToInt(impactTimer / impactFrameTime);
            if (frame >= impactSprites.Length)
            {
                Destroy(gameObject);
                return;
            }
            sr.sprite = impactSprites[frame];
            // The light fades out with the explosion.
            glow.intensity = lightIntensity * (1f - (float)frame / impactSprites.Length);
            return;
        }

        age += Time.deltaTime;
        // Too old: explode.
        if (age >= lifetime) { Explode(); return; }

        if (flightSprites.Length > 0)
            // % (remainder) makes the frame number start over, so the animation loops.
            sr.sprite = flightSprites[Mathf.FloorToInt(age * flightFps) % flightSprites.Length];
    }

    // Unity calls this when the fireball touches a collider.
    void OnTriggerEnter2D(Collider2D other)
    {
        if (exploding) return;

        // Never hit the shooter.
        if (owner != null && other.transform.IsChildOf(owner)) return;
        if (other.GetComponentInParent<PlayerHealth>() != null) return;

        // Touching an enemy or the boss blows the fireball up right there (area damage in Explode).
        if (other.GetComponentInParent<Enemy>() != null ||
            other.GetComponentInParent<BossHealth>() != null)
        {
            Explode();
            return;
        }

        // Triggers (spike traps, sword hitbox, ...) don't stop a fireball. Solid things do.
        if (other.isTrigger) return;
        Explode();
    }

    // Stops the fireball, hurts what is near and starts the explosion animation.
    void Explode()
    {
        if (exploding) return;
        exploding = true;
        impactTimer = 0f;
        rb.linearVelocity = Vector2.zero;
        GetComponent<Collider2D>().enabled = false;
        DealAreaDamage();
        if (impactSprites.Length > 0) sr.sprite = impactSprites[0];
    }

    // Hurts every enemy inside the explosion circle, once each.
    void DealAreaDamage()
    {
        // All colliders inside the explosion circle.
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, explosionRadius);
        // A HashSet holds each item only once. Add returns false if it was already there,
        // so something with several colliders is only hit once.
        var done = new System.Collections.Generic.HashSet<Enemy>();
        var bossesHit = new System.Collections.Generic.HashSet<BossHealth>();
        var dummiesHit = new System.Collections.Generic.HashSet<DummyHitReaction>();
        foreach (Collider2D c in hits)
        {
            // Training dummies just shake.
            DummyHitReaction dummy = c.GetComponentInParent<DummyHitReaction>();
            if (dummy != null && dummiesHit.Add(dummy))
                dummy.ReactToHit();

            Enemy e = c.GetComponentInParent<Enemy>();
            if (e != null && done.Add(e) && e.fireballDamagesEnemy)
                e.TakeDamage(damage);

            // The boss uses a percent health bar instead of hearts (BossHealth.fireballDamage).
            BossHealth boss = c.GetComponentInParent<BossHealth>();
            if (boss != null && bossesHit.Add(boss))
                boss.TakeFireballHit();
        }
    }

    // Editor only: shows the explosion radius.
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}
