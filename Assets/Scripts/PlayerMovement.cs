
using UnityEngine;

// Requires a Rigidbody2D on the Player.
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    // Top speed, how quickly it is reached and how quickly the player stops.
    [Header("Movement")]
    public float speed = 5f;
    public float acceleration = 60f;
    public float deceleration = 80f;

    [Header("Dash")]
    // Dash speed, how long a dash lasts and the wait between two dashes.
    public float dashSpeed = 15f;
    public float dashDuration = 0.2f;
    public float dashCooldown = 1.5f;

    // Original values, used by the skill tree.
    // [HideInInspector]: public for other scripts, but not shown in the Inspector.
    [HideInInspector] public float baseDashDuration;
    [HideInInspector] public float baseDashCooldown;
    [HideInInspector] public float dashPushMultiplier = 1f;
    // The dash key (can be changed in the Inspector).
    public KeyCode dashKey = KeyCode.LeftShift;

    [Header("Player Models")]
    // Two pictures: one for walking and one shown while dashing.
    public GameObject normalModel;
    public GameObject dashModel;

    [Header("Camera")]
    public Camera mainCamera;

    // Other scripts can read these values.
    public bool IsDashing => isDashing;
    public bool IsDead => isDead;
    public float DashCooldownRemaining => Mathf.Max(0f, cooldownTimer);
    public Vector2 FacingDirection => facingDirection;

    // Internal variables.
    // The physics body and the dash effects.
    private Rigidbody2D rb;
    private DashEffect dashEffect;

    // Keys pressed (direction), direction of the current dash, and where the player looks.
    private Vector2 inputDirection;
    private Vector2 dashDirection;
    private Vector2 facingDirection = Vector2.right;

    // Flags describing the current state, and two countdown timers.
    private bool isDashing;
    private bool dashRequested;
    private bool isDead;
    private bool controlsLocked;
    private float dashTimer;
    private float cooldownTimer;

    // Awake runs when the object is created: fetch and prepare components.
    void Awake()
    {
        // Get the Rigidbody2D.
        rb = GetComponent<Rigidbody2D>();

        // Top-down movement: no gravity.
        rb.gravityScale = 0f;

        baseDashDuration = dashDuration;
        baseDashCooldown = dashCooldown;

        // Get or add DashEffect.
        dashEffect = GetComponent<DashEffect>();

        if (dashEffect == null)
        {
            dashEffect = gameObject.AddComponent<DashEffect>();
        }

        // Add WalkAnimation if missing.
        if (GetComponent<WalkAnimation>() == null)
        {
            gameObject.AddComponent<WalkAnimation>();
        }

        // Add PlayerLight (press L for a light) if missing.
        if (GetComponent<PlayerLight>() == null)
        {
            gameObject.AddComponent<PlayerLight>();
        }

        // Find the main camera.
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }
    }

    void Start()
    {
        SetDashVisual(false);
    }

    // Update runs every frame: read the keyboard and mouse here.
    void Update()
    {
        // Do nothing if the player is dead or controls are locked.
        if (isDead || controlsLocked)
            return;

        // Read WASD movement.
        ReadInput();

        // Update the direction the player faces.
        UpdateFacing();

        // Reduce dash cooldown.
        if (cooldownTimer > 0f)
        {
            cooldownTimer -= Time.deltaTime;
        }

        // Request dash when pressing Shift.
        if (Input.GetKeyDown(dashKey) &&
            !isDashing && cooldownTimer <= 0f)
        {
            // Only remember the request; the dash starts in FixedUpdate, where physics is handled.
            dashRequested = true;
        }
    }

    // FixedUpdate runs at a fixed rate (the physics step): move the body here.
    void FixedUpdate()
    {
        // Completely stop movement during a cutscene.
        if (controlsLocked)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            return;
        }

        // Completely stop physics movement after death.
        if (isDead)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            return;
        }

        // Rotate player towards mouse.
        RotateTowardsFacing();

        // Start requested dash.
        if (dashRequested)
        {
            dashRequested = false;
            StartDash();
        }

        // While dashing, the speed is fixed and keys are ignored.
        if (isDashing)
        {
            // Dash movement.
            rb.linearVelocity = dashDirection * dashSpeed;

            dashTimer -= Time.fixedDeltaTime;

            if (dashTimer <= 0f)
            {
                EndDash();
            }
        }
        else
        {
            // Normal movement with acceleration and deceleration.
            // The speed we want: direction times top speed (zero if no key is pressed).
            Vector2 targetVelocity = inputDirection * speed;

            float rate = inputDirection.sqrMagnitude > 0.01f
                ? acceleration
                : deceleration;

            // Change the real speed gradually toward the wanted speed.
            rb.linearVelocity = Vector2.MoveTowards(
                rb.linearVelocity,
                targetVelocity,
                rate * Time.fixedDeltaTime
            );
        }
    }

    // --------------------------------------------------
    // DEATH
    // --------------------------------------------------

    // Called by PlayerHealth when the player dies.
    public void Die()
    {
        // Prevent death from being triggered multiple times.
        if (isDead)
            return;

        isDead = true;

        // Cancel all movement and dash input.
        inputDirection = Vector2.zero;
        dashDirection = Vector2.zero;
        dashRequested = false;
        isDashing = false;

        // Completely remove existing movement.
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;

        // Prevent physics forces from moving the player.
        rb.constraints = RigidbodyConstraints2D.FreezeAll;

        // Stop dash effects.
        dashEffect.StopDash();

        // Return to normal model.
        SetDashVisual(false);
    }

    // --------------------------------------------------
    // MOVEMENT INPUT
    // --------------------------------------------------

    // Turns the keys into a direction.
    void ReadInput()
    {
        // W = up, S = down, A = left, D = right.
        // GetAxisRaw gives -1, 0 or 1 for WASD or the arrow keys.
        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");

        // Movement is independent of mouse direction.
        Vector2 input = new Vector2(horizontal, vertical);

        // Prevent faster diagonal movement.
        inputDirection = Vector2.ClampMagnitude(input, 1f);
    }

    // --------------------------------------------------
    // MOUSE AIMING
    // --------------------------------------------------

    // The player always looks at the mouse.
    void UpdateFacing()
    {
        if (mainCamera == null)
            return;

        // Convert mouse position into world position.
        Vector2 mouseWorld =
            mainCamera.ScreenToWorldPoint(Input.mousePosition);

        // Calculate direction from player to mouse.
        Vector2 toMouse = mouseWorld - rb.position;

        // Keep previous direction if mouse is directly on player.
        if (toMouse.sqrMagnitude > 0.01f)
        {
            facingDirection = toMouse.normalized;
        }
    }

    // Turns the body toward the facing direction.
    void RotateTowardsFacing()
    {
        // Calculate angle towards mouse.
        float angle = Mathf.Atan2(
            facingDirection.y,
            facingDirection.x
        ) * Mathf.Rad2Deg;

        // Prevent physics from rotating the player.
        rb.angularVelocity = 0f;

        // Rotate player.
        rb.MoveRotation(angle);
    }

    // --------------------------------------------------
    // DASH
    // --------------------------------------------------

    // Begins a dash and starts the cooldown.
    void StartDash()
    {
        isDashing = true;

        dashTimer = dashDuration;
        cooldownTimer = dashCooldown;

        // Dash in movement direction.
        // If standing still, dash towards mouse.
        dashDirection = inputDirection.sqrMagnitude > 0.01f
            ? inputDirection.normalized
            : facingDirection;

        // Show dash model.
        SetDashVisual(true);

        // Play dash effects.
        dashEffect.PlayDash(dashDirection);
    }

    // Ends a dash and goes back to normal.
    void EndDash()
    {
        isDashing = false;

        // Keep some momentum after dash.
        rb.linearVelocity = dashDirection * speed;

        // Show normal model.
        SetDashVisual(false);

        // Stop dash effects.
        dashEffect.StopDash();
    }

    // --------------------------------------------------
    // PLAYER VISUALS
    // --------------------------------------------------

    // Switch between the two pictures.
    void SetDashVisual(bool dashing)
    {
        if (normalModel != null)
        {
            normalModel.SetActive(!dashing);
        }

        if (dashModel != null)
        {
            dashModel.SetActive(dashing);
        }
    }

    // --------------------------------------------------
    // VALIDATE SETTINGS
    // --------------------------------------------------

    // Unity calls this in the Editor when a value is changed in the Inspector; it
    // prevents impossible values such as negative speeds.
    void OnValidate()
    {
        speed = Mathf.Max(0f, speed);
        acceleration = Mathf.Max(0.01f, acceleration);
        deceleration = Mathf.Max(0.01f, deceleration);

        dashSpeed = Mathf.Max(0f, dashSpeed);
        dashDuration = Mathf.Max(0.01f, dashDuration);
        dashCooldown = Mathf.Max(0f, dashCooldown);
    }
}
