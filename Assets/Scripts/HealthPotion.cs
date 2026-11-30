using UnityEngine;

// ============================================================================
// HealthPotion
// Goes on the HealthPotion prefab (Assets/Resources). Enemies drop it when they
// die. Walk over it to heal. At full health it stays on the floor.
// Needs a Collider2D with "Is Trigger" on.
// ============================================================================
public class HealthPotion : MonoBehaviour
{
    // How many hearts one potion gives back. Can be changed in the Inspector.
    public int healAmount = 1;      // hearts

    // Becomes true once drunk, so one potion can never heal twice in the same frame
    // (Destroy only removes the object at the end of the frame).
    private bool used;

    // "Stay" too: if you stand on it at full health and then get hurt, you drink it.
    void OnTriggerEnter2D(Collider2D other) => TryDrink(other);
    void OnTriggerStay2D(Collider2D other) => TryDrink(other);

    // Shared by both trigger functions. "other" is the collider touching the potion.
    void TryDrink(Collider2D other)
    {
        // Only the player's body counts, not triggers like the sword hitbox.
        if (used || other.isTrigger) return;

        // Look for PlayerHealth on the touching object or on its parents.
        PlayerHealth health = other.GetComponentInParent<PlayerHealth>();
        // Heal returns false when nothing could be healed (already full health). Then, or
        // if it was not the player at all, leave the potion on the floor.
        if (health == null || !health.Heal(healAmount)) return;

        // It worked: mark it as used and remove it from the level.
        used = true;
        Destroy(gameObject);
    }
}
