
using System.Collections;
using UnityEngine;

// ============================================================================
// DummyHitReaction
// Goes on the root of the wooden training dummy.
// Makes the dummy shake whenever the sword hits it.
// The dummy does not lose health or get destroyed.
// ============================================================================

public class DummyHitReaction : MonoBehaviour
{
    [Header("Shake Settings")]
    // How long, how far and how fast the dummy shakes.
    public float shakeDuration = 0.2f;
    public float shakeStrength = 0.08f;
    public float shakeFrequency = 35f;

    [Header("Visual")]
    // Assign the child containing the dummy's SpriteRenderer.
    public Transform visual;

    [Header("Dash")]
    // How close the dashing player has to get to count as a dash hit.
    public float dashContactDistance = 0.15f;

    // Where the picture normally is, the running shake, and the data for dash hits.
    private Vector3 originalLocalPosition;
    private Coroutine shakeCoroutine;

    private Collider2D myCollider;
    private PlayerMovement playerMovement;
    private Collider2D playerCollider;
    private bool dashHitApplied;

    // ------------------------------------------------------------------------
    // START
    // ------------------------------------------------------------------------

    // Prepare when created.
    void Awake()
    {
        // Use the assigned visual object.
        // If nothing is assigned, use this GameObject instead.
        if (visual == null)
        {
            visual = transform;
        }

        // Remember the original position so we can return to it.
        originalLocalPosition = visual.localPosition;

        myCollider = GetComponentInChildren<Collider2D>();
    }

    // ------------------------------------------------------------------------
    // DASH HIT (one shake per dash, like the enemies)
    // ------------------------------------------------------------------------

    // Runs every physics step: checks whether a dashing player touches the dummy.
    void FixedUpdate()
    {
        if (playerMovement == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null)
            {
                playerMovement = p.GetComponent<PlayerMovement>();
                playerCollider = p.GetComponent<Collider2D>();
            }
            if (playerMovement == null) return;
        }

        if (!playerMovement.IsDashing)
        {
            dashHitApplied = false;
            return;
        }

        if (dashHitApplied || myCollider == null || playerCollider == null) return;

        // Distance between the two colliders' edges.
        if (myCollider.Distance(playerCollider).distance <= dashContactDistance)
        {
            dashHitApplied = true;
            ReactToHit();
        }
    }

    // ------------------------------------------------------------------------
    // HIT REACTION
    // ------------------------------------------------------------------------

    // Called by the sword, the fireball and the dash.
    public void ReactToHit()
    {
        // Stop an existing shake if the dummy gets hit again.
        if (shakeCoroutine != null)
        {
            StopCoroutine(shakeCoroutine);
        }

        // Always start the new shake from the original position.
        visual.localPosition = originalLocalPosition;

        // Start shaking.
        // StartCoroutine returns a handle, kept so the shake can be stopped.
        shakeCoroutine = StartCoroutine(Shake());
    }

    // ------------------------------------------------------------------------
    // SHAKE EFFECT
    // ------------------------------------------------------------------------

    IEnumerator Shake()
    {
        float timer = 0f;

        while (timer < shakeDuration)
        {
            timer += Time.deltaTime;

            // Shake gets weaker as time passes.
            float strength = 1f - (timer / shakeDuration);

            // Calculate horizontal shaking movement.
            // A sine wave moves left and right; "strength" makes it die down.
            float offsetX = Mathf.Sin(timer * shakeFrequency)
                            * shakeStrength
                            * strength;

            // Apply the shaking to the visual only.
            visual.localPosition = originalLocalPosition
                                 + new Vector3(offsetX, 0f, 0f);

            yield return null;
        }

        // Return to the exact original position.
        visual.localPosition = originalLocalPosition;

        shakeCoroutine = null;
    }

    // ------------------------------------------------------------------------
    // VALIDATE SETTINGS
    // ------------------------------------------------------------------------

    // Editor only: keeps the settings sensible.
    void OnValidate()
    {
        shakeDuration = Mathf.Max(0.01f, shakeDuration);
        shakeStrength = Mathf.Max(0f, shakeStrength);
        shakeFrequency = Mathf.Max(0f, shakeFrequency);
    }
}
