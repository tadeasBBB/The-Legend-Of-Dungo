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
//  1) IN-PLACE (Prefabs/Door.prefab): openLeftPrefab / openRightPrefab point at
//     child objects of this door. Those children ARE the door - they are simply
//     swung open and closed.
//  2) SPAWNED (old DoorClosed): openLeftPrefab / openRightPrefab are prefab
//     assets. The closed door is hidden and copies of the wings are swung.
//
// The "can I open it" area is measured from the real visible door (all sprites
// in this object and its children), NOT from this object's pivot.
// ============================================================================
public class Door : MonoBehaviour
{
    // --------------------------------------------------------------------
    // SETTINGS (shown in the Inspector)
    // --------------------------------------------------------------------

    [Header("Door wings")]
    // The two halves of the door. In the IN-PLACE setup these are the child objects
    // of the door itself; in the SPAWNED setup they are prefab files.
    public GameObject openLeftPrefab;
    public GameObject openRightPrefab;

    [Header("Opening")]
    // [Tooltip] shows a small help text when you hover over the field in the Inspector.
    [Tooltip("How close the player must be to the door's EDGE (not its pivot).")]
    public float openReach = 1.5f;

    // The key that opens and closes the door (old Input system).
    public KeyCode interactKey = KeyCode.E;

    // True = the door only opens when no Enemy exists in the scene.
    public bool requireNoEnemies = false;

    [Header("Swing")]
    // How far each wing turns when the door is open, in degrees.
    public float swingAngle = 100f;

    [Tooltip("Moves each hinge inward from the wing's outer edge, in world units (0 = on the edge).")]
    public float hingeInset = 0f;

    // How long opening or closing takes, in seconds.
    public float swingDuration = 0.7f;

    [Header("Sound")]
    public AudioClip openSound;
    [Range(0f, 1f)] public float openVolume = 1f;

    [Header("Debug")]
    public bool debugLog = false;  // logs every interact key press (distance, reach)

    // Other scripts can read whether the door is open.
    public bool IsOpen => isOpen;

    // --------------------------------------------------------------------
    // INTERNAL VARIABLES (private = only this script uses them)
    // --------------------------------------------------------------------

    // Scale the old DoorClosed prefab was authored at (only used in SPAWNED mode).
    // "const" = a number that never changes.
    const float ClosedScaleValue = 9.4348f;

    // The door is open (or opening).
    private bool isOpen;

    // True while the swing animation is running, so E is ignored in that time.
    private bool isAnimating;

    // True in the IN-PLACE setup (the wings are children of this door).
    private bool inPlace;

    // +1 or -1: which side the player stood on when opening (the door swings away from him).
    private float openSide = 1f;

    private PlayerMovement player;

    // The two wings that are being swung.
    private GameObject leftDoor;
    private GameObject rightDoor;

    // Where each wing was (position and rotation) while the door was closed.
    private Vector3 leftStart;
    private Vector3 rightStart;
    private Quaternion leftStartRotation;
    private Quaternion rightStartRotation;

    // The point each wing turns around (on its outer edge).
    private Vector3 leftHinge;
    private Vector3 rightHinge;

    // The axis the wings turn around. In 2D this is the Z axis (pointing into the screen).
    private Vector3 doorAxis;

    // Rectangle of the closed door in THIS object's local space.
    // "Bounds" = a box described by a center and a size.
    private Bounds closedLocalBounds;
    private bool hasClosedBounds;

    // All sprites and colliders of the closed door (hidden when the copies take over).
    private SpriteRenderer[] closedSprites;
    private Collider2D[] closedColliders;

    // Awake is called by Unity when the object is created, before Start.
    void Awake()
    {
        closedSprites = GetComponentsInChildren<SpriteRenderer>();
        closedColliders = GetComponentsInChildren<Collider2D>();

        // Measure how big the visible door is.
        BuildClosedBounds();
    }

    // --------------------------------------------------------------------
    // DOOR SIZE AND DISTANCE
    // --------------------------------------------------------------------

