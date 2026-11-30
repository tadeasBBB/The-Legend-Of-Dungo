// UnityEngine = all Unity types (MonoBehaviour, LineRenderer, Color, Time, ...).
using UnityEngine;
// UnityEngine.Rendering.Universal contains Light2D (the 2D lights of the URP renderer).
using UnityEngine.Rendering.Universal;

// ============================================================================
// BossShockwave
// Goes on the BossShockwave prefab (created by Bosscript when the boss slams).
//
// A ring of energy grows from the boss out to "maxRadius":
//   - The ring is DRAWN from code (a glowing line, a faint flash on the floor and
//     an orange light), so it is always exactly as big as the area that hurts.
//   - The ring has a thickness ("bandWidth"). The player is hurt when the ring
//     touches him, and is pushed away from the boss. Dashing through is safe,
//     because PlayerHealth ignores damage while the player dashes.
//   - The camera shakes and a sound plays when the slam happens.
//
// The old particle effect of the prefab is switched off (tick "useOldParticles"
// if you ever want it back).
// ============================================================================

public class BossShockwave : MonoBehaviour
{
    // --------------------------------------------------------------------
    // SETTINGS (shown in the Inspector)
    // --------------------------------------------------------------------

    [Header("Shockwave Settings")]
    // How far the ring grows (world units). Bosscript reads this value to draw
    // the warning ring on the floor, so the warning is always correct.
    public float maxRadius = 5f;

    // How long the ring takes to grow from the boss to maxRadius (seconds).
    public float expansionDuration = 0.8f;

    [Header("Damage")]
    // Hearts the player loses when the ring touches him.
    public int damage = 1;

    // How thick the ring is (world units). The player is hurt while he is inside this band.
    public float bandWidth = 1.2f;

    // How hard the player is pushed away from the boss when he is hurt (0 = no push).
    public float knockbackSpeed = 12f;

    [Header("Ring Look")]
    // The color of the ring and of the flash on the floor.
    public Color ringColor = new Color(1f, 0.55f, 0.2f, 1f);

    // Higher = drawn on top of more sprites. The boss' warning ring uses 3 and 4.
    public int sortingOrder = 6;

    // How strong the flash on the floor inside the ring is (0 = none, 1 = solid).
    [Range(0f, 1f)] public float floorFlashAlpha = 0.2f;

    // How many corners the ring has. More = rounder.
    public int ringSegments = 64;

    [Header("Light Flash")]
    // An orange light that flashes with the ring (needs the URP 2D renderer).
    public bool useLight = true;
    public Color lightColor = new Color(1f, 0.55f, 0.2f, 1f);
    public float lightIntensity = 1.5f;

    // The light reaches this much further than the ring.
    public float lightExtraRadius = 2f;

    [Header("Screen Shake")]
    // How far the camera jumps at the start of the shockwave (world units), and for how long.
    // Set the strength to 0 for no shake.
    public float shakeStrength = 0.35f;
    public float shakeDuration = 0.35f;

    [Header("Sound")]
    // Drag a slam / explosion sound here. Empty = silent.
    public AudioClip slamSound;
    [Range(0f, 1f)] public float slamVolume = 1f;

    [Header("Old particle effect")]
    // Tick this to use the old particle system of the prefab instead of the new ring.
    public bool useOldParticles = false;
    public ParticleSystem waveParticles;

    // --------------------------------------------------------------------
    // INTERNAL VARIABLES (private = only this script uses them)
    // --------------------------------------------------------------------

    // The player: his position, health script, collider and physics body.
    private Transform player;
    private PlayerHealth playerHealth;
    private Collider2D playerCollider;
    private Rigidbody2D playerBody;

    // How long the shockwave has existed.
    private float elapsedTime;

    // Only one hit per shockwave.
    private bool hasDamagedPlayer;

    // The things we create from code.
    private LineRenderer ring;
    private Material ringMaterial;
    private SpriteRenderer floorFlash;
    private Texture2D flashTexture;
    private Sprite flashSprite;
    private Light2D glow;

