// UnityEngine = all Unity types (MonoBehaviour, Color, Collider2D, Time, ...).
using UnityEngine;
// UnityEngine.Events gives us UnityEvent, an event you can hook up in the Inspector.
using UnityEngine.Events;

// ============================================================================
// BossHealth
// Health of the boss, in percent (100 = full). Bosscript adds this automatically.
//   Sword hit    -> -1.667 %  (20 sword hits = one phase)
//   Dash hit     -> -1.667 %  (once per dash)
//   Fireball hit -> -8.333 %  (worth 5 sword hits)
// There is no built-in bar: make your own UI and read the health from here
// (CurrentHealth / HealthPercent), or hook up the onHealthChanged event in the
// Inspector (it sends 0..1, e.g. into a Slider's "Set Value").
// The boss cannot die: health never goes below "minHealth" (1 %).
//
// Who calls this script:
//   - SwordHitbox.cs  calls TakeSwordHit()    when the sword touches the boss
//   - Fireball.cs     calls TakeFireballHit() when a fireball explodes near the boss
//   - this script itself checks for dash hits (see FixedUpdate below)
// ============================================================================
public class BossHealth : MonoBehaviour
{
    // --------------------------------------------------------------------
    // SETTINGS (shown in the Inspector)
    // --------------------------------------------------------------------

    [Header("Health (percent)")]
    // The health the boss starts with. 100 = a full health bar.
    public float maxHealth = 100f;

    // Health never drops below this, so the boss cannot die. Set to 0 to let it die.
    public float minHealth = 1f;

    // How long the body stays after dying (used by the slow motion in ENDLEVEL).
    public float deathDelay = 0f;

    // How many percent each kind of hit takes away.
    // 100 % / 3 phases / 20 hits = 1.6667 % per sword hit.
    public float swordDamage = 1.6667f;
    public float dashDamage = 1.6667f;
    public float fireballDamage = 8.3333f;

    [Header("Hit rules")]
    // The sword touches several colliders in one swing; only one hit counts per this time.
    public float swordHitCooldown = 0.4f;

    // How close the player (while dashing) has to be to the boss to count as a dash hit.
    public float dashContactDistance = 0.15f;

    [Header("Hit Flash")]
    // The color the boss turns when he is hit, and how long the flash fades (seconds).
    public Color flashColor = new Color(1f, 0.35f, 0.35f, 1f);
    public float flashTime = 0.15f;

    [Header("Events")]
    // Fires whenever the health changes (also once at the start). Value = 0..1.
    // In the Inspector you can click "+" and connect it to something,
    // e.g. a Slider's "value", so the bar follows the boss' health.
    public UnityEvent<float> onHealthChanged;

    // Hits are multiplied by this (ENDLEVEL: double while the boss is stunned).
    [HideInInspector] public float damageTakenMultiplier = 1f;

    // Fires after every hit with the percent taken away.
    // Other scripts subscribe with "+=" (EndBossFight does, for sparks and numbers).
    public event System.Action<float> Damaged;

    // --------------------------------------------------------------------
    // PUBLIC INFORMATION (other scripts can read these, but not change them)
    // --------------------------------------------------------------------

    // "=>" is a short way to write "return this value".
    // The current health in percent (e.g. 73.5).
    public float CurrentHealth => health;

    // The starting / maximum health.
    public float MaxHealth => maxHealth;

    // Health as a number from 0 to 1 (1 = full). A Slider uses exactly this.
    // The "? :" part means: if maxHealth is above 0 use health / maxHealth, otherwise 0
    // (so we never divide by zero).
    public float HealthPercent => maxHealth > 0f ? health / maxHealth : 0f;   // 0..1

    // True when the health has reached 0. With minHealth = 1 this never happens.
    public bool IsDead => health <= 0f;

    // --------------------------------------------------------------------
    // INTERNAL VARIABLES (private = only this script uses them)
    // --------------------------------------------------------------------

    // The current health in percent.
    private float health;

    // Time.time of the last counted sword hit. Starts very negative so the first hit counts.
    private float lastSwordHitTime = -999f;

    // True once this dash has already hurt the boss, so one dash = one hit.
    private bool dashHitApplied;

    // The boss' own collider, and the player's script and collider (for the dash check).
    private Collider2D myCollider;
    private PlayerMovement playerMovement;
    private Collider2D playerCollider;

