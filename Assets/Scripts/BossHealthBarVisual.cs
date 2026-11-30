
using UnityEngine;
using UnityEngine.UI;
using System.Collections;

// Shows the boss's health on a UI slider and changes its colour per phase.
public class BossHealthBarVisual : MonoBehaviour
{
    [Header("References")]
    // The health to show, the slider and the coloured part of the slider.
    public BossHealth bossHealth;
    public Slider healthSlider;
    public Image fillImage;

    [Header("Phase Colours")]
    // One colour for each of the three boss phases.
    public Color phase1Colour = new Color(0.2f, 0.85f, 0.3f);
    public Color phase2Colour = new Color(1f, 0.55f, 0.05f);
    public Color phase3Colour = new Color(0.9f, 0.1f, 0.1f);

    [Header("Effects")]
    // How fast colours blend, and how long the white flash lasts.
    public float colourTransitionSpeed = 4f;
    public float flashDuration = 0.25f;

    // The boss script holds the phase limits, so the bar always matches the boss.
    private Bosscript bossScript;

    // The phase shown now, and the colour we are blending toward.
    private int currentPhase = 1;
    private Color targetColour;

    // Find whatever was not assigned in the Inspector.
    void Awake()
    {
        // Automatically find the boss health component
        if (bossHealth == null)
            bossHealth = FindAnyObjectByType<BossHealth>();

        if (bossHealth != null)
            bossScript = bossHealth.GetComponent<Bosscript>();

        // Automatically find the Slider on this GameObject
        if (healthSlider == null)
            healthSlider = GetComponent<Slider>();

        // Automatically find the Fill Image through the Slider
        if (fillImage == null && healthSlider != null)
        {
            if (healthSlider.fillRect != null)
                fillImage = healthSlider.fillRect.GetComponent<Image>();
        }
    }

    // Check that everything exists and set the starting value.
    void Start()
    {
        if (bossHealth == null)
        {
            Debug.LogError("BossHealthBarVisual: BossHealth not found!");
            return;
        }

        if (healthSlider == null || fillImage == null)
        {
            Debug.LogError("BossHealthBarVisual: Slider or Fill Image not found!");
            return;
        }

        // HealthPercent is 0..1, the same range as the slider.
        healthSlider.value = bossHealth.HealthPercent;

        UpdatePhase();
        fillImage.color = targetColour;
    }

    void Update()
    {
        if (bossHealth == null || healthSlider == null || fillImage == null)
            return;

        healthSlider.value = bossHealth.HealthPercent;

        UpdatePhase();

        // Lerp moves part of the way to the target colour every frame: a smooth blend.
        fillImage.color = Color.Lerp(
            fillImage.color,
            targetColour,
            colourTransitionSpeed * Time.deltaTime
        );
    }

    // Works out which phase the boss is in from its health.
    void UpdatePhase()
    {
        float health = bossHealth.HealthPercent;

        int newPhase = 1;

        // Use the boss's own limits; 0.66 and 0.33 are fallbacks.
        float phase2At = bossScript != null ? bossScript.phase2At : 0.66f;
        float phase3At = bossScript != null ? bossScript.phase3At : 0.33f;

        if (health <= phase3At)
            newPhase = 3;
        else if (health <= phase2At)
            newPhase = 2;

        // A new phase: pick the new colour and flash white.
        if (newPhase != currentPhase)
        {
            currentPhase = newPhase;

            if (currentPhase == 1)
                targetColour = phase1Colour;
            else if (currentPhase == 2)
                targetColour = phase2Colour;
            else
                targetColour = phase3Colour;

            StopAllCoroutines();
            StartCoroutine(PhaseFlash());
        }
        else
        {
            targetColour = currentPhase == 1 ? phase1Colour :
                           currentPhase == 2 ? phase2Colour :
                           phase3Colour;
        }
    }

    // Coroutine: white, wait a moment, then the phase colour.
    IEnumerator PhaseFlash()
    {
        fillImage.color = Color.white;

        yield return new WaitForSeconds(flashDuration);

        fillImage.color = targetColour;
    }
}