    // After the ring has reached its full size it fades out for this many seconds.
    private const float FadeOutTime = 0.15f;

    // --------------------------------------------------------------------
    // START
    // --------------------------------------------------------------------

    // Start is called by Unity once, just before the first frame.
    void Start()
    {
        // Find the player automatically.
        GameObject playerObject = GameObject.FindWithTag("Player");

        if (playerObject != null)
        {
            player = playerObject.transform;
            playerHealth = playerObject.GetComponent<PlayerHealth>();
            playerCollider = playerObject.GetComponent<Collider2D>();
            playerBody = playerObject.GetComponent<Rigidbody2D>();
        }
        else
        {
            Debug.LogWarning("BossShockwave: Could not find Player!");
        }

        if (useOldParticles)
        {
            StartOldParticles();
        }
        else
        {
            // The prefab still contains the old particle system and it plays by itself.
            // Switch it off, the new ring replaces it.
            DisableOldParticles();

            BuildRing();
            BuildFloorFlash();
            BuildLight();
        }

        PlaySlamSound();
        ShakeCamera();
    }

    // --------------------------------------------------------------------
    // UPDATE
    // --------------------------------------------------------------------

    // Update is called by Unity once every frame.
    void Update()
    {
        // Increase the elapsed time.
        elapsedTime += Time.deltaTime;

        // progress goes from 0 (just started) to 1 (fully grown).
        // Clamp01 keeps progress between 0 and 1.
        float progress = Mathf.Clamp01(elapsedTime / expansionDuration);

        // Calculate how far the shockwave has expanded.
        float currentRadius = progress * maxRadius;

        // Only the growing ring hurts. The short fade-out afterwards is harmless.
        if (elapsedTime <= expansionDuration)
            CheckPlayerHit(currentRadius);

        // Update the drawings (not when the old particles are used).
        if (!useOldParticles)
            UpdateDrawings(currentRadius, progress);

        // Destroy the shockwave when it has finished expanding and faded out.
        if (elapsedTime >= expansionDuration + FadeOutTime)
        {
            Destroy(gameObject);
        }
    }

    // --------------------------------------------------------------------
    // DAMAGE DETECTION
    // --------------------------------------------------------------------

    // The ring is a band between "currentRadius - bandWidth" and "currentRadius".
    // The player is hurt as soon as any part of him is inside that band.
    void CheckPlayerHit(float currentRadius)
    {
        // Only one hit per shockwave.
        if (hasDamagedPlayer)
            return;

        // Make sure the player exists.
        if (player == null || playerHealth == null || playerCollider == null)
            return;

        Vector2 center = transform.position;

        // The point of the player's body that is closest to the boss.
        // (Using the body and not just his middle makes the hit fair.)
        Vector2 nearest = playerCollider.ClosestPoint(center);
        float playerDistance = Vector2.Distance(center, nearest);

        // The inner edge of the band (never below 0).
        float innerRadius = Mathf.Max(0f, currentRadius - bandWidth);

        // Is the player inside the band?
        bool touchedByRing =
            playerDistance >= innerRadius &&
            playerDistance <= currentRadius;

        if (!touchedByRing)
            return;

        hasDamagedPlayer = true;

        // Deal damage. PlayerHealth ignores it while the player dashes or is
        // still invincible from a recent hit, so we check if he really lost health.
        int healthBefore = playerHealth.CurrentHealth;
        playerHealth.TakeDamage(damage);

        if (playerHealth.CurrentHealth < healthBefore)
        {
            PushPlayerAway(center);
            Debug.Log("Boss shockwave hit the player!");
        }
    }

    // Pushes the player away from the middle of the shockwave.
    void PushPlayerAway(Vector2 center)
    {
        if (playerBody == null || knockbackSpeed <= 0f)
            return;

        Vector2 direction = (Vector2)player.position - center;

        // Standing exactly in the middle: push to the right.
        if (direction.sqrMagnitude < 0.0001f)
            direction = Vector2.right;

        // Set the speed once. PlayerMovement slows the player down by itself afterwards.
        playerBody.linearVelocity = direction.normalized * knockbackSpeed;
    }

