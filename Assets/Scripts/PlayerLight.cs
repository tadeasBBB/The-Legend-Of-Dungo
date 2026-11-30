using UnityEngine;
// Needed for Light2D, the 2D light of the Universal Render Pipeline.
using UnityEngine.Rendering.Universal;

// ============================================================================
// PlayerLight
// Press L to switch a light around the player on and off.
// PlayerMovement adds this automatically; the Light2D is built from code.
// Needs the URP 2D Renderer (this project has it).
// ============================================================================
public class PlayerLight : MonoBehaviour
{
    [Header("Input")]
    // The key that switches the light.
    public KeyCode toggleKey = KeyCode.L;

    [Header("Light")]
    public Color color = new Color(1f, 0.9f, 0.7f, 1f);   // warm torch colour
    public float intensity = 1.5f;
    public float innerRadius = 1.5f;     // fully lit area
    public float outerRadius = 8f;       // light fades out to here
    public bool startOn = false;

    [Header("Shadows")]
    public bool wallsBlockLight = true;                 // walls (Shadow Caster 2D) stop the light
    [Range(0f, 1f)] public float shadowStrength = 1f;   // 1 = fully dark behind walls

    [Header("Smoothing")]
    public float fadeSpeed = 6f;         // how fast it fades in / out

    [Header("Flicker (like a torch)")]
    public float flickerAmount = 0.08f;  // 0 = steady
    public float flickerSpeed = 8f;

    // The light component created in Awake.
    private Light2D torch;
    // Whether the player wants the light on.
    private bool isOn;
    private float level;                 // 0 = off, 1 = fully on

    // Awake runs when the component is created: build the light object here.
    void Awake()
    {
        // A new empty child object of the player, so the light follows the player.
        GameObject go = new GameObject("PlayerLight");
        go.transform.SetParent(transform, false);
        // Sit slightly in front of the sprites so it lights them.
        go.transform.localPosition = Vector3.zero;

        // A point light shines in all directions from one spot.
        torch = go.AddComponent<Light2D>();
        torch.lightType = Light2D.LightType.Point;
        torch.color = color;
        torch.pointLightInnerRadius = innerRadius;
        torch.pointLightOuterRadius = outerRadius;
        // How sharply the light fades between inner and outer radius. Intensity starts at 0
        // (dark) and Update raises it.
        torch.falloffIntensity = 0.6f;
        torch.intensity = 0f;
        ApplyShadows();

        // Set the starting state without a fade.
        isOn = startOn;
        level = isOn ? 1f : 0f;
    }

    void Update()
    {
        // GetKeyDown is true only in the one frame the key goes down.
        if (Input.GetKeyDown(toggleKey))
            isOn = !isOn;

        // Move "level" smoothly toward 1 (on) or 0 (off).
        level = Mathf.MoveTowards(level, isOn ? 1f : 0f, fadeSpeed * Time.deltaTime);

        // Perlin noise is smooth randomness between 0 and 1. Shifting it to -1..1 and
        // multiplying by flickerAmount makes the brightness wobble like a flame.
        float flicker = 1f + (Mathf.PerlinNoise(Time.time * flickerSpeed, 0.5f) - 0.5f) * 2f * flickerAmount;

        // Switch the component off completely when fully faded, to save work.
        torch.enabled = level > 0f;
        torch.intensity = intensity * level * flicker;
        // These are set every frame so changes in the Inspector show up while playing.
        torch.color = color;
        torch.pointLightInnerRadius = innerRadius;
        torch.pointLightOuterRadius = outerRadius;
        ApplyShadows();

        // The player rotates to face the mouse; keep the light itself upright.
        torch.transform.rotation = Quaternion.identity;
    }

    // Copies the shadow settings onto the light.
    void ApplyShadows()
    {
        torch.shadowsEnabled = wallsBlockLight;
        torch.shadowIntensity = shadowStrength;
    }
}
