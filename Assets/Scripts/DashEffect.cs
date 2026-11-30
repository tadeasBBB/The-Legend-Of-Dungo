// UnityEngine = all Unity types (MonoBehaviour, ParticleSystem, AudioSource, Color, ...).
using UnityEngine;

// ============================================================================
// DashEffect
// Sound and particles for the player's dash:
//   1. DUST PUFF  - a burst of soft grey puffs kicked up BEHIND the player at the
//                   start of the dash (the opposite direction of the dash).
//   2. DASH TRAIL - light-blue sparkles left along the path while dashing.
//   3. SOUND      - plays dash_sound.wav when the dash starts.
//
// Goes on the Player (the object with PlayerMovement). You do not have to add it
// yourself: PlayerMovement.cs adds it automatically and calls PlayDash() when a
// dash starts and StopDash() when it ends. The particle systems are built from code.
// ============================================================================
public class DashEffect : MonoBehaviour
{
    [Header("Dust Puff")]
    // Colour of the dust puffs (soft grey-beige). The last number is opacity (0 - 1).
    public Color dustColor = new Color(0.85f, 0.82f, 0.75f, 0.7f);

    // How many puffs appear at the start of a dash (random between min and max).
    public int dustCountMin = 8;
    public int dustCountMax = 12;

    // Size of each puff in world units (random between min and max).
    public float dustSizeMin = 0.25f;
    public float dustSizeMax = 0.5f;

    [Header("Dash Trail")]
    // Colour of the sparkles along the dash path.
    public Color trailColor = new Color(0.7f, 0.9f, 1f, 0.9f);

    // How many sparkles are created for every 1 world unit the player travels.
    // Higher = a denser trail.
    public float trailDensity = 12f;

    [Header("Sound")]
    // Drag your dash sound here. (In the Unity Editor an empty slot is filled
    // automatically from Assets/Audio/SFX/dash_sound.wav.)
    public AudioClip dashSound;

    // Loudness from 0 (silent) to 1 (full volume).
    [Range(0f, 1f)]
    public float dashVolume = 0.8f;

    // The pitch is changed randomly by up to this much each dash, so it doesn't sound
    // exactly the same every time. 0 = always the same.
    [Range(0f, 0.5f)]
    public float pitchVariation = 0.08f;

    [Header("Shield Bubble")]
    // A glowing bubble around the player while dashing.
    public Color shieldColor = new Color(0.45f, 0.8f, 1f, 1f);

    // Diameter of the bubble in world units.
    public float shieldDiameter = 1.8f;

    // How fast the bubble pulses, and how much (0.06 = +-6% size).
    public float shieldPulseSpeed = 25f;
    public float shieldPulseAmount = 0.06f;

    // Seconds the bubble takes to fade after the dash ends.
    public float shieldFadeTime = 0.12f;

    [Header("Drawing")]
    // Higher = drawn on top of more sprites. If the dust is drawn OVER the player and
    // you want it behind, set this lower than the player's sprite "Order in Layer".
    public int sortingOrder = 5;

    // The two particle systems and the speaker.
    private ParticleSystem dust;
    private ParticleSystem trail;
    private AudioSource audioSource;

    // Shield bubble.
    private SpriteRenderer shield;
    private bool shieldActive;
    private float shieldAlpha;

