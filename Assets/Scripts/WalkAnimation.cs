using UnityEngine;

// ============================================================================
// WalkAnimation
// A walk animation made with code (no Animator or animation clips needed).
// While the object moves, its picture:
//   - waddles: rotates a little left and right, like steps, and
//   - pulses: grows and shrinks slightly with every step.
// When the object stands still, the picture eases back to normal.
//
// Player: PlayerMovement adds this script and it animates PlayerMovement.normalModel.
// Enemy:  Enemy adds this script and it animates the child object called "Model".
//         (The picture is on a child so the collider and hearts don't wobble too.)
// ============================================================================

// [RequireComponent] tells Unity this script needs a Rigidbody2D on the same object,
// because we read its speed.
[RequireComponent(typeof(Rigidbody2D))]
public class WalkAnimation : MonoBehaviour
{
    // --------------------------------------------------------------------
    // Settings you can change in the Inspector
    // --------------------------------------------------------------------

    [Header("Steps")]
    // How many steps per second at full speed.
    public float stepsPerSecond = 2.2f;

    [Header("Waddle")]
    // How far the picture rotates left and right, in degrees.
    public float swayAngle = 9f;

    [Header("Step Pulse")]
    // How much the picture grows and shrinks. 0.07 = 7% bigger at the peak of a step.
    public float pulseAmount = 0.07f;

    [Header("Blending")]
    // How fast the animation fades in when starting to walk and out when stopping.
    // Higher = snappier.
    public float blendSpeed = 12f;

    // --------------------------------------------------------------------
    // Internal values (not shown in the Inspector)
    // --------------------------------------------------------------------

    // The Rigidbody2D whose speed tells us whether we are walking.
    private Rigidbody2D rb;
    // Exactly one of these is found: the player script or the enemy script.
    private PlayerMovement movement;
    private Enemy enemy;
    // The top walking speed, so we know what "full speed" means (1 = full).
    private float topSpeed = 1f;
    // The picture object we animate.
    private Transform model;
    // The picture's normal size and rotation, so every frame is calculated from them
    // and the animation never "drifts".
    private Vector3 baseScale;
    private Quaternion baseRotation;
    // Where we are in the step cycle, in radians (a full step cycle = 2 * PI).
    private float phase;
    // How strongly the animation plays: 0 = standing still, 1 = full walk.
    private float amount;

    // Awake runs when the component is created, before Start.
    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        // On the player this finds PlayerMovement; on an enemy it finds Enemy.
        // The one that isn't there stays null.
        movement = GetComponent<PlayerMovement>();
        enemy = GetComponent<Enemy>();

        // Start each object at a random point in the step cycle, so a group of
        // enemies doesn't step in perfect sync. 6.28 is about 2 * PI.
        phase = Random.value * 6.28f;
    }

    // Start runs once, just before the first frame.
    void Start()
    {
        if (movement != null)
        {
            // Player: animate the normal model, and "full speed" is the player's speed.
            if (movement.normalModel != null) model = movement.normalModel.transform;
            topSpeed = movement.speed;
        }
        else if (enemy != null)
        {
            // Enemy: animate the "Model" child, and "full speed" is the enemy's speed.
            model = transform.Find("Model");
            topSpeed = enemy.speed;
        }

        // Remember the picture's normal size and rotation.
        if (model != null)
        {
            baseScale = model.localScale;
            baseRotation = model.localRotation;
        }
    }

    // Update runs every frame.
    void Update()
    {
        // No picture to animate: do nothing.
        if (model == null) return;

        // How fast are we moving compared to full speed? 0 = standing, 1 = full speed.
        // While the player dashes we don't animate walking.
        float speed01 = 0f;
        if (movement == null || !movement.IsDashing)
        {
            // Mathf.Clamp01 keeps the number between 0 and 1.
            speed01 = Mathf.Clamp01(rb.linearVelocity.magnitude / Mathf.Max(0.01f, topSpeed));
        }

        // Ease "amount" toward the current speed, so the animation fades in and out
        // instead of switching on and off.
        amount = Mathf.MoveTowards(amount, speed01, blendSpeed * Time.deltaTime);

        // Advance the step cycle. Faster movement = faster steps (but never fully stopped).
        phase += Time.deltaTime * stepsPerSecond * Mathf.Max(0.3f, speed01) * Mathf.PI * 2f;

        // The waddle: a sine wave swings between -1 and +1, times the max angle.
        float sway = Mathf.Sin(phase) * swayAngle * amount;
        // The pulse: the absolute value makes it grow once per STEP (twice per cycle).
        float pulse = 1f + Mathf.Abs(Mathf.Sin(phase)) * pulseAmount * amount;

        // Apply both on top of the picture's normal rotation and size.
        model.localRotation = baseRotation * Quaternion.Euler(0f, 0f, sway);
        model.localScale = baseScale * pulse;
    }

    // OnDisable runs when this script is turned off (for example when the player dies).
    // Put the picture back to normal so it doesn't freeze in a tilted pose.
    void OnDisable()
    {
        if (model != null)
        {
            model.localRotation = baseRotation;
            model.localScale = baseScale;
        }
    }
}
