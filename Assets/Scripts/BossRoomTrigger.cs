
using UnityEngine;

// Sits on a trigger area covering the boss room. Shows the boss health bar only
// while the player is in the room and the boss is awake.
public class BossRoomTrigger : MonoBehaviour
{
    // The health bar object to show and hide (assigned in the Inspector).
    public GameObject bar;
    // The boss's health script (assigned in the Inspector).
    public BossHealth boss;

    // The boss's behaviour script, used to ask whether it is awake.
    private Bosscript bossScript;
    // True while the player stands inside the trigger area.
    private bool playerInside;

    void Start()
    {
        // Get the Bosscript from the same object as the health script.
        if (boss != null)
            bossScript = boss.GetComponent<Bosscript>();

        // Fallback: if that failed, search the whole scene for a boss.
        if (bossScript == null)
            bossScript = FindAnyObjectByType<Bosscript>();

        // The bar starts hidden.
        if (bar != null)
            bar.SetActive(false);
    }

    // Unity calls this when something enters the trigger area.
    void OnTriggerEnter2D(Collider2D other)
    {
        // Ignore everything that is not tagged "Player" (enemies, fireballs, ...).
        if (!other.CompareTag("Player"))
            return;

        playerInside = true;
    }

    // Unity calls this when something leaves the trigger area.
    void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        playerInside = false;

        if (bar != null)
            bar.SetActive(false);
    }

    void Update()
    {
        // Without a boss there is nothing to do. (A destroyed object also counts as null.)
        if (bossScript == null)
            return;

        // Show the bar only when the player is inside AND Bob is awake.
        if (bar != null)
            bar.SetActive(playerInside && bossScript.IsAwake);

        // Note: this can never be true, because the method already returned above when
        // bossScript is null. It is harmless leftover code.
        // Hide the bar if Bob has been defeated.
        if (bossScript == null && bar != null)
            bar.SetActive(false);
    }
}