    // Awake runs when the object is created. We build everything here.
    void Awake()
    {
        dust = CreateDustSystem();
        trail = CreateTrailSystem();
        shield = CreateShield();

        // Use an AudioSource already on the player, or add a new one.
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }
        audioSource.playOnAwake = false;   // don't play by itself
        audioSource.spatialBlend = 0f;     // 0 = normal 2D sound

#if UNITY_EDITOR
        // Only exists inside the Unity Editor: load the sound from the SFX folder if the
        // slot was left empty. (A finished game build needs the clip dragged in.)
        if (dashSound == null)
        {
            dashSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/Audio/SFX/dash_sound.wav");
        }
#endif
    }

    // ------------------------------------------------------------------------
    // PUBLIC: called by PlayerMovement
    // ------------------------------------------------------------------------

    // Call when a dash starts. "direction" = the direction the player dashes in.
    public void PlayDash(Vector2 direction)
    {
        // ---- Sound ----
        if (dashSound != null)
        {
            audioSource.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
            // PlayOneShot plays on top of other sounds instead of cutting them off.
            audioSource.PlayOneShot(dashSound, dashVolume);
        }

        // ---- Dust puffs ----
        // The dust flies BACKWARDS, so use the opposite of the dash direction.
        Vector3 backwards = -(Vector3)direction.normalized;
        int count = Random.Range(dustCountMin, dustCountMax + 1);

        for (int i = 0; i < count; i++)
        {
            // Turn the backwards direction randomly up to 60 degrees to each side,
            // so the puffs fan out in a cone.
            Vector3 dir = Quaternion.Euler(0f, 0f, Random.Range(-60f, 60f)) * backwards;

            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
            // Start at the player, with a small random offset so puffs don't overlap exactly.
            p.position = transform.position + (Vector3)Random.insideUnitCircle * 0.15f;
            p.velocity = dir * Random.Range(0.8f, 2.5f);
            p.startLifetime = Random.Range(0.3f, 0.5f);
            p.startSize = Random.Range(dustSizeMin, dustSizeMax);
            // A random spin makes each puff look different.
            p.rotation = Random.Range(0f, 360f);
            dust.Emit(p, 1);
        }

        // ---- Dash trail ----
        // rateOverDistance = how many particles are created per world unit the emitter
        // moves. Setting it above 0 starts the trail; StopDash() sets it back to 0.
        ParticleSystem.EmissionModule emission = trail.emission;
        emission.rateOverDistance = trailDensity;
        trail.Play();

        // ---- Shield bubble ----
        shieldActive = true;
    }

    // Call when the dash ends. Stops making new sparkles (existing ones fade by themselves).
    public void StopDash()
    {
        ParticleSystem.EmissionModule emission = trail.emission;
        emission.rateOverDistance = 0f;
        shieldActive = false;   // the bubble fades out in Update
    }

    // (Update runs once every frame.)
    // Animates the shield: pulse while dashing, fade out afterwards.
    void Update()
    {
        if (shield == null) return;

        // Move the bubble's visibility toward 1 (dashing) or 0 (not dashing), then hide it
        // completely when it reaches 0.
        float target = shieldActive ? 1f : 0f;
        float step = shieldFadeTime > 0f ? Time.deltaTime / shieldFadeTime : 1f;
        shieldAlpha = Mathf.MoveTowards(shieldAlpha, target, step);

        shield.enabled = shieldAlpha > 0f;
        if (!shield.enabled) return;

        Color c = shieldColor;
        c.a = shieldAlpha;
        shield.color = c;

        // lossyScale is the player's total size in the world; dividing by it cancels it out.
        // Keep the same world size no matter how the player is scaled, with a pulse.
        float pulse = 1f + Mathf.Sin(Time.time * shieldPulseSpeed) * shieldPulseAmount;
        Vector3 parentScale = transform.lossyScale;
        float sx = parentScale.x != 0f ? 1f / Mathf.Abs(parentScale.x) : 1f;
        float sy = parentScale.y != 0f ? 1f / Mathf.Abs(parentScale.y) : 1f;
        shield.transform.localScale = new Vector3(sx, sy, 1f) * (shieldDiameter * pulse);
        shield.transform.rotation = Quaternion.identity;
    }

    // Builds the bubble: a child object with a round sprite (soft fill + bright rim).
    SpriteRenderer CreateShield()
    {
        GameObject go = new GameObject("DashShield");
        go.transform.SetParent(transform, false);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = MakeBubbleSprite();
        sr.material = new Material(Shader.Find("Sprites/Default"));
        sr.sortingOrder = sortingOrder + 1;
        sr.enabled = false;
        return sr;
    }

    // The bubble picture is made once and shared ("static").
    static Sprite bubbleSprite;

    // Draws the bubble pixel by pixel: "d" is the distance from the middle (0) to the
    // edge (1), and "a" is how visible that pixel is.
    static Sprite MakeBubbleSprite()
    {
        if (bubbleSprite != null) return bubbleSprite;

        // 128 x 128 pixels with transparency.
        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) / half;
                float a = 0f;
                if (d < 1f)
                {
                    a = 0.12f + 0.15f * d * d;                       // soft fill, denser to the edge
                    a += Mathf.Clamp01(1f - Mathf.Abs(d - 0.93f) / 0.07f) * 0.75f;   // bright rim
                    a *= Mathf.Clamp01((1f - d) / 0.02f);            // anti-aliased outer edge
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
            }
        }
        // Apply uploads the changed pixels; Sprite.Create turns the texture into a sprite.
        tex.Apply();

        bubbleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return bubbleSprite;
    }

    // ------------------------------------------------------------------------
    // BUILDING THE PARTICLE SYSTEMS
    // ------------------------------------------------------------------------

    ParticleSystem CreateDustSystem()
    {
        ParticleSystem ps = NewParticleSystem("DashDust");

        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        // World space: the puffs stay where they were created while the player moves on.
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = dustColor;
        main.startSpeed = 0f;             // we give each puff its own speed with Emit()
        main.maxParticles = 60;
        main.gravityModifier = 0f;        // top-down: nothing falls

        // No automatic emission or shape: we use Emit() from code.
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        // Fade out.
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FadeOutGradient();

        // Puffs GROW as they fade, like real dust spreading out (0.6x -> 1.5x size).
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(
            1f,
            new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.5f)));

        SetupRenderer(ps);
        return ps;
    }

    ParticleSystem CreateTrailSystem()
    {
        ParticleSystem ps = NewParticleSystem("DashTrail");

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;                 // keeps running; we control it with rateOverDistance
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = trailColor;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
        main.maxParticles = 150;
        main.gravityModifier = 0f;

        // Both rates start at 0: the trail only appears while PlayDash has switched
        // rateOverDistance on.
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.rateOverDistance = 0f;

        // Spawn in a small circle around the player so the trail has some width.
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.2f;

        // Fade out and shrink.
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FadeOutGradient();

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(
            1f,
            new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

        SetupRenderer(ps);
        return ps;
    }

    // A colour gradient that keeps the start colour but fades the opacity from 1 to 0.
    Gradient FadeOutGradient()
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(Color.white, 0f),   // white = "don't change the colour"
                new GradientColorKey(Color.white, 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(1f, 0f),            // fully visible at the start
                new GradientAlphaKey(0f, 1f)             // invisible at the end
            });
        return gradient;
    }

    // Creates an empty child object with a stopped ParticleSystem on it.
    ParticleSystem NewParticleSystem(string objectName)
    {
        GameObject go = new GameObject(objectName);
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return ps;
    }

    // Sets how the particles are drawn: soft round dot picture, unlit 2D material.
    void SetupRenderer(ParticleSystem ps)
    {
        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.sortingOrder = sortingOrder;

        // "Sprites/Default" works with the URP 2D Renderer and uses the particle colour.
        Material material = new Material(Shader.Find("Sprites/Default"));
        // Reuse the soft dot picture that SwordSlashEffect already creates.
        material.mainTexture = SwordSlashEffect.GetDotTexture();
        r.material = material;
    }
}