    // --------------------------------------------------------------------
    // DRAWING THE RING (built from code, no setup needed)
    // --------------------------------------------------------------------

    // Creates the ring: a closed line that is redrawn every frame.
    void BuildRing()
    {
        GameObject go = new GameObject("ShockwaveRing");
        go.transform.SetParent(transform, false);

        ring = go.AddComponent<LineRenderer>();

        // "Sprites/Default" is a basic unlit 2D shader that works with the URP 2D renderer
        // (the same one the sword and dash effects use).
        ringMaterial = new Material(Shader.Find("Sprites/Default"));
        ring.material = ringMaterial;

        ring.sortingOrder = sortingOrder;
        ring.loop = true;                    // connect the last point to the first
        ring.useWorldSpace = false;          // points are relative to the shockwave object
        ring.numCapVertices = 0;
        ring.positionCount = Mathf.Max(8, ringSegments);
    }

    // Creates the soft flash on the floor inside the ring.
    void BuildFloorFlash()
    {
        // A soft white disc, painted in code. It is 2 world units wide at scale 1,
        // so a scale of "radius" gives a disc with that radius.
        const int size = 128;
        flashTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        flashTexture.wrapMode = TextureWrapMode.Clamp;
        flashTexture.filterMode = FilterMode.Bilinear;

        // Color32 stores a colour with whole numbers from 0 to 255.
        Color32[] pixels = new Color32[size * size];
        float half = size / 2f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // r = distance from the middle: 0 (middle) to 1 (edge of the picture).
                float r = Vector2.Distance(
                    new Vector2(x + 0.5f, y + 0.5f),
                    new Vector2(half, half)) / half;

                float alpha = 1f - Mathf.SmoothStep(0.8f, 1f, r);

                pixels[y * size + x] = new Color32(
                    255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }

        flashTexture.SetPixels32(pixels);
        flashTexture.Apply();

        flashSprite = Sprite.Create(
            flashTexture, new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f), size / 2f);

        GameObject go = new GameObject("ShockwaveFlash");
        go.transform.SetParent(transform, false);

        floorFlash = go.AddComponent<SpriteRenderer>();
        floorFlash.sprite = flashSprite;

