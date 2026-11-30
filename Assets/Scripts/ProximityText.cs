using TMPro;
using UnityEngine;

// ============================================================================
// ProximityText
// Put this on an empty GameObject where the text should be. When the player walks
// within "showRange" the text fades in; when the player walks away it fades out.
// The TextMeshPro text object is created from code, so there is nothing else to set up.
// ============================================================================
public class ProximityText : MonoBehaviour
{
    [Header("Text")]
    [TextArea(2, 6)]
    public string message = "Hello adventurer!";
    public float fontSize = 4f;
    public Color color = new Color(1f, 0.95f, 0.8f, 1f);
    public TextAlignmentOptions alignment = TextAlignmentOptions.Center;
    public bool bold = true;

    [Header("When to show")]
    public float showRange = 4f;       // text starts to appear this close
    public float hideRange = 5f;       // text disappears beyond this (stops flickering at the edge)
    public float fadeSpeed = 3f;       // higher = faster fade

    [Header("Look")]
    public int sortingOrder = 50;      // above floor (0), player (20+) and enemies (30)
    public bool outline = true;        // dark outline so it is readable on any floor
    public bool floatUpAndDown = true; // gentle bobbing while visible
    public float bobAmount = 0.1f;
    public float bobSpeed = 2f;

    // The text component, the player, current visibility (0..1), whether it should be
    // shown, and where the object started.
    private TextMeshPro text;
    private Transform player;
    private float alpha;
    private bool shown;
    private Vector3 startPos;

    // Awake prepares the text, completely transparent.
    void Awake()
    {
        startPos = transform.position;

        // Reuse a TextMeshPro on this object, or add one.
        text = GetComponent<TextMeshPro>();
        if (text == null) text = gameObject.AddComponent<TextMeshPro>();

        text.text = message;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        text.color = new Color(color.r, color.g, color.b, 0f);
        text.sortingOrder = sortingOrder;
        text.textWrappingMode = TextWrappingModes.NoWrap;

        if (outline)
        {
            text.outlineWidth = 0.2f;
            text.outlineColor = new Color32(0, 0, 0, 255);
        }
    }

    void Update()
    {
        // Find the player if not known yet.
        if (player == null)
        {
            PlayerMovement p = FindFirstObjectByType<PlayerMovement>();
            if (p != null) player = p.transform;
        }

        if (player != null)
        {
            // Two different distances (show and hide) stop the text from flickering when the
            // player stands right at the border.
            float d = Vector2.Distance(player.position, transform.position);
            if (!shown && d <= showRange) shown = true;
            else if (shown && d > hideRange) shown = false;
        }

        // Move the visibility smoothly toward 1 or 0.
        alpha = Mathf.MoveTowards(alpha, shown ? 1f : 0f, fadeSpeed * Time.deltaTime);
        text.enabled = alpha > 0f;

        // Apply it to the text's transparency.
        Color c = color;
        c.a = color.a * alpha;
        text.color = c;

        // Keep the text upright and readable even if the object is rotated.
        // Bob up and down using a sine wave.
        if (floatUpAndDown && alpha > 0f)
            transform.position = startPos + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobAmount);
    }

    // Editor only: circles showing both ranges when the object is selected.
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, showRange);
        Gizmos.color = new Color(0f, 1f, 1f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, hideRange);
    }
}
