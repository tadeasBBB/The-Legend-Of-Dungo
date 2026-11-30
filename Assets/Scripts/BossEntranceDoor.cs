
// System.Collections contains IEnumerator, which we need for coroutines (see AnimateDoors).
using System.Collections;
// UnityEngine = all Unity types (MonoBehaviour, Vector3, Quaternion, Input, Time, ...).
using UnityEngine;

// ============================================================================
// Door
// Two wings swing open around their OUTER edges when the player presses the
// interact key close to the door.
//
// Works in two setups:
//  1) IN-PLACE: openLeftPrefab / openRightPrefab point at child objects of this door.
//  2) SPAWNED: openLeftPrefab / openRightPrefab are prefab assets.
// ============================================================================
// This is a variant of Door.cs for the first boss room: pressing E also plays a
// cutscene. The door swinging works the same way as in Door.cs.

public class BossEntranceDoor : MonoBehaviour
{
    [Header("Door wings")]
    // The two halves of the door.
    public GameObject openLeftPrefab;
    public GameObject openRightPrefab;

    [Header("Opening")]
    [Tooltip("How close the player must be to the door's EDGE.")]
    // How close to the door's edge the player must be.
    public float openReach = 1.5f;

    public KeyCode interactKey = KeyCode.E;
    public bool requireNoEnemies = false;

    [Header("Swing")]
    // Opening angle, hinge position and duration of the swing.
    public float swingAngle = 100f;
    [Tooltip("Moves each hinge inward from the wing's outer edge.")]
    public float hingeInset = 0f;
    public float swingDuration = 0.7f;

    [Header("Sound")]
    public AudioClip openSound;
    [Range(0f, 1f)] public float openVolume = 1f;

    [Header("Debug")]
    public bool debugLog = false;
    [Header("Boss Cutscene")]
    // What the cutscene uses: the boss, his health bar and the camera.
    public Bosscript boss;
    public GameObject bossHealthBar;
    public CameraFollow cameraFollow;

    [Header("Player Teleport")]
    // Where the player is put, measured from the door.
    public Vector2 insideOffset = new Vector2(0f, 3f);

    [Header("Camera Timing")]
    public float cameraMoveWait = 1.5f;

    // So the cutscene can run only once.
    private bool sequenceStarted;
    private bool sequenceCompleted;
    private PlayerMovement playerMovement;
    private Rigidbody2D playerRb;
    // Other scripts can read the door's current state.
    public bool IsOpen => isOpen;
    public bool IsAnimating => isAnimating;

    // Allows another script, such as the boss cutscene, to disable
    // normal player interaction without disabling the Door component.
    private bool interactionEnabled = true;

    // Note: interactionEnabled is stored, but nothing in this script reads it.
    public void SetInteractionEnabled(bool enabled)
    {
        interactionEnabled = enabled;
    }

    // --------------------------------------------------------------------
    // INTERNAL VARIABLES
    // --------------------------------------------------------------------

    // Size the old closed door was made at (only used when wings are spawned).
    const float ClosedScaleValue = 9.4348f;

    // State of the door, as in Door.cs.
    private bool isOpen;
    private bool isAnimating;
    private bool inPlace;
    private float openSide = 1f;

    private PlayerMovement player;

    // The two wings, their closed poses, hinges, and the closed door's size.
    private GameObject leftDoor;
    private GameObject rightDoor;

    private Vector3 leftStart;
    private Vector3 rightStart;
    private Quaternion leftStartRotation;
    private Quaternion rightStartRotation;

    private Vector3 leftHinge;
    private Vector3 rightHinge;
    private Vector3 doorAxis;

    private Bounds closedLocalBounds;
    private bool hasClosedBounds;

    private SpriteRenderer[] closedSprites;
    private Collider2D[] closedColliders;

    // Remember the door's pictures and colliders and measure its size.
    void Awake()
    {
        closedSprites = GetComponentsInChildren<SpriteRenderer>();
        closedColliders = GetComponentsInChildren<Collider2D>();

        BuildClosedBounds();
    }

    // --------------------------------------------------------------------
    // DOOR SIZE AND DISTANCE
    // --------------------------------------------------------------------

