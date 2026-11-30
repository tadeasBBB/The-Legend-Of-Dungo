// UnityEngine = all Unity types (MonoBehaviour, ParticleSystem, TrailRenderer, Color, ...).
using UnityEngine;
// System.Collections contains IEnumerator, needed for the small coroutine below.
using System.Collections;

// ============================================================================
// SwordSlashEffect
// Visual effects for one sword swing, in a top-down 2D game:
//   1. SLASH ARC   - one big stretched crescent that flashes white, turns light
//                    blue, grows a little and fades out (0.15 - 0.25 s).
//   2. BLADE TRAIL - a TrailRenderer behind the sword tip that is wide at the
//                    sword and tapers to nothing (0.18 s), white -> transparent.
//   3. SPARKS      - a burst of 8 - 15 small, fast, bright sparks that fly in the
//                    direction the sword is moving, shrinking and fading quickly.
//
// Everything is built from code (including the crescent texture), so there is
// nothing to set up in the Inspector. SwordAttack.cs adds this script by itself
// and calls PlaySwing() / StopSwing().
// ============================================================================
public class SwordSlashEffect : MonoBehaviour
{
    [Header("Slash Arc")]
    // How long the crescent lives, in seconds. Each swing picks a random value
    // between these two numbers.
    public float slashLifetimeMin = 0.15f;
    public float slashLifetimeMax = 0.25f;

    // Colour the crescent has at the very start (bright white) and later (light blue).
    public Color slashStartColor = Color.white;
    public Color slashEndColor = new Color(0.55f, 0.8f, 1f, 1f);

    // How thick the crescent is, relative to how far the sword reaches.
    // Bigger number = fatter crescent.
    public float slashThickness = 1.1f;

    // Size multipliers over the particle's life: starts at "from" and grows to "to"
    // ("grows slightly").
    public float slashGrowFrom = 0.9f;
    public float slashGrowTo = 1.15f;

    // If the crescent shows up rotated the wrong way (bulging towards the player
    // instead of away), tick this box.
    public bool flipSlashRotation = false;

    [Header("Blade Trail")]
    // How long the trail stays visible behind the sword (seconds).
    public float trailTime = 0.18f;

    // Width of the trail where it touches the sword (world units).
    public float trailWidth = 0.3f;

    // Where on the sword the trail starts, in the sword's own coordinates.
    // (0,0) = the middle of the Sword object. Move it to the blade tip, e.g. (0.5, 0).
    public Vector2 tipLocalOffset = Vector2.zero;

    [Header("Sparks")]
    // Each swing makes a random number of sparks between these two values.
    public int sparkCountMin = 8;
    public int sparkCountMax = 15;

    // Bright warm white.
    public Color sparkColor = new Color(1f, 0.95f, 0.75f, 1f);

    // Speed of the sparks in world units per second ("fast").
    public float sparkSpeedMin = 6f;
    public float sparkSpeedMax = 11f;

    // Sparks fan out by up to this many degrees to each side of the swing direction.
    public float sparkSpread = 15f;

    [Header("Hit Particles")]
    // The burst that plays when the sword hits an enemy.
    // How many sparks fly out per hit (random between min and max).
    public int hitCountMin = 12;
    public int hitCountMax = 20;

    // Golden yellow, so a hit looks different from the white-blue swing sparks.
    public Color hitColor = new Color(1f, 0.8f, 0.25f, 1f);

    // Speed of the hit sparks (world units per second).
    public float hitSpeedMin = 3f;
    public float hitSpeedMax = 8f;

    // Size of each hit spark in world units (random between min and max).
    // Make these bigger for a bigger burst.
    public float hitSizeMin = 0.2f;
    public float hitSizeMax = 0.4f;

    // The sparks fly away from the player, spread out by up to this many degrees
    // to each side. 180 = they fly in every direction.
    public float hitSpread = 70f;

    [Header("Sound")]
    // An AudioClip is a sound file. Drag your sounds into these two slots in the
    // Inspector. (In the Unity Editor they are also filled in automatically from
    // Assets/Audio/SFX if you leave them empty - see Awake.)
    public AudioClip slashSound;   // played at the start of every swing
    public AudioClip hitSound;     // played when the sword hits an enemy
    public AudioClip parrySound;   // played when the sword hits a wall or anything else

    // Loudness from 0 (silent) to 1 (full volume).
    [Range(0f, 1f)]
    public float slashVolume = 0.8f;
    [Range(0f, 1f)]
    public float hitVolume = 1f;
    [Range(0f, 1f)]
    public float parryVolume = 0.8f;

