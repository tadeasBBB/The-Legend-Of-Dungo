using UnityEngine;

// ============================================================================
// Arrow
// A projectile fired by the Bowman (Bowman.cs). Flies in a straight line.
//  - Hits the player  -> the player loses hearts and the arrow disappears.
//  - Player is dashing -> the arrow flies right through (dash = immunity).
//  - Hits a wall (any solid collider) -> the arrow disappears.
//  - Enemies, the boss and triggers are ignored.
// No Rigidbody or collider is needed on the prefab: the arrow checks for hits
// itself along the path it flies every frame.
// ============================================================================
public class Arrow : MonoBehaviour
{
    [Header("Flight")]
    // speed = world units per second. lifetime = seconds before an arrow that hit
    // nothing is removed.
    public float speed = 12f;
    public float lifetime = 4f;

    [Header("Damage")]
    // Hearts taken from the player, and how "thick" the arrow is when checking hits.
    public int damage = 1;
    public float hitRadius = 0.15f;

    [Header("Picture")]
    // Which way your arrow picture points when the rotation is 0.
    // -90 = the picture points UP (like the current Arrow prefab).
    // 0 = points right, 90 = points down... change it if the arrow looks sideways.
    public float spriteAngleOffset = -90f;

    // Flight direction (length 1), who fired it, and how long it has been flying.
    private Vector2 direction = Vector2.right;
    private Transform owner;
    private float age;

    // Called by Bowman right after Instantiate.
    public void Launch(Vector2 dir, Transform ownerTransform)
    {
        // normalized = same direction but length 1, so speed alone decides how fast it goes.
        direction = dir.normalized;
        owner = ownerTransform;

        // Atan2 turns a direction into an angle in radians; Rad2Deg converts to degrees.
        // Then the picture is rotated to point where it flies.
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle + spriteAngleOffset);
    }

    void Update()
    {
        // Count the age and remove the arrow when it is too old.
        age += Time.deltaTime;
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        // How far the arrow moves this frame.
        float step = speed * Time.deltaTime;
        Vector2 position = transform.position;

        // Sweep a circle along that path and collect everything it would touch. This way a
        // fast arrow cannot jump through a thin wall between two frames.
        RaycastHit2D[] hits = Physics2D.CircleCastAll(position, hitRadius, direction, step);

        // Check each thing that was touched. "continue" skips to the next one.
        foreach (RaycastHit2D hit in hits)
        {
            Collider2D other = hit.collider;
            if (other == null) continue;

            // Never hit the shooter.
            if (owner != null && other.transform.IsChildOf(owner)) continue;

            // The player.
            // Does the collider belong to the player (it or a parent has PlayerHealth)?
            PlayerHealth health = other.GetComponentInParent<PlayerHealth>();
            if (health != null)
            {
                PlayerMovement movement = health.GetComponent<PlayerMovement>();

                // Dashing: the arrow passes through.
                if (movement != null && movement.IsDashing) continue;

                health.TakeDamage(damage);
                Destroy(gameObject);
                return;
            }

            // Other enemies and the boss don't stop it.
            if (other.GetComponentInParent<Enemy>() != null) continue;
            if (other.GetComponentInParent<BossHealth>() != null) continue;

            // Triggers (spikes, sword hitbox, zones) don't stop it.
            if (other.isTrigger) continue;

            // Anything solid: a wall.
            Destroy(gameObject);
            return;
        }

        // Nothing stopped the arrow: actually move it.
        transform.position += (Vector3)(direction * step);
    }
}