    // Hit flash: every sprite of the boss, and the color each one had before the flash.
    private SpriteRenderer[] renderers;
    private Color[] originalColors;

    // Time.time when the latest flash started, and whether a flash is playing now.
    private float flashStart = -999f;
    private bool flashing;

    // Start is called by Unity once, just before the first frame.
    void Start()
    {
        // Start with full health.
        health = maxHealth;

        // The collider on the boss (used to measure the distance to a dashing player).
        myCollider = GetComponent<Collider2D>();

        // Find every sprite on the boss and its children (true = also switched-off ones,
        // like the boss' "charge" picture), and remember their normal colors.
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        originalColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
            originalColors[i] = renderers[i].color;

        // Tell the health bar the starting value (1 = full). "?." means: only call
        // Invoke if the event exists. It is what makes the bar start full.
        onHealthChanged?.Invoke(HealthPercent);
    }

    // --------------------------------------------------------------------
    // DAMAGE (called by the sword, the fireball and the dash check below)
    // --------------------------------------------------------------------

    // Called by SwordHitbox when the sword touches the boss.
    // Returns true when the hit counted (so the caller can play sparks only then).
    public bool TakeSwordHit()
    {
        // A dead boss can't be hit.
        if (IsDead) return false;

        // The sword touches several colliders in one swing. If the last counted hit was
        // less than swordHitCooldown seconds ago, ignore this one.
        if (Time.time < lastSwordHitTime + swordHitCooldown) return false;

        // Remember when this hit happened, then deal the damage.
        lastSwordHitTime = Time.time;
        TakeDamage(swordDamage);
        return true;
    }

    // Called by Fireball when an explosion reaches the boss.
    public void TakeFireballHit()
    {
        TakeDamage(fireballDamage);
    }

    // Takes away "percent" health (e.g. 5 = five percent). Used by all the hits above.
    public void TakeDamage(float percent)
    {
        if (IsDead) return;

        // Mathf.Max picks the bigger number, so health can never go below minHealth.
        percent *= damageTakenMultiplier;
        health = Mathf.Max(minHealth, health - percent);
        Damaged?.Invoke(percent);

        // Start the red flash.
        flashStart = Time.time;
        flashing = true;

        // Tell the health bar about the new value.
        onHealthChanged?.Invoke(HealthPercent);

        // Only happens when minHealth is set to 0.
        if (health <= 0f)
            Die();
    }

    // The boss is removed from the game.
    void Die()
    {
        Debug.Log("Boss defeated!");
        Destroy(gameObject, deathDelay);
    }

    // --------------------------------------------------------------------
    // DASH HIT (same idea as Enemy: one hit per dash)
    // --------------------------------------------------------------------

    // FixedUpdate runs at a fixed rate (physics speed), like the Enemy script's dash check.
    void FixedUpdate()
    {
        // Find the player once (and keep what we found).
        if (playerMovement == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null)
            {
                playerMovement = p.GetComponent<PlayerMovement>();
                playerCollider = p.GetComponent<Collider2D>();
            }

            // Still no player: nothing to check.
            if (playerMovement == null) return;
        }

        // The player is not dashing: allow a new dash hit next time and stop here.
        if (!playerMovement.IsDashing)
        {
            dashHitApplied = false;
            return;
        }

        // This dash already hit the boss, or we are missing a collider: nothing to do.
        if (dashHitApplied || myCollider == null || playerCollider == null) return;

        // Distance between the edges of the two colliders (0 or negative = touching).
        if (myCollider.Distance(playerCollider).distance <= dashContactDistance)
        {
            dashHitApplied = true;
            TakeDamage(dashDamage);
        }
    }

    // --------------------------------------------------------------------
    // HIT FLASH
    // --------------------------------------------------------------------

    // Update runs every frame and tints the boss red for a moment after a hit.
    void Update()
    {
        // No flash playing: nothing to do.
        if (!flashing) return;

        // t goes from 0 (the flash just started) to 1 (the flash is over).
        float t = (Time.time - flashStart) / flashTime;

        for (int i = 0; i < renderers.Length; i++)
        {
            // A sprite may have been destroyed in the meantime.
            if (renderers[i] == null) continue;

            // Flash over: normal color. Otherwise blend from the flash color back to normal.
            renderers[i].color = t >= 1f
                ? originalColors[i]
                : Color.Lerp(flashColor, originalColors[i], t);
        }

        // Switch the flash off once it has finished.
        if (t >= 1f) flashing = false;
    }
}
