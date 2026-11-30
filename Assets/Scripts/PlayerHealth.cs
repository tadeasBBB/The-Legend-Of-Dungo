
using UnityEngine;

// The player's hearts: taking damage, healing and dying.
public class PlayerHealth : MonoBehaviour
{
    [Header("Health")]
    // The heart pictures. Their number is the maximum health.
    public GameObject[] hearts;
    // Seconds after a hit during which no further damage is taken.
    public float invincibleTime = 1f;

    [Header("Death Screen")]
    public GameObject deathScreen;

    [Header("Death Sound")]
    // Played once when the player dies. If left empty, it is loaded from
    // Assets/Audio/endgamemusic.wav while in the Unity Editor.
    public AudioClip endGameSound;
    [Range(0f, 1f)] public float endGameVolume = 1f;

    [Header("Boss Room Death (falls into Level1)")]
    // Played on the black screen before Level1 loads (Assets/Audio/CAVEFALLING.wav).
    public AudioClip caveFallSound;
    [Range(0f, 1f)] public float caveFallVolume = 1f;

    // Public information.
    // "=>" makes a read-only property: other scripts can read but not change it.
    public int CurrentHealth => health;
    public bool IsDead => health <= 0;

    // Private variables.
    // Current health, and when the last hit happened (-999 = never).
    private int health;
    private float lastHitTime = -999f;

    // The red flash effect and the movement script.
    private HitFlash flash;
    private PlayerMovement movement;

    // Start runs once before the first frame.
    void Start()
    {
        movement = GetComponent<PlayerMovement>();

        // Start with full health.
        health = hearts.Length;

        if (health == 0)
        {
            Debug.LogWarning("PlayerHealth: No hearts assigned. Using 5 health.");
            health = 5;
        }

        // Show all hearts.
        foreach (GameObject heart in hearts)
        {
            if (heart != null)
                heart.SetActive(true);
        }

        // Hide death screen at the beginning.
        if (deathScreen != null)
        {
            deathScreen.SetActive(false);
        }

        // Get or add HitFlash.
        flash = GetComponent<HitFlash>();

        if (flash == null)
        {
            flash = gameObject.AddComponent<HitFlash>();
        }

        // Set player's sprite as flash target.
        if (movement != null && movement.normalModel != null)
        {
            SpriteRenderer picture =
                movement.normalModel.GetComponentInChildren<SpriteRenderer>();

            flash.SetTarget(picture);
        }
    }

    // ------------------------------------------------------------------------
    // TAKE DAMAGE
    // ------------------------------------------------------------------------

    // Called by enemies, arrows, spikes and the boss. Default damage = 1 heart.
    public void TakeDamage(int amount = 1)
    {
        // Already dead.
        if (IsDead)
            return;

        // DASH IMMUNITY:
        // The player cannot take damage while dashing.
        if (movement != null && movement.IsDashing)
            return;

        // Normal invincibility after taking damage.
        if (Time.time < lastHitTime + invincibleTime)
            return;

        lastHitTime = Time.time;

        // Remove health.
        // Mathf.Max keeps health from going below zero.
        health = Mathf.Max(0, health - amount);

        UpdateHearts();

        // Play damage effect.
        if (flash != null)
            flash.Flash();

        // Check for death.
        if (health <= 0)
        {
            Die();
        }
    }

    // ------------------------------------------------------------------------
    // HEAL
    // ------------------------------------------------------------------------

    // Returns false if nothing was healed (dead or already full).
    public bool Heal(int amount = 1)
    {
        // Maximum = number of hearts (5 if none are assigned).
        int maxHealth = hearts.Length > 0 ? hearts.Length : 5;

        if (IsDead || health >= maxHealth)
            return false;

        // Mathf.Min keeps health from going above the maximum.
        health = Mathf.Min(maxHealth, health + amount);
        UpdateHearts();
        return true;
    }

    // Show heart number i only if i is smaller than the current health.
    void UpdateHearts()
    {
        for (int i = 0; i < hearts.Length; i++)
        {
            if (hearts[i] != null)
            {
                hearts[i].SetActive(i < health);
            }
        }
    }

    // ------------------------------------------------------------------------
    // DEATH
    // ------------------------------------------------------------------------

    // Everything that happens once when health reaches zero.
    void Die()
    {
        // Stop player movement.
        if (movement != null)
        {
            movement.Die();
        }

        // Stop all sword attacks.
        foreach (SwordAttack sword in GetComponentsInChildren<SwordAttack>())
        {
            sword.enabled = false;
        }

        // SampleScene only: dying while the boss is awake means you fall through the floor into Level1 (cutscene).
        // Anywhere else: show the death screen as before.
        // Look for the first-area boss and whether it is fighting.
        Bosscript boss = FindAnyObjectByType<Bosscript>();
        bool bossFall = boss != null && boss.IsAwake &&
            gameObject.scene.name == "SampleScene";

        if (bossFall)
        {
            BossDeathFall.Play(GetCaveFallSound(), caveFallVolume);
            Debug.Log("Player died in the boss room.");
            return;
        }

        if (deathScreen != null)
        {
            GameFlow.ShowDeathScreen(deathScreen);   // adds the Restart button
        }

        PlayEndGameSound();

        Debug.Log("Player died.");
    }

    // Returns the falling sound for the boss-room cutscene.
    AudioClip GetCaveFallSound()
    {
// Code between #if UNITY_EDITOR and #endif exists only inside the Unity Editor,
// not in the built game. So the slot must be assigned for the built game.
#if UNITY_EDITOR
        // Editor convenience: fill an empty slot from the Audio folder.
        if (caveFallSound == null)
        {
            caveFallSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/Audio/CAVEFALLING.wav");
        }
#endif
        return caveFallSound;
    }

    void PlayEndGameSound()
    {
#if UNITY_EDITOR
        // Editor convenience: fill an empty slot from the Audio folder.
        if (endGameSound == null)
        {
            endGameSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(
                "Assets/Audio/endgamemusic.wav");
        }
#endif

        if (endGameSound == null)
        {
            Debug.LogWarning("PlayerHealth: no endGameSound assigned.", this);
            return;
        }

        // Separate object, so the sound keeps playing even if the player is removed.
        // Make a temporary object with a speaker, play the sound, remove it afterwards.
        GameObject go = new GameObject("EndGameSound");
        AudioSource src = go.AddComponent<AudioSource>();
        src.clip = endGameSound;
        src.volume = endGameVolume;
        src.spatialBlend = 0f;   // plain 2D sound
        src.Play();

        Destroy(go, endGameSound.length + 0.5f);
    }
}