    // Wraps every sprite under this object (corners converted to local space).
    // The result is one rectangle that covers the whole visible door.
    void BuildClosedBounds()
    {
        hasClosedBounds = false;

        // Look at the sprite on this object and on all its children.
        foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>())
        {
            // A renderer without a picture has no size.
            if (sr.sprite == null) continue;

            // The sprite's own box (in the sprite's local units).
            Bounds sb = sr.sprite.bounds;

            // Go through the 4 corners of the sprite: ix and iy are -1 or +1.
            for (int ix = -1; ix <= 1; ix += 2)
            {
                for (int iy = -1; iy <= 1; iy += 2)
                {
                    Vector3 corner = sb.center + new Vector3(
                        ix * sb.extents.x, iy * sb.extents.y, 0f);

                    // TransformPoint: sprite local space -> world space.
                    // InverseTransformPoint: world space -> this door's local space.
                    Vector3 local = transform.InverseTransformPoint(
                        sr.transform.TransformPoint(corner));

                    if (!hasClosedBounds)
                    {
                        // The very first corner starts the box.
                        closedLocalBounds = new Bounds(local, Vector3.zero);
                        hasClosedBounds = true;
                    }
                    else
                    {
                        // Every other corner makes the box bigger if needed.
                        closedLocalBounds.Encapsulate(local);
                    }
                }
            }
        }
    }

    // Distance from a world point to the edge of the closed door
    // (0 when the point is on/over the door).
    float DistanceToDoor(Vector3 worldPoint)
    {
        // No size known: fall back to the distance to the door's pivot.
        if (!hasClosedBounds)
            return Vector2.Distance(worldPoint, transform.position);

        // Work in the door's local space, where the door is a simple rectangle
        // (this is what makes rotated and stretched doors work).
        Vector3 local = transform.InverseTransformPoint(worldPoint);
        local.z = closedLocalBounds.center.z;

        // The point on (or in) the rectangle that is closest to the player.
        Vector3 closest = closedLocalBounds.ClosestPoint(local);
        Vector3 closestWorld = transform.TransformPoint(closest);

        return Vector2.Distance(worldPoint, closestWorld);
    }

    // --------------------------------------------------------------------
    // INPUT
    // --------------------------------------------------------------------

    // Update is called by Unity once every frame.
    void Update()
    {
        // Ignore everything while the door is moving.
        if (isAnimating) return;

        // Find the player once (and keep what we found).
        if (player == null)
        {
            player = FindAnyObjectByType<PlayerMovement>();
            if (player == null) return;
        }

        float dist = DistanceToDoor(player.transform.position);

        // Debug helper: writes a line to the Console every time the key is pressed.
        if (debugLog && Input.GetKeyDown(interactKey))
            Debug.Log($"[Door] {name}: pressed {interactKey}, distance to edge = {dist:F2}, reach = {openReach:F2}, hasBounds = {hasClosedBounds}, isOpen = {isOpen}", this);

        // Too far away from the door.
        if (dist > openReach)
            return;

        // GetKeyDown is true only in the ONE frame the key is pressed.
        if (!Input.GetKeyDown(interactKey))
            return;

        // Close the door.
        if (isOpen)
        {
            Close();
            return;
        }

        // Check enemies before opening.
        if (requireNoEnemies && FindAnyObjectByType<Enemy>() != null)
            return;

        Open();
    }

    // --------------------------------------------------------------------
    // OPEN AND CLOSE
    // --------------------------------------------------------------------

    // Is this wing a child of the door (IN-PLACE setup)?
    // wing.scene.IsValid() is false for prefab FILES, true for objects in the scene.
    // (Used by Open to choose between the two setups.)
    bool IsChildWing(GameObject wing)
    {
        return wing != null
            && wing.scene.IsValid()
            && wing.transform.IsChildOf(transform);
    }

    public void Open()
    {
        // Already open / moving, or the wings are missing.
        if (isOpen || isAnimating) return;
        if (openLeftPrefab == null || openRightPrefab == null) return;

        isOpen = true;
        PlaySound();

        // rot = which way the door is turned in the world.
        // Multiplying a rotation with a direction turns that direction.
        Quaternion rot = transform.rotation;
        doorAxis = rot * Vector3.forward;               // 2D: swing around Z
        Vector3 doorRight = rot * Vector3.right;        // the door's own "right" direction

        inPlace = IsChildWing(openLeftPrefab) && IsChildWing(openRightPrefab);

        if (inPlace)
        {
            // The wings are already part of this door: just swing them.
            leftDoor = openLeftPrefab;
            rightDoor = openRightPrefab;
        }
        else
        {
            // Spawn copies of the open wings where they belong in the closed door.
            // The door can be stretched differently on each axis, so scale per axis.
            Vector3 lossy = transform.lossyScale;
            Vector3 s = new Vector3(
                lossy.x / ClosedScaleValue,
                lossy.y / ClosedScaleValue,
                lossy.z / ClosedScaleValue);

            Vector3 center = transform.position;

            // Where each wing sits compared to the closed door.
            Vector3 leftPos = center + rot * Vector3.Scale(SpawnOffset(openLeftPrefab), s);
            Vector3 rightPos = center + rot * Vector3.Scale(SpawnOffset(openRightPrefab), s);

            // Instantiate = create a copy of a prefab in the scene.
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

        // Remember the closed pose of both wings. The animation starts from here
        // and the door returns here when it closes.
        leftStart = leftDoor.transform.position;
        rightStart = rightDoor.transform.position;
        leftStartRotation = leftDoor.transform.rotation;
        rightStartRotation = rightDoor.transform.rotation;

        // Hinges are on the OUTER edge of each wing.
        leftHinge = OuterEdgePoint(leftDoor, -doorRight);
        rightHinge = OuterEdgePoint(rightDoor, doorRight);

        // Swing away from the side the player is standing on.
        if (player == null)
            player = FindAnyObjectByType<PlayerMovement>();

        Vector3 toPlayer = player != null
            ? player.transform.position - ClosedCenterWorld()
            : Vector3.up;

        // Dot product: positive if the player is on the "up" side of the door,
        // negative if on the other side. Sign turns that into +1 or -1.
        float side = Mathf.Sign(Vector3.Dot(toPlayer, rot * Vector3.up));
        if (side == 0) side = 1;
        openSide = side;

        // Start the swing animation (a coroutine, see below).
        StartCoroutine(AnimateDoors(side));

        // In the SPAWNED setup the original closed door is hidden while the copies swing.
        if (!inPlace)
            SetClosedDoorVisible(false);
    }

    public void Close()
    {
        if (!isOpen || isAnimating) return;

        PlaySound();
        StartCoroutine(AnimateDoors(0));   // closes back the way it opened
    }

    // A coroutine is a method that can pause and continue later, so something can happen
    // over several frames (like an animation) without freezing the game.
    // side = +1 / -1 -> open to that side, 0 -> close.
    IEnumerator AnimateDoors(float side)
    {
        isAnimating = true;

        // How much time has passed since the animation began.
        float elapsed = 0f;

        while (elapsed < swingDuration)
        {
            elapsed += Time.deltaTime;

            // t goes from 0 (just started) to 1 (finished).
            float t = Mathf.Clamp01(elapsed / swingDuration);

            // SmoothStep makes the swing start slow, speed up and end slow.
            float smooth = Mathf.SmoothStep(0f, 1f, t);

            // Opening angle, or closing angle (from fully open back to 0).
            float angle = side == 0
                ? openSide * swingAngle * (1f - smooth)
                : side * swingAngle * smooth;

            ApplyAngle(angle);

            // Pause until the next frame.
            yield return null;
        }

        if (side == 0)
        {
            // Finished closing.
            ApplyAngle(0f);
            // Restore collisions on in-place door wings.
            if (inPlace)
            {
                SetWingColliders(leftDoor, true);
                SetWingColliders(rightDoor, true);
            }
            if (!inPlace)
            {
                // The copies are no longer needed; show the original closed door again.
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
            // Make sure the door ends exactly at the fully open angle.
            ApplyAngle(side * swingAngle);

            // Disable physical collisions on both open wings.
            SetWingColliders(leftDoor, false);
            SetWingColliders(rightDoor, false);
        }

        isAnimating = false;
    }
    // Enable or disable all colliders belonging to a door wing.
    // GetComponentsInChildren(true) also finds colliders on switched-off children.
    void SetWingColliders(GameObject wing, bool enabled)
    {
        if (wing == null) return;

        Collider2D[] colliders =
            wing.GetComponentsInChildren<Collider2D>(true);

        // "foreach" goes through every collider and switches it on or off.
        foreach (Collider2D col in colliders)
        {
            col.enabled = enabled;
        }
    }
    // Left wing turns one way, right wing the other, each around its hinge.
    // angle = how far the door is open right now (0 = closed), in degrees.
    void ApplyAngle(float angle)
    {
        // Quaternion.AngleAxis(angle, axis) = a rotation of "angle" degrees around "axis".
        Quaternion left = Quaternion.AngleAxis(-angle, doorAxis);
        Quaternion right = Quaternion.AngleAxis(angle, doorAxis);

        // New position = hinge + (the closed offset from the hinge, turned by the angle).
        // New rotation = the closed rotation, turned by the same angle.
        leftDoor.transform.SetPositionAndRotation(
            leftHinge + left * (leftStart - leftHinge),
            left * leftStartRotation);

        rightDoor.transform.SetPositionAndRotation(
            rightHinge + right * (rightStart - rightHinge),
            right * rightStartRotation);
    }

    // The point on the wing's outer edge (middle of that edge) in the
    // "outward" direction - this is where the hinge is.
    Vector3 OuterEdgePoint(GameObject wing, Vector3 outward)
    {
        outward.Normalize();

        SpriteRenderer sr = wing.GetComponentInChildren<SpriteRenderer>();

        // No picture: use the wing's own position as the hinge.
        if (sr == null || sr.sprite == null)
            return wing.transform.position;

        Bounds b = sr.sprite.bounds;
        Vector3 center = sr.transform.TransformPoint(b.center);

        // Find the corner of the sprite that is furthest in the "outward" direction.
        float best = float.NegativeInfinity;

        for (int ix = -1; ix <= 1; ix += 2)
        {
            for (int iy = -1; iy <= 1; iy += 2)
            {
                Vector3 corner = sr.transform.TransformPoint(
                    b.center + new Vector3(ix * b.extents.x, iy * b.extents.y, 0f));

                // Dot product = how far this corner is in the outward direction.
                best = Mathf.Max(best, Vector3.Dot(corner - center, outward));
            }
        }

        // The hinge is the middle of the outer edge (moved inwards by hingeInset).
        return center + outward * (best - hingeInset);
    }

    // The middle of the closed door in world space.
    Vector3 ClosedCenterWorld()
    {
        return hasClosedBounds
            ? transform.TransformPoint(closedLocalBounds.center)
            : transform.position;
    }

    // Shows or hides the original closed door (pictures and colliders).
    void SetClosedDoorVisible(bool visible)
    {
        foreach (SpriteRenderer sr in closedSprites)
            if (sr != null) sr.enabled = visible;

        foreach (Collider2D col in closedColliders)
            if (col != null) col.enabled = visible;
    }

    // Plays the door sound as a plain 2D sound (not quiet because of distance).
    void PlaySound()
    {
        if (openSound == null) return;

        // A separate temporary object, so the sound keeps playing on its own.
        GameObject sfx = new GameObject("DoorSound");
        AudioSource src = sfx.AddComponent<AudioSource>();

        src.clip = openSound;
        src.volume = openVolume;
        src.spatialBlend = 0f;

        src.Play();

        // Remove the temporary object after the sound has finished.
        Destroy(sfx, openSound.length + 0.1f);
    }

    // Where a wing prefab sits relative to the old DoorClosed prefab (SPAWNED mode).
    Vector3 SpawnOffset(GameObject prefab)
    {
        // The position the DoorClosed prefab was authored at.
        const float closedX = 1.6996074f;
        const float closedY = -17.01f;
        const float closedZ = -0.29f;

        Vector3 p = prefab.transform.position;

        return new Vector3(p.x - closedX, p.y - closedY, p.z - closedZ);
    }

    // --------------------------------------------------------------------
    // EDITOR HELPERS
    // --------------------------------------------------------------------

    // OnDrawGizmosSelected draws helper lines in the Scene view,
    // but only while the door is selected in the Hierarchy.
    void OnDrawGizmosSelected()
    {
        // Outside play mode Awake has not run, so measure the door now.
        if (!Application.isPlaying)
            BuildClosedBounds();

        if (!hasClosedBounds) return;

        // Convert openReach (world units) into the door's local units.
        Vector3 ls = transform.lossyScale;
        Vector3 pad = new Vector3(
            openReach / Mathf.Max(0.0001f, Mathf.Abs(ls.x)),
            openReach / Mathf.Max(0.0001f, Mathf.Abs(ls.y)),
            0f);

        // Door area (yellow) and the area where it can be opened (green).
        DrawLocalRect(closedLocalBounds.center, closedLocalBounds.extents, Color.yellow);
        DrawLocalRect(closedLocalBounds.center, closedLocalBounds.extents + pad, Color.green);
    }

    // Draws a rectangle given in the door's local space (c = center, e = half size).
    void DrawLocalRect(Vector3 c, Vector3 e, Color color)
    {
        Gizmos.color = color;

        // The four corners, converted to world space.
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