        // Just below the ring.
        floorFlash.sortingOrder = sortingOrder - 1;
    }

    // Creates the orange light that flashes with the shockwave.
    void BuildLight()
    {
        if (!useLight) return;

        GameObject go = new GameObject("ShockwaveLight");
        go.transform.SetParent(transform, false);

        glow = go.AddComponent<Light2D>();
        glow.lightType = Light2D.LightType.Point;
        glow.color = lightColor;
        glow.intensity = lightIntensity;
        glow.pointLightOuterRadius = maxRadius + lightExtraRadius;
        glow.pointLightInnerRadius = 0.5f;

        // The light shines through walls (it is a flash, not a torch).
        glow.shadowsEnabled = false;
    }

    // Redraws the ring, the floor flash and the light for this moment.
    void UpdateDrawings(float currentRadius, float progress)
    {
        // The ring gets a little fainter while it grows, then fades out completely.
        float alpha;

        if (elapsedTime <= expansionDuration)
        {
            alpha = 1f - 0.6f * progress;
        }
        else
        {
            float fade = Mathf.Clamp01((elapsedTime - expansionDuration) / FadeOutTime);
            alpha = 0.4f * (1f - fade);
        }

        // The ring is the band between the inner and outer radius. The OUTER edge is
        // exactly "currentRadius", the same edge the damage check uses.
        float innerRadius = Mathf.Max(0f, currentRadius - bandWidth);
        float middleRadius = (innerRadius + currentRadius) * 0.5f;
        float thickness = currentRadius - innerRadius;

        if (ring != null)
        {
            // Place every corner of the ring on a circle around the shockwave's middle.
            int count = ring.positionCount;

            for (int i = 0; i < count; i++)
            {
                float angle = (float)i / count * Mathf.PI * 2f;

                ring.SetPosition(i, new Vector3(
                    Mathf.Cos(angle) * middleRadius,
                    Mathf.Sin(angle) * middleRadius,
                    0f));
            }

            ring.startWidth = thickness;
            ring.endWidth = thickness;

            Color c = ringColor;
            c.a = alpha;
            ring.startColor = c;
            ring.endColor = c;
        }

        if (floorFlash != null)
        {
            floorFlash.transform.localScale = new Vector3(
                Mathf.Max(0.01f, currentRadius),
                Mathf.Max(0.01f, currentRadius),
                1f);

            Color c = ringColor;
            c.a = floorFlashAlpha * alpha;
            floorFlash.color = c;
        }

        if (glow != null)
        {
            // The light is strongest at the start and fades out.
            float lightFade = 1f - Mathf.Clamp01(elapsedTime / (expansionDuration + FadeOutTime));
            glow.intensity = lightIntensity * lightFade;
        }
    }

    // --------------------------------------------------------------------
    // SOUND AND SHAKE
    // --------------------------------------------------------------------

    // Plays the slam sound as a plain 2D sound (not quiet because of distance).
    void PlaySlamSound()
    {
#if UNITY_EDITOR
        // Editor convenience: if the slot is empty, load the sound from the Audio folder.
        // (A finished game build needs the clip dragged into the slot.)
        if (slamSound == null)
        {
            slamSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/Audio/slam.mp3");
        }
#endif

        if (slamSound == null) return;

        // A separate temporary object, so the sound keeps playing on its own.
        GameObject go = new GameObject("ShockwaveSound");
        AudioSource src = go.AddComponent<AudioSource>();

        src.clip = slamSound;
        src.volume = slamVolume;
        src.spatialBlend = 0f;
        src.Play();

        Destroy(go, slamSound.length + 0.1f);
    }

    // Asks the camera (CameraFollow) to shake.
    void ShakeCamera()
    {
        if (shakeStrength <= 0f) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        CameraFollow follow = cam.GetComponent<CameraFollow>();
        if (follow != null)
            follow.Shake(shakeStrength, shakeDuration);
    }

    // --------------------------------------------------------------------
    // OLD PARTICLE EFFECT (only used when "useOldParticles" is ticked)
    // --------------------------------------------------------------------

    void StartOldParticles()
    {
        if (waveParticles != null)
        {
            // Match the particle lifetime to the shockwave duration.
            var main = waveParticles.main;
            main.startLifetime = expansionDuration;

            // Final particle diameter = twice the maximum radius.
            main.startSize = maxRadius * 2f;

            waveParticles.Play();
        }
        else
        {
            Debug.LogWarning("BossShockwave: No Particle System assigned!");
        }
    }

    // Stops and hides every particle system on the shockwave prefab.
    void DisableOldParticles()
    {
        foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>())
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystemRenderer psr = ps.GetComponent<ParticleSystemRenderer>();
            if (psr != null) psr.enabled = false;
        }
    }

    // --------------------------------------------------------------------
    // CLEAN UP
    // --------------------------------------------------------------------

    // OnDestroy is called by Unity when the shockwave is removed.
    // Free the material, picture and sprite we created from code.
    void OnDestroy()
    {
        if (ringMaterial != null) Destroy(ringMaterial);
        if (flashSprite != null) Destroy(flashSprite);
        if (flashTexture != null) Destroy(flashTexture);
    }

    // --------------------------------------------------------------------
    // VALIDATE SETTINGS
    // --------------------------------------------------------------------

    // OnValidate is called by Unity when you change a value in the Inspector.
    void OnValidate()
    {
        maxRadius = Mathf.Max(0.1f, maxRadius);
        expansionDuration = Mathf.Max(0.05f, expansionDuration);
        damage = Mathf.Max(0, damage);
        bandWidth = Mathf.Max(0.05f, bandWidth);
        ringSegments = Mathf.Max(8, ringSegments);
    }
}
