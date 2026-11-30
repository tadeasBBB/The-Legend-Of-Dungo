// UnityEngine = all Unity types (MonoBehaviour, Collider2D, ...).
using UnityEngine;

// ============================================================================
// SwordHitbox
// Goes on the Sword object (the one with the trigger collider).
// When the sword's collider touches something, this script checks what it is:
//   - an enemy  -> the enemy loses a heart, and the hit sparks + hit sound play
//   - anything else solid (a wall, ...) -> the parry sound plays
//
// SwordAttack turns the collider on only while swinging, so the sword can only
// hurt enemies during an attack, not when you just walk into them.
// ============================================================================
public class SwordHitbox : MonoBehaviour
{
    [Header("Damage")]
    // Hearts taken from an enemy per hit.
    public int damage = 1;

    // How hard enemies are pushed away (skill tree). 0 = not at all.
    [HideInInspector] public float pushSpeed;

    // OnTriggerEnter2D is called by Unity automatically when another 2D collider
    // starts touching this object's collider, but only if:
    //   - this collider has "Is Trigger" ticked (a trigger detects overlaps but
    //     doesn't physically push things away), and
    //   - at least one of the two objects has a Rigidbody2D.
    // "other" is the collider we just touched (e.g. the enemy's CapsuleCollider2D).
    void OnTriggerEnter2D(Collider2D other)
    {
        // Look for an Enemy script on the object we touched, or on one of its parents.
        // (GetComponentInParent also checks the object itself first. Checking parents too
        // means it still works if the collider sits on a child object of the enemy.)
        // If nothing is found, "enemy" will be null.
        Enemy enemy = other.GetComponentInParent<Enemy>();

        // Did we hit an enemy? If not, the else-part below handles walls and other things.
        if (enemy != null)
        {
            // Call the enemy's TakeDamage method (see Enemy.cs).
            // That removes one heart and kills the enemy when no hearts are left.
            enemy.TakeDamage(damage);
            if (pushSpeed > 0f) enemy.Push(pushSpeed);

            // Play the hit particles where the sword touched the enemy.
            // SwordSlashEffect sits on the Sword Pivot (our parent), so we search upwards.
            SwordSlashEffect effects = GetComponentInParent<SwordSlashEffect>();
            if (effects != null)
            {
                // ClosestPoint = the spot on the enemy's collider nearest to the sword.
                // The sparks fly away from the Sword Pivot (= the player's centre).
                effects.PlayHit(
                    other.ClosestPoint(transform.position),
                    effects.transform.position
                );
            }
        }
        else if (other.GetComponentInParent<BossHealth>() != null)
        {
            // The boss has its own health (in percent) instead of hearts.
            BossHealth boss = other.GetComponentInParent<BossHealth>();

            // TakeSwordHit is false when this swing already hit the boss
            // (the sword touches several colliders), so we don't spam the sparks.
            if (boss.TakeSwordHit())
            {
                SwordSlashEffect effects = GetComponentInParent<SwordSlashEffect>();
                if (effects != null)
                {
                    effects.PlayHit(
                        other.ClosestPoint(transform.position),
                        effects.transform.position
                    );
                }
            }
        }
        else if (other.GetComponentInParent<DummyHitReaction>() != null)
        {
            // Training dummy: it only shakes (no hit particles).
            other.GetComponentInParent<DummyHitReaction>().ReactToHit();
        }
        else
        {
            // We touched something that is NOT an enemy (a wall, a crate, ...).

            // Ignore other triggers (pickups, invisible zones): they aren't solid objects.
            if (other.isTrigger)
            {
                return;
            }

            SwordSlashEffect effects = GetComponentInParent<SwordSlashEffect>();
            if (effects == null)
            {
                return;
            }

            // Ignore the player's own colliders. The sword is attached to the player,
            // so it would otherwise "hit" the player's body every swing.
            // The Sword Pivot's parent is the Player object (fallback: the pivot itself).
            Transform player = effects.transform.parent != null
                ? effects.transform.parent
                : effects.transform;
            // IsChildOf is true if "other" is the player itself or anything inside it.
            if (other.transform.IsChildOf(player))
            {
                return;
            }

            // Everything else gets the parry sound.
            effects.PlayParry();
        }
    }
}
