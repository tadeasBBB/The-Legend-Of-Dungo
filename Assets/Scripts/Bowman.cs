using System.Collections;
using UnityEngine;

// ============================================================================
// Bowman
// Goes on the same object as Enemy (Enemy_Bowmen prefab). The Enemy script does
// the walking, seeing the player, health and backing away (Retreat Distance).
// This script adds the shooting:
//   - when the bowman is aggressive, sees the player and is in range, he winds up
//     (the aim follows you), locks his aim shortly before the release, and fires.
//   - then he waits for the cooldown before the next arrow.
// ============================================================================
[RequireComponent(typeof(Enemy))]
public class Bowman : MonoBehaviour
{
    [Header("Arrow")]
    public Arrow arrowPrefab;
    public float spawnDistance = 0.8f;   // how far in front of him the arrow appears

    [Header("Shooting")]
    public float shootRange = 12f;
    public float windUpTime = 0.7f;      // time from "starts aiming" to release
    public float aimLockTime = 0.25f;    // the aim is locked this long before release (dodge sideways!)
    public float cooldown = 2.2f;

    [Header("Sound")]
    public AudioClip drawSound;          // string creaks while he aims
    public AudioClip shootSound;         // twang
    [Range(0f, 1f)] public float soundVolume = 0.7f;

    // The speaker for the bow sounds, the Enemy script on the same object, the player's
    // position and the player's health.
    private AudioSource audioSource;
    private Enemy enemy;
    private Transform player;
    private PlayerHealth playerHealth;

    // shooting = a shot is being aimed right now. nextShotTime = earliest next shot.
    private bool shooting;
    private float nextShotTime;

    void Start()
    {
        // Fetch the Enemy script and look for the player.
        enemy = GetComponent<Enemy>();
        FindPlayer();

        // Add an AudioSource from code, so the prefab does not need one.
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;

        // Don't fire the very first arrow the moment he spots you.
        nextShotTime = Time.time + 0.5f;

        if (arrowPrefab == null)
            Debug.LogWarning("Bowman: no arrowPrefab assigned.", this);
    }

    // Finds the player by the tag "Player" and remembers the parts we need.
    void FindPlayer()
    {
        GameObject p = GameObject.FindWithTag("Player");
        if (p == null) return;
        player = p.transform;
        playerHealth = p.GetComponent<PlayerHealth>();
    }

    void Update()
    {
        // Every frame: go through the reasons NOT to shoot, one by one.
        if (arrowPrefab == null) return;

        // The player may not exist yet; try again.
        if (player == null)
        {
            FindPlayer();
            if (player == null) return;
        }

        if (shooting) return;
        if (Time.time < nextShotTime) return;
        if (playerHealth != null && playerHealth.IsDead) return;
        if (enemy.currentState != Enemy.AIState.Aggressive) return;

        if (!CanSeePlayer(out float distance)) return;
        if (distance > shootRange) return;

        // Everything is fine: start aiming. A coroutine can wait across several frames.
        StartCoroutine(Shoot());
    }

    bool CanSeePlayer(out float distance)
    {
        // The arrow from the bowman to the player; its length is the distance.
        Vector2 toPlayer = (Vector2)player.position - (Vector2)transform.position;
        distance = toPlayer.magnitude;

        if (distance <= 0.01f) return true;

        // Walls (the same layer the Enemy uses for its sight) block the shot.
        RaycastHit2D hit = Physics2D.Raycast(
            transform.position, toPlayer.normalized, distance, enemy.visionBlockingLayer);

        // The ray hit no wall, so the player is visible.
        return hit.collider == null;
    }

    IEnumerator Shoot()
    {
        // Blocks Update from starting a second shot meanwhile.
        shooting = true;

        // First aim direction: straight at the player.
        Vector2 aim = ((Vector2)player.position - (Vector2)transform.position).normalized;
        float timer = 0f;

        // Quieter the farther away he is, so a room full of bowmen isn't deafening.
        float distance = Vector2.Distance(transform.position, player.position);
        audioSource.volume = soundVolume * Mathf.Lerp(1f, 0.25f, distance / shootRange);
        if (drawSound != null) audioSource.PlayOneShot(drawSound);

        // The wind-up: one loop round per frame until windUpTime has passed.
        while (timer < windUpTime)
        {
            // Cancel if the player is gone or dead. "yield break" ends the coroutine.
            if (player == null || (playerHealth != null && playerHealth.IsDead))
            {
                audioSource.Stop();
                shooting = false;
                yield break;
            }

            timer += Time.deltaTime;

            // The aim follows the player until shortly before the release.
            if (windUpTime - timer > aimLockTime)
            {
                Vector2 toPlayer = (Vector2)player.position - (Vector2)transform.position;
                if (toPlayer.sqrMagnitude > 0.0001f)
                    aim = toPlayer.normalized;
            }

            // Wait for the next frame.
            yield return null;
        }

        // Stop the creak, play the twang once and fire.
        audioSource.Stop();
        if (shootSound != null) audioSource.PlayOneShot(shootSound);
        Fire(aim);

        // Start the cooldown.
        nextShotTime = Time.time + cooldown;
        shooting = false;
    }

    // Creates the arrow in front of the bowman.
    void Fire(Vector2 direction)
    {
        Vector3 position = transform.position + (Vector3)(direction * spawnDistance);
        position.z = transform.position.z;

        // Copy the arrow prefab and give it its direction and owner.
        Arrow arrow = Instantiate(arrowPrefab, position, Quaternion.identity);
        arrow.Launch(direction, transform);
    }

    // Only used in the Unity Editor: draws an orange circle showing the shooting range
    // when the bowman is selected.
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, shootRange);
    }
}