    // Builds one box around all door sprites, in the door's local coordinates.
    void BuildClosedBounds()
    {
        hasClosedBounds = false;

        foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>())
        {
            if (sr.sprite == null) continue;

            Bounds sb = sr.sprite.bounds;

            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iy = -1; iy <= 1; iy += 2)
                {
                    Vector3 corner = sb.center + new Vector3(
                        ix * sb.extents.x, iy * sb.extents.y, 0f);

                    Vector3 local = transform.InverseTransformPoint(
                        sr.transform.TransformPoint(corner));

                    if (!hasClosedBounds)
                    {
                        closedLocalBounds = new Bounds(local, Vector3.zero);
                        hasClosedBounds = true;
                    }
                    else
                    {
                        closedLocalBounds.Encapsulate(local);
                    }
                }
            }
        }
    }

    // Distance from a point to the nearest edge of that box.
    float DistanceToDoor(Vector3 worldPoint)
    {
        if (!hasClosedBounds)
            return Vector2.Distance(worldPoint, transform.position);

        Vector3 local = transform.InverseTransformPoint(worldPoint);
        local.z = closedLocalBounds.center.z;

        Vector3 closest = closedLocalBounds.ClosestPoint(local);
        Vector3 closestWorld = transform.TransformPoint(closest);

        return Vector2.Distance(worldPoint, closestWorld);
    }

    // --------------------------------------------------------------------
    // INPUT
    // --------------------------------------------------------------------

    // Waits for the player to press E nearby, then starts the cutscene.
    void Update()
    {
        if (sequenceStarted || sequenceCompleted)
            return;

        if (isAnimating)
            return;

        if (player == null)
        {
            player = FindAnyObjectByType<PlayerMovement>();
            if (player == null) return;
        }

        float dist = DistanceToDoor(player.transform.position);

        if (debugLog && Input.GetKeyDown(interactKey))
            Debug.Log($"Boss door distance: {dist:F2}", this);

        if (dist > openReach)
            return;

        if (!Input.GetKeyDown(interactKey))
            return;

        StartCoroutine(BossEntranceSequence());
    }
    // The cutscene, step by step. "yield" pauses until the next frame or for a time.
    IEnumerator BossEntranceSequence()
    {
        sequenceStarted = true;

        // Kill all enemies before opening the boss door.
        KillAllEnemies();

        // Find the player components.
        playerMovement = player.GetComponent<PlayerMovement>();
        playerRb = player.GetComponent<Rigidbody2D>();

        // Find missing references automatically.
        if (boss == null)
            boss = FindAnyObjectByType<Bosscript>();

        if (cameraFollow == null && Camera.main != null)
            cameraFollow = Camera.main.GetComponent<CameraFollow>();

        if (playerMovement != null)
            playerMovement.enabled = false;

        if (playerRb != null)
        {
            playerRb.linearVelocity = Vector2.zero;
            playerRb.angularVelocity = 0f;
        }

        // 1. OPEN THE BOSS DOOR.
        Open();

        if (!isOpen || !isAnimating)
        {
            Debug.LogError(
                "BossEntranceDoor: Could not open. Check both door wing references!"
            );

            RestorePlayer();
            sequenceStarted = false;
            yield break;
        }

        // Wait until the door has completely opened.
        while (isAnimating)
            yield return null;

        // 2. MOVE CAMERA TO BOB.
        if (cameraFollow != null && boss != null)
        {
            cameraFollow.FocusOn(boss.transform);
            yield return new WaitForSeconds(cameraMoveWait);
        }
        else
        {
            Debug.LogError(
                "BossEntranceDoor: Missing CameraFollow or Boss reference!"
            );
        }

        // 3. TELEPORT PLAYER JUST ABOVE THE BOSS DOOR.
        Vector2 destination = new Vector2(
            transform.position.x + insideOffset.x,
            transform.position.y + insideOffset.y
        );

        if (playerRb != null)
        {
            playerRb.position = destination;
            playerRb.linearVelocity = Vector2.zero;
            playerRb.angularVelocity = 0f;
        }
        else
        {
            player.transform.position = new Vector3(
                destination.x,
                destination.y,
                player.transform.position.z
            );
        }

        // 4. CLOSE THE DOOR BEHIND THE PLAYER.
        Close();

        while (isAnimating)
            yield return null;

        // 5. RETURN CAMERA TO PLAYER.
        if (cameraFollow != null)
        {
            cameraFollow.ReturnToPlayer();
            yield return new WaitForSeconds(cameraMoveWait);
        }

        // 6. WAKE BOB.
        if (boss != null)
            boss.Wake();

        if (bossHealthBar != null)
            bossHealthBar.SetActive(true);

        // 7. RESTORE PLAYER CONTROLS.
        RestorePlayer();

        sequenceCompleted = true;

        Debug.Log("Boss entrance sequence completed!");
    }

    // Gives control back to the player.
    void RestorePlayer()
    {
        if (playerMovement != null)
            playerMovement.enabled = true;

        if (playerRb != null)
        {
            playerRb.linearVelocity = Vector2.zero;
            playerRb.angularVelocity = 0f;
        }
    }
    // Deals huge damage to every enemy so none can disturb the boss fight.
    // Note: enemies killed here DO give XP, because they die the normal way.
    void KillAllEnemies()
    {
        Enemy[] enemies = FindObjectsByType<Enemy>(
            FindObjectsSortMode.None
        );

        foreach (Enemy enemy in enemies)
        {
            enemy.TakeDamage(9999);
        }

        Debug.Log("Boss entrance: All enemies defeated!");
    }
    // --------------------------------------------------------------------
    // OPEN AND CLOSE
    // --------------------------------------------------------------------

    // True if the wing is a child object of this door.
    bool IsChildWing(GameObject wing)
    {
        return wing != null
            && wing.scene.IsValid()
            && wing.transform.IsChildOf(transform);
    }

    // Opens the door: choose the wings, remember the closed pose, find the hinges and
    // start the animation away from the player.
    public void Open()
    {
        if (isOpen || isAnimating) return;
        if (openLeftPrefab == null || openRightPrefab == null) return;

        isOpen = true;
        PlaySound();

        Quaternion rot = transform.rotation;
        doorAxis = rot * Vector3.forward;
        Vector3 doorRight = rot * Vector3.right;

        inPlace = IsChildWing(openLeftPrefab) && IsChildWing(openRightPrefab);

        if (inPlace)
        {
            leftDoor = openLeftPrefab;
            rightDoor = openRightPrefab;
        }
        else
        {
            Vector3 lossy = transform.lossyScale;
            Vector3 s = new Vector3(
                lossy.x / ClosedScaleValue,
                lossy.y / ClosedScaleValue,
                lossy.z / ClosedScaleValue);

            Vector3 center = transform.position;

            Vector3 leftPos = center + rot * Vector3.Scale(SpawnOffset(openLeftPrefab), s);
            Vector3 rightPos = center + rot * Vector3.Scale(SpawnOffset(openRightPrefab), s);

            leftDoor = Instantiate(
                openLeftPrefab, leftPos,
                rot * openLeftPrefab.transform.rotation, transform.parent);

            rightDoor = Instantiate(
                openRightPrefab, rightPos,
                rot * openRightPrefab.transform.rotation, transform.parent);

            leftDoor.transform.localScale =
                Vector3.Scale(openLeftPrefab.transform.localScale, s);

            rightDoor.transform.localScale =
                Vector3.Scale(openRightPrefab.transform.localScale, s);
        }

        leftStart = leftDoor.transform.position;
        rightStart = rightDoor.transform.position;
        leftStartRotation = leftDoor.transform.rotation;
        rightStartRotation = rightDoor.transform.rotation;

        leftHinge = OuterEdgePoint(leftDoor, -doorRight);
        rightHinge = OuterEdgePoint(rightDoor, doorRight);

        if (player == null)
            player = FindAnyObjectByType<PlayerMovement>();

        Vector3 toPlayer = player != null
            ? player.transform.position - ClosedCenterWorld()
            : Vector3.up;

        float side = Mathf.Sign(Vector3.Dot(toPlayer, rot * Vector3.up));
        if (side == 0) side = 1;
        openSide = side;

        StartCoroutine(AnimateDoors(side));

        if (!inPlace)
            SetClosedDoorVisible(false);
    }

    // Closes it again.
    public void Close()
    {
        if (!isOpen || isAnimating) return;

        PlaySound();
        StartCoroutine(AnimateDoors(0));
    }

    // --------------------------------------------------------------------
    // DOOR ANIMATION
    // --------------------------------------------------------------------

    // Rotates both wings a bit more every frame. side = 0 means closing.
    IEnumerator AnimateDoors(float side)
    {
        isAnimating = true;

        float elapsed = 0f;

        while (elapsed < swingDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / swingDuration);
            float smooth = Mathf.SmoothStep(0f, 1f, t);

            float angle = side == 0
                ? openSide * swingAngle * (1f - smooth)
                : side * swingAngle * smooth;

            ApplyAngle(angle);

            yield return null;
        }

        if (side == 0)
        {
            ApplyAngle(0f);

            if (!inPlace)
            {
                Destroy(leftDoor);
                Destroy(rightDoor);
                SetClosedDoorVisible(true);
            }

            leftDoor = null;
            rightDoor = null;
            isOpen = false;
        }
        else
        {
            ApplyAngle(side * swingAngle);
        }

        isAnimating = false;
    }

    // Rotates each wing around its hinge point.
    void ApplyAngle(float angle)
    {
        Quaternion left = Quaternion.AngleAxis(-angle, doorAxis);
        Quaternion right = Quaternion.AngleAxis(angle, doorAxis);

        leftDoor.transform.SetPositionAndRotation(
            leftHinge + left * (leftStart - leftHinge),
            left * leftStartRotation);

        rightDoor.transform.SetPositionAndRotation(
            rightHinge + right * (rightStart - rightHinge),
            right * rightStartRotation);
    }

    // --------------------------------------------------------------------
    // HINGE CALCULATIONS
    // --------------------------------------------------------------------

    // Finds the middle of a wing's outer edge: where the hinge belongs.
    Vector3 OuterEdgePoint(GameObject wing, Vector3 outward)
    {
        outward.Normalize();

        SpriteRenderer sr = wing.GetComponentInChildren<SpriteRenderer>();

        if (sr == null || sr.sprite == null)
            return wing.transform.position;

        Bounds b = sr.sprite.bounds;
        Vector3 center = sr.transform.TransformPoint(b.center);

        float best = float.NegativeInfinity;

        for (int ix = -1; ix <= 1; ix += 2)
        {
            for (int iy = -1; iy <= 1; iy += 2)
            {
                Vector3 corner = sr.transform.TransformPoint(
                    b.center + new Vector3(ix * b.extents.x, iy * b.extents.y, 0f));

                best = Mathf.Max(best, Vector3.Dot(corner - center, outward));
            }
        }

        return center + outward * (best - hingeInset);
    }

    // Centre of the closed door in world coordinates.
    Vector3 ClosedCenterWorld()
    {
        return hasClosedBounds
            ? transform.TransformPoint(closedLocalBounds.center)
            : transform.position;
    }

    // --------------------------------------------------------------------
    // VISIBILITY
    // --------------------------------------------------------------------

    // Shows or hides the closed door.
    void SetClosedDoorVisible(bool visible)
    {
        foreach (SpriteRenderer sr in closedSprites)
            if (sr != null) sr.enabled = visible;

        foreach (Collider2D col in closedColliders)
            if (col != null) col.enabled = visible;
    }

    // --------------------------------------------------------------------
    // SOUND
    // --------------------------------------------------------------------

    // Plays the door sound on a temporary object.
    void PlaySound()
    {
        if (openSound == null) return;

        GameObject sfx = new GameObject("DoorSound");
        AudioSource src = sfx.AddComponent<AudioSource>();

        src.clip = openSound;
        src.volume = openVolume;
        src.spatialBlend = 0f;

        src.Play();

        Destroy(sfx, openSound.length + 0.1f);
    }

    // --------------------------------------------------------------------
    // SPAWNED DOOR OFFSET
    // --------------------------------------------------------------------

    // Position of a wing relative to the old closed door.
    Vector3 SpawnOffset(GameObject prefab)
    {
        const float closedX = 1.6996074f;
        const float closedY = -17.01f;
        const float closedZ = -0.29f;

        Vector3 p = prefab.transform.position;

        return new Vector3(
            p.x - closedX,
            p.y - closedY,
            p.z - closedZ);
    }

    // --------------------------------------------------------------------
    // EDITOR HELPERS
    // --------------------------------------------------------------------

    // Editor only: yellow = door area, green = area where E works.
    void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying)
            BuildClosedBounds();

        if (!hasClosedBounds) return;

        Vector3 ls = transform.lossyScale;
        Vector3 pad = new Vector3(
            openReach / Mathf.Max(0.0001f, Mathf.Abs(ls.x)),
            openReach / Mathf.Max(0.0001f, Mathf.Abs(ls.y)),
            0f);

        DrawLocalRect(closedLocalBounds.center, closedLocalBounds.extents, Color.yellow);
        DrawLocalRect(closedLocalBounds.center, closedLocalBounds.extents + pad, Color.green);
    }

    // Draws a rectangle with four lines.
    void DrawLocalRect(Vector3 c, Vector3 e, Color color)
    {
        Gizmos.color = color;

        Vector3 a = transform.TransformPoint(c + new Vector3(-e.x, -e.y, 0));
        Vector3 b = transform.TransformPoint(c + new Vector3(-e.x, e.y, 0));
        Vector3 d = transform.TransformPoint(c + new Vector3(e.x, e.y, 0));
        Vector3 f = transform.TransformPoint(c + new Vector3(e.x, -e.y, 0));

        Gizmos.DrawLine(a, b);
        Gizmos.DrawLine(b, d);
        Gizmos.DrawLine(d, f);
        Gizmos.DrawLine(f, a);
    }
}
