using UnityEngine;

// ============================================================================
// HitFlash
// Flashes a sprite red when hit, then fades it back to its normal color.
// Enemy and PlayerHealth add this automatically and call Flash() when they take
// damage. A sprite's color multiplies its picture, so a red color tints it red.
// ============================================================================
// (Add this to any object with a sprite to make it flash.)
public class HitFlash : MonoBehaviour
{
    [Header("Look")]
    // The color the sprite turns when hit.
    public Color flashColor = new Color(1f, 0.15f, 0.15f, 1f);
    // The sprite stays fully flashed this long (in seconds)...
    public float holdTime = 0.06f;
    // ...and then fades back to normal over this long.
    public float fadeTime = 0.2f;

    // The sprite we are tinting.
    private SpriteRenderer sr;
    // The color it had before any flash, so we can return to it.
    private Color normalColor;
    // The time (in seconds) when the latest flash started. Very negative = no flash yet.
    private float flashStart = -999f;

    // Awake runs when the component is created.
    void Awake()
    {
        // First try a sprite on this very object.
        sr = GetComponent<SpriteRenderer>();

        // If there is none, look for a child object called "Model" (the enemy uses this).
        if (sr == null)
        {
            Transform model = transform.Find("Model");
            if (model != null) sr = model.GetComponent<SpriteRenderer>();
        }

        // Remember the normal color.
        if (sr != null) normalColor = sr.color;
    }

    // Lets another script choose which sprite to flash. The player uses this
    // because its sprite is on the "Normal Model" child object.
    public void SetTarget(SpriteRenderer target)
    {
        sr = target;
        if (sr != null) normalColor = sr.color;
    }

    // Changes the color the sprite returns to after a flash (hurt enemies).
    public void SetNormalColor(Color color)
    {
        normalColor = color;
    }

    // Starts a flash right now.
    public void Flash()
    {
        flashStart = Time.time;
    }

    // Update runs every frame and sets the sprite's color for this moment.
    void Update()
    {
        if (sr == null) return;

        // How long ago did the flash start?
        float t = Time.time - flashStart;

        if (t >= holdTime + fadeTime)
        {
            // The flash is over: normal color.
            sr.color = normalColor;
        }
        else if (t <= holdTime)
        {
            // Holding phase: full flash color.
            sr.color = flashColor;
        }
        else
        {
            // Fading phase: blend from the flash color back to normal.
            // (t - holdTime) / fadeTime goes from 0 to 1 during the fade.
            sr.color = Color.Lerp(flashColor, normalColor, (t - holdTime) / fadeTime);
        }
    }
}