    // Minimum time (seconds) between two parry sounds. Stops the sound from stacking
    // up when the sword touches several wall pieces (tiles) in the same swing.
    public float parryCooldown = 0.15f;

    // Each time a sound plays, its pitch is changed randomly by up to this much, so
    // repeated swings don't sound exactly the same. 0 = always the same pitch.
    [Range(0f, 0.5f)]
    public float pitchVariation = 0.1f;

    [Header("Drawing")]
    // Higher = drawn on top of more sprites. Raise it if the effect hides behind things.
    public int sortingOrder = 20;

    // The systems that draw the effects.
    private ParticleSystem slash;
    private ParticleSystem sparks;
    private ParticleSystem hitSparks;
    private TrailRenderer bladeTrail;

    // The "speaker" that plays our sounds. Created in Awake.
    private AudioSource audioSource;

    // Time.time of the last parry sound, used for the cooldown. Starts very negative so
    // the very first parry is never blocked.
    private float lastParryTime = -999f;

    // The textures are created once and shared (static = one copy for the whole game).
    private static Texture2D crescentTexture;
    private static Texture2D dotTexture;

    // Awake runs when the object is created. We build the particle systems here.
    void Awake()
    {
        slash = CreateSlashSystem();
        // Swing sparks and hit sparks use the same kind of particle system, only the
        // name and colour differ.
        sparks = CreateSparkSystem("Sparks", sparkColor);
        hitSparks = CreateSparkSystem("HitSparks", hitColor);

        // ---- Sound setup ----
        // Use an AudioSource that is already on this object, or add a new one.
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }
        audioSource.playOnAwake = false;   // don't play anything by itself
        audioSource.spatialBlend = 0f;     // 0 = normal 2D sound (same volume everywhere)

#if UNITY_EDITOR
        // Everything between #if UNITY_EDITOR and #endif only exists inside the Unity
        // Editor (it is removed from a finished game build).
        // If no clips were dragged in, load them straight from the SFX folder.
        // AssetDatabase is the Editor's tool for loading files from the Assets folder.
        if (slashSound == null)
        {
            slashSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/Audio/SFX/sword_slash.wav");
        }
        if (hitSound == null)
        {
            hitSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/Audio/SFX/hit_sound.wav");
        }
        if (parrySound == null)
        {
            parrySound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/Audio/SFX/sword_parry.wav");
        }
#endif
    }

    // ------------------------------------------------------------------------
    // PUBLIC: called by SwordAttack
    // ------------------------------------------------------------------------

    // Starts all the effects for a swing.
    //   pivot         = the Sword Pivot (the point the sword rotates around)
    //   sword         = the Sword object (follows the swing)
    //   sweepDegrees  = how many degrees the swing covers (e.g. 120)
    //   swingSign     = +1 if the sword turns counter-clockwise, -1 if clockwise
    //   halfDuration  = how long the main (first) half of the swing takes, in seconds
    public void PlaySwing(Transform pivot, Transform sword, float sweepDegrees,
                          float swingSign, float halfDuration)
    {
        // Where is the sword compared to the pivot RIGHT NOW? At the start of the swing
        // it is resting in the middle of the arc, so this is the direction of the slash.
        Vector3 toSword = sword.position - pivot.position;
        toSword.z = 0f;                       // top-down 2D: ignore depth

        // How far the sword reaches from the pivot. If the sword sits right on the pivot
        // (distance almost 0) we fall back to sensible defaults.
        float reach = toSword.magnitude;
        Vector3 direction;
        if (reach < 0.05f)
        {
            direction = pivot.right;
            reach = 1f;
        }
        else
        {
            direction = toSword / reach;       // length 1, same direction
        }

        // ---- Sound ----
        PlaySound(slashSound, slashVolume);

        // ---- 1. Slash arc ----
        EmitSlash(pivot.position, direction, reach, sweepDegrees);

        // ---- 2. Blade trail ----
        StartTrail(sword);

        // ---- 3. Sparks ----
        // The sword is fastest around the middle of the first half of the swing, so the
        // sparks are fired after 40 % of that half (slightly before the exact middle
        // looks best).
        StartCoroutine(SparksAfterDelay(pivot, sword, swingSign, halfDuration * 0.4f));
    }

    // Stops the trail from growing (called when the swing ends).
    public void StopSwing()
    {
        if (bladeTrail != null)
        {
            // emitting = false: no new trail is added; the existing trail fades by itself.
            bladeTrail.emitting = false;
        }
    }

    // ------------------------------------------------------------------------
    // 1. SLASH ARC
    // ------------------------------------------------------------------------

    ParticleSystem CreateSlashSystem()
    {
        ParticleSystem ps = NewParticleSystem("SlashArc");

        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        // World space: the crescent stays where it was created, even if the player walks on.
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        main.startColor = slashStartColor;
        main.maxParticles = 10;
        // startSize3D lets us give width and height separately = a STRETCHED crescent.
        main.startSize3D = true;
        main.gravityModifier = 0f;

        // We spawn the particle ourselves with Emit(), so no automatic emission or shape.
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        // Colour over lifetime: bright white -> light blue -> transparent.
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(slashStartColor, 0f),   // white at the start
                new GradientColorKey(slashStartColor, 0.15f),// stays white for a moment
                new GradientColorKey(slashEndColor, 0.6f)    // then light blue
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(1f, 0f),                // fully visible
                new GradientAlphaKey(0.9f, 0.4f),
                new GradientAlphaKey(0f, 1f)                 // gone at the end
            });
        col.color = gradient;

        // Size over lifetime: grows slightly (e.g. 0.9 -> 1.15 times its starting size).
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(
            1f,
            new AnimationCurve(
                new Keyframe(0f, slashGrowFrom),
                new Keyframe(1f, slashGrowTo)));

        SetupRenderer(ps, GetCrescentTexture(), false);
        return ps;
    }

    // Creates ONE crescent particle in front of the pivot.
    void EmitSlash(Vector3 pivotPosition, Vector3 direction, float reach, float sweepDegrees)
    {
        // Length of the crescent (along the arc): the straight line between the two ends
        // of the swing. 2 * r * sin(half the angle).
        float halfSweep = Mathf.Clamp(sweepDegrees, 20f, 170f) * 0.5f * Mathf.Deg2Rad;
        float length = 2f * reach * Mathf.Sin(halfSweep);

        // Thickness (the direction pointing away from the player).
        float thickness = reach * slashThickness;

        // The texture's outer (round) edge is on its right side, so we put the middle of
        // the particle half a thickness inside the tip of the sword's reach.
        Vector3 center = pivotPosition + direction * (reach * 1.05f - thickness * 0.5f);

        // Angle of "direction" in degrees: 0 = pointing right, 90 = up.
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        // Unity's particle rotation turns CLOCKWISE for positive numbers, but Atan2 gives
        // a counter-clockwise angle, so we negate it.
        float rotation = flipSlashRotation ? angle : -angle;

        // EmitParams = a bundle of settings that override the system's defaults for the
        // particles we emit right now.
        ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
        p.position = center;
        p.velocity = Vector3.zero;
        p.rotation = rotation;
        p.startSize3D = new Vector3(thickness, length, 1f); // x = thickness, y = length
        p.startLifetime = Random.Range(slashLifetimeMin, slashLifetimeMax);

        // Emit(params, 1) creates exactly one particle = one crescent per swing.
        slash.Emit(p, 1);
    }

    // ------------------------------------------------------------------------
    // 2. BLADE TRAIL
    // ------------------------------------------------------------------------

    // Starts the glowing line that follows the sword tip while it swings.
    void StartTrail(Transform sword)
    {
        // Create the TrailRenderer the first time we need it.
        if (bladeTrail == null)
        {
            GameObject go = new GameObject("BladeTrail");
            bladeTrail = go.AddComponent<TrailRenderer>();

            // How long each point of the trail lives.
            bladeTrail.time = trailTime;

            // Width: the curve goes from full width (at the sword) to 0 (at the tail end).
            // "widthMultiplier" scales the curve to our real width in world units.
            bladeTrail.widthCurve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(1f, 0f));
            bladeTrail.widthMultiplier = trailWidth;

            // Colour: white at the sword -> fully transparent at the end of the trail.
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0f, 1f)
                });
            bladeTrail.colorGradient = gradient;

            // Smooth rounded ends, and a point every 2 cm of movement so curves look smooth.
            bladeTrail.numCapVertices = 4;
            bladeTrail.minVertexDistance = 0.02f;

            bladeTrail.sortingOrder = sortingOrder - 1;   // just under the slash arc
            bladeTrail.material = CreateMaterial(null);
        }

        // Glue the trail to the sword so it moves with it.
        // SetParent(sword, false) = become a child but keep our own local position.
        bladeTrail.transform.SetParent(sword, false);
        bladeTrail.transform.localPosition = tipLocalOffset;

        // Clear any old trail, so there is no line from where the sword was last time,
        // then start drawing.
        bladeTrail.Clear();
        bladeTrail.emitting = true;
    }

    // ------------------------------------------------------------------------
    // 3. SPARKS
    // ------------------------------------------------------------------------

    ParticleSystem CreateSparkSystem(string objectName, Color color)
    {
        ParticleSystem ps = NewParticleSystem(objectName);

        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = color;
        main.maxParticles = 100;
        main.gravityModifier = 0f;           // top-down: nothing falls

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;            // we use Emit() from code
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        // Fade out quickly...
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0f, 1f)
            });
        col.color = gradient;

        // ...and shrink to nothing.
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(
            1f,
            new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

        // "true" = draw each spark stretched along its direction of travel (like a
        // short streak), which looks much faster than a round dot.
        SetupRenderer(ps, GetDotTexture(), true);
        return ps;
    }

    // Waits a moment (so the sword has reached full speed), then fires the sparks.
    IEnumerator SparksAfterDelay(Transform pivot, Transform sword, float swingSign, float delay)
    {
        // Pause this method for "delay" seconds, then continue below.
        yield return new WaitForSeconds(delay);

        // The sword's current position, relative to the pivot.
        Vector3 radial = sword.position - pivot.position;
        radial.z = 0f;
        if (radial.sqrMagnitude < 0.0025f)
        {
            radial = pivot.right;
        }
        radial.Normalize();

        // The direction the sword is MOVING is at a right angle (90 degrees) to the line
        // from the pivot to the sword. Turn left (+90) for a counter-clockwise swing,
        // right (-90) for a clockwise swing.
        Vector3 swingDirection = Quaternion.Euler(0f, 0f, 90f * swingSign) * radial;

        // Sparks leave from the sword tip (where the trail is).
        Vector3 origin = (bladeTrail != null) ? bladeTrail.transform.position : sword.position;

        // Random.Range with two ints: the max is exclusive, so +1 includes sparkCountMax.
        int count = Random.Range(sparkCountMin, sparkCountMax + 1);

        for (int i = 0; i < count; i++)
        {
            // Turn the swing direction a little to the left or right at random.
            Vector3 dir = Quaternion.Euler(0f, 0f, Random.Range(-sparkSpread, sparkSpread))
                          * swingDirection;

            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
            p.position = origin;
            p.velocity = dir * Random.Range(sparkSpeedMin, sparkSpeedMax);
            p.startLifetime = Random.Range(0.15f, 0.3f);   // short-lived
            p.startSize = Random.Range(0.04f, 0.09f);      // small
            sparks.Emit(p, 1);
        }
    }

    // ------------------------------------------------------------------------
    // 4. HIT PARTICLES
    // ------------------------------------------------------------------------

    // Plays a burst of sparks when the sword hits an enemy. Called by SwordHitbox.cs.
    //   hitPosition = the spot where the sword touched the enemy
    //   awayFrom    = the point the sparks fly away from (the player / sword pivot)
    public void PlayHit(Vector3 hitPosition, Vector3 awayFrom)
    {
        // Direction from the player to the hit spot = the direction the sparks fly.
        Vector3 direction = hitPosition - awayFrom;
        direction.z = 0f;                      // top-down 2D: ignore depth
        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = Vector3.right;         // fallback so we never divide by zero
        }
        direction.Normalize();

        // Play the hit sound together with the sparks.
        PlaySound(hitSound, hitVolume);

        int count = Random.Range(hitCountMin, hitCountMax + 1);

        for (int i = 0; i < count; i++)
        {
            // Turn the direction randomly to the left or right (up to hitSpread degrees).
            Vector3 dir = Quaternion.Euler(0f, 0f, Random.Range(-hitSpread, hitSpread))
                          * direction;

            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
            p.position = hitPosition;
            p.velocity = dir * Random.Range(hitSpeedMin, hitSpeedMax);
            p.startLifetime = Random.Range(0.15f, 0.35f);
            p.startSize = Random.Range(hitSizeMin, hitSizeMax);
            hitSparks.Emit(p, 1);
        }
    }

    // Plays the parry sound when the sword hits something that is not an enemy
    // (a wall, a crate, ...). Called by SwordHitbox.cs.
    public void PlayParry()
    {
        // Time.time = seconds since the game started. If the last parry sound was too
        // recent, skip this one (see parryCooldown).
        if (Time.time < lastParryTime + parryCooldown)
        {
            return;
        }
        lastParryTime = Time.time;

        PlaySound(parrySound, parryVolume);
    }

    // ------------------------------------------------------------------------
    // HELPERS
    // ------------------------------------------------------------------------

    // Plays a sound once, with a slightly random pitch.
    void PlaySound(AudioClip clip, float volume)
    {
        // No clip assigned (slot left empty)? Then there is nothing to play.
        if (clip == null)
        {
            return;
        }

        // Pitch 1 = normal. 0.9 = a bit lower/slower, 1.1 = a bit higher/faster.
        audioSource.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);

        // PlayOneShot plays the clip on top of anything already playing, so quick
        // repeated swings don't cut each other off. The second number is the volume.
        audioSource.PlayOneShot(clip, volume);
    }

    // (The two lines below say the same thing about the same method.)
    // Creates an empty child object with a stopped ParticleSystem on it.
    // Makes a new child object with an (empty, stopped) particle system on it.
    // objectName is just the name shown in the Hierarchy.
    ParticleSystem NewParticleSystem(string objectName)
    {
        // Create an empty GameObject.
        GameObject go = new GameObject(objectName);
        // Make it a child of this object (false = keep its position relative to us).
        go.transform.SetParent(transform, false);
        // Add the ParticleSystem component to it.
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        // A new particle system starts playing by default; stop it and clear leftovers.
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return ps;
    }

    // Sets up how a particle system is drawn.
    void SetupRenderer(ParticleSystem ps, Texture2D texture, bool stretched)
    {
        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.sortingOrder = sortingOrder;
        r.material = CreateMaterial(texture);

        if (stretched)
        {
            // Stretch the particle in its direction of travel.
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;   // faster particles get longer
            r.lengthScale = 1.5f;      // base length compared to the width
        }
    }

    // A simple unlit material. "Sprites/Default" works with the URP 2D Renderer and
    // uses the particle colour and transparency.
    // Builds a simple material for the particles. "Sprites/Default" is a basic 2D shader
    // that shows a texture with the particle's color applied.
    Material CreateMaterial(Texture2D texture)
    {
        Material material = new Material(Shader.Find("Sprites/Default"));
        // Use the given picture (crescent or dot) as the particle's look, if there is one.
        if (texture != null)
        {
            material.mainTexture = texture;
        }
        return material;
    }

    // Builds the crescent picture in code, once.
    // The round (convex) edge is on the RIGHT, the two pointed tips are on the left.
    // It is made by taking a big circle and cutting a second circle out of it.
    static Texture2D GetCrescentTexture()
    {
        if (crescentTexture != null)
        {
            return crescentTexture;
        }

        int size = 128;
        crescentTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        crescentTexture.wrapMode = TextureWrapMode.Clamp;
        crescentTexture.filterMode = FilterMode.Bilinear;

        // How wide the soft edge is (in the -1..1 coordinate system used below).
        float soft = 0.15f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Turn the pixel number into coordinates from -1 to +1 (0,0 = middle).
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;

                // Distance to the middle of the big circle (radius 1)...
                float outer = Mathf.Sqrt(u * u + v * v);
                // ...and to the middle of the cutting circle (shifted left, radius 0.9).
                float inner = Mathf.Sqrt((u + 0.5f) * (u + 0.5f) + v * v);

                // 1 inside the big circle, fading to 0 at its edge.
                float insideOuter = Mathf.Clamp01((1f - outer) / soft);
                // 0 inside the cutting circle, fading up to 1 outside of it.
                float outsideInner = Mathf.Clamp01((inner - 0.9f) / soft);

                // Both must be true: inside the big circle AND outside the cutting circle.
                float alpha = insideOuter * outsideInner;
                crescentTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        crescentTexture.Apply();   // upload the pixels to the graphics card
        return crescentTexture;
    }

    // A small soft round dot for the sparks.
    // "public" so other effect scripts (DashEffect) can reuse the same picture.
    public static Texture2D GetDotTexture()
    {
        if (dotTexture != null)
        {
            return dotTexture;
        }

        int size = 32;
        dotTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        dotTexture.wrapMode = TextureWrapMode.Clamp;

        float radius = size / 2f;
        Vector2 center = new Vector2(radius, radius);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // 0 in the middle, 1 at the edge.
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center) / radius;
                // Bright in the middle, soft fade to the edge.
                float alpha = Mathf.Clamp01(1f - distance);
                dotTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        dotTexture.Apply();
        return dotTexture;
    }
}
