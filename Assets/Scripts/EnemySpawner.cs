using System.Collections.Generic;
using UnityEngine;

// ============================================================================
// EnemySpawner
// Spawns enemy prefabs at random points around itself.
//  - Only spawns while the player is within activationRange (0 = always).
//  - Never has more than maxAlive enemies from this spawner at once.
//  - Optionally stops after totalToSpawn enemies (0 = endless).
// ============================================================================
public class EnemySpawner : MonoBehaviour
{
    [Header("What to spawn")]
    public GameObject enemyPrefab;

    [Header("Timing")]
    public float spawnInterval = 3f;     // seconds between spawns
    public float firstSpawnDelay = 1f;   // wait before the first spawn

    [Header("Limits")]
    public int maxAlive = 3;             // max enemies alive at the same time
    public int totalToSpawn = 0;         // 0 = unlimited

    [Header("Cleanup")]
    // After this many enemies have been spawned, the spawner object is deleted
    // (the enemies it already spawned stay). 0 = never delete the spawner.
    public int deleteAfterSpawning = 10;

    [Header("Area")]
    public float spawnRadius = 2f;       // enemies appear within this radius
    public float minDistanceToPlayer = 3f; // never spawn right on top of the player
    public float activationRange = 12f;  // only spawn when the player is this close (0 = always)
    public LayerMask blockedLayers;      // spawn points overlapping these layers (walls) are skipped

    // The enemies this spawner made that still exist, the player, the countdown to the
    // next spawn and how many were spawned in total.
    private readonly List<GameObject> alive = new List<GameObject>();
    private Transform player;
    private float timer;
    private int spawnedCount;

    void Start()
    {
        // The first spawn waits firstSpawnDelay seconds.
        timer = firstSpawnDelay;
        GameObject p = GameObject.FindWithTag("Player");
        if (p != null) player = p.transform;
        if (enemyPrefab == null) Debug.LogWarning("EnemySpawner: no enemyPrefab assigned.", this);
    }

    void Update()
    {
        // Stop when there is nothing to spawn or the total limit is reached.
        if (enemyPrefab == null) return;
        if (totalToSpawn > 0 && spawnedCount >= totalToSpawn) return;

        // Player may be spawned later or respawn.
        if (player == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null) player = p.transform;
        }

        // Do nothing while the player is too far away.
        if (activationRange > 0f && player != null &&
            Vector2.Distance(player.position, transform.position) > activationRange) return;

        // Count down; only continue when the timer reaches zero.
        timer -= Time.deltaTime;
        if (timer > 0f) return;

        // Remove destroyed (dead) enemies from the list, then respect the limit.
        alive.RemoveAll(e => e == null);
        if (alive.Count >= maxAlive) return;

        // "out Vector2 point" = the method gives the found position back.
        if (TryFindSpawnPoint(out Vector2 point))
        {
            // Keep the prefab's own depth (z). Passing only x/y would put the enemy at
            // z = 0, which differs from enemies placed by hand in the scene.
            Vector3 spawnPos = new Vector3(point.x, point.y, enemyPrefab.transform.position.z);
            GameObject e = Instantiate(enemyPrefab, spawnPos, Quaternion.identity);
            alive.Add(e);
            spawnedCount++;
            timer = spawnInterval;

            // Spawned enough enemies: delete this spawner. The enemies are not children
            // of the spawner, so they stay in the game.
            if (deleteAfterSpawning > 0 && spawnedCount >= deleteAfterSpawning)
                Destroy(gameObject);
        }
        else
        {
            timer = 0.25f; // try again soon
        }
    }

    // Try up to 10 random positions around the spawner.
    bool TryFindSpawnPoint(out Vector2 point)
    {
        for (int i = 0; i < 10; i++)
        {
            // A random point inside a circle of radius spawnRadius.
            point = (Vector2)transform.position + Random.insideUnitCircle * spawnRadius;
            // Reject points too close to the player or inside a wall.
            if (player != null && Vector2.Distance(point, player.position) < minDistanceToPlayer) continue;
            if (blockedLayers.value != 0 && Physics2D.OverlapCircle(point, 0.4f, blockedLayers) != null) continue;
            return true;
        }
        point = default;
        return false;
    }

    // Editor only: shows the spawn area (red) and activation range (yellow).
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, spawnRadius);
        if (activationRange > 0f)
        {
            Gizmos.color = new Color(1f, 1f, 0f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, activationRange);
        }
    }
}
