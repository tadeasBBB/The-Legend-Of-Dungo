
using UnityEngine;

// Lets the player shoot a fireball toward the mouse, with a cooldown.
public class FireballAttack : MonoBehaviour
{
    [Header("Fireball")]
    // The fireball object that gets copied for every shot.
    public Fireball fireballPrefab;
    // Which mouse button shoots: 0 = left, 1 = right, 2 = middle.
    public int mouseButton = 1;
    // Seconds between two shots (skills can shorten it).
    public float cooldown = 5f;
    // How far from the player's centre the fireball appears.
    public float spawnDistance = 0.9f;

    // The cooldown without any skills. Hidden in the Inspector; SkillTree reads it.
    [HideInInspector] public float baseCooldown;

    [Header("Sound")]
    // Sound played when casting (optional).
    public AudioClip castSound;
    [Range(0f, 1f)] public float castVolume = 1f;

    // The player's movement script, the game camera, and the time when the next shot
    // is allowed.
    private PlayerMovement movement;
    private Camera cam;
    private float cooldownEnd;

    void Awake()
    {
        // Save the original cooldown before other scripts modify it.
        baseCooldown = cooldown;
    }

    void Start()
    {
        // Look these up once and keep them.
        movement = GetComponent<PlayerMovement>();
        cam = Camera.main;
    }

    void Update()
    {
        // No shooting while dead or in the middle of a dash.
        bool dead = movement != null && movement.IsDead;
        bool dashing = movement != null && movement.IsDashing;

        // Shoot when the button was just pressed and the cooldown is over.
        // Time.time = seconds since the game started.
        if (!dead && !dashing &&
            Input.GetMouseButtonDown(mouseButton) &&
            Time.time >= cooldownEnd)
        {
            Shoot();
        }
    }

    // Creates one fireball.
    void Shoot()
    {
        if (fireballPrefab == null)
        {
            Debug.LogWarning("FireballAttack: no fireballPrefab assigned.", this);
            return;
        }

        if (cam == null)
            cam = Camera.main;

        // Start from the player; aim where the player faces, as a fallback.
        Vector2 origin = transform.position;
        Vector2 dir = movement != null ? movement.FacingDirection : Vector2.right;

        if (cam != null)
        {
            // Convert the mouse position from screen pixels to a position in the game world.
            Vector2 mouse = cam.ScreenToWorldPoint(Input.mousePosition);

            // Aim at the mouse unless it is almost exactly on the player. "normalized" gives a
            // direction of length 1.
            if ((mouse - origin).sqrMagnitude > 0.01f)
                dir = (mouse - origin).normalized;
        }

        // Spawn a bit in front of the player, at the same depth (z).
        Vector3 pos = origin + dir * spawnDistance;
        pos.z = transform.position.z;

        // Instantiate = create a copy of the prefab. Launch gives it its direction and
        // tells it who shot it, so it does not hit the player.
        Fireball fb = Instantiate(fireballPrefab, pos, Quaternion.identity);
        fb.Launch(dir, transform);

        if (castSound != null)
        {
            // A separate temporary object plays the sound, then is removed when it ends.
            GameObject go = new GameObject("FireballCastSound");
            AudioSource src = go.AddComponent<AudioSource>();

            src.clip = castSound;
            src.volume = castVolume;
            // spatialBlend 0 = normal 2D sound, equally loud everywhere.
            src.spatialBlend = 0f;
            src.Play();

            Destroy(go, castSound.length + 0.1f);
        }

        // Start the cooldown.
        cooldownEnd = Time.time + cooldown;
    }
}
