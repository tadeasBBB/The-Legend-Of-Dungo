// UnityEngine = all Unity types (MonoBehaviour, Quaternion, Input, Time, ...).
using UnityEngine;
// System.Collections contains IEnumerator, which we need for coroutines (see SwingSword below).
using System.Collections;

// ============================================================================
// SwordAttack
// Goes on the "Sword Pivot" object (the empty object in the center of the player
// that the sword is attached to). When you click the left mouse button, it rotates
// the pivot back and forth, so the sword swings in an arc in front of the player.
// During the swing it also switches on the sword's hitbox so it can damage enemies.
// ============================================================================
public class SwordAttack : MonoBehaviour
{
    // [Header("...")] only affects the Inspector: it shows a bold title above the
    // following fields, to keep the settings grouped and easy to read.
    [Header("Swing Settings")]

    // [Range(min, max)] turns the number field in the Inspector into a slider
    // that can only go from -180 to 180.
    // startAngle = how far (in degrees) the sword turns to one side at the start of the swing.
    // Positive angles turn counter-clockwise, negative angles turn clockwise.
    [Range(-180f, 180f)]
    public float startAngle = 60f;

    // endAngle = how far the sword turns to the other side at the end of the swing.
    [Range(-180f, 180f)]
    public float endAngle = -60f;

    // How long one full attack takes in seconds (swing there + swing back).
    // The "f" after a number means it is a float (a number with decimals).
    public float attackDuration = 0.3f;

    [Header("Damage")]
    // The trigger collider on the Sword object. "Collider2D" works for any 2D collider type
    // (box, circle, capsule...). It is only turned on while swinging, so walking into an
    // enemy with the sword out doesn't hurt it. Drag the Sword's BoxCollider2D in here.
    public Collider2D hitbox; // trigger collider on the Sword, only on while swinging

    // "private" = only this script can see/change it, and it does NOT show in the Inspector.
    // isAttacking = true while a swing is happening, so you can't start a second swing
    // in the middle of the first one.
    private bool isAttacking = false;

    // The rotation the pivot had when the game started (its "resting" rotation).
    // Quaternion = the type Unity uses to store rotations.
    // We swing relative to this, and return to it after each attack.
    private Quaternion startingRotation;

    // The script that draws the slash arc, blade trail and sparks (SwordSlashEffect.cs).
    private SwordSlashEffect effects;

    // Start is called by Unity once, just before the first frame this object is active.
    void Start()
    {
        // Save original rotation.
        // localRotation = rotation relative to the parent (the Player), so the swing
        // stays correct no matter which way the player is facing.
        startingRotation = transform.localRotation;

        // Find the effect script on this object; add it automatically if it's missing,
        // so no Inspector setup is needed.
        effects = GetComponent<SwordSlashEffect>();
        if (effects == null)
        {
            effects = gameObject.AddComponent<SwordSlashEffect>();
        }

        // Sword can't hit anything until it swings.
        // (The "!= null" check avoids an error if the hitbox slot was left empty.)
        if (hitbox != null)
        {
            // enabled = false switches the collider off: it won't detect anything.
            hitbox.enabled = false;
        }
    }

    // Update is called by Unity once every frame (e.g. 60 times per second at 60 FPS).
    // Input should be checked in Update, otherwise quick clicks can be missed.
    void Update()
    {
        // Attack with left mouse button.
        // Input.GetMouseButtonDown(0) is true only in the ONE frame the button is pressed
        // (0 = left button, 1 = right button, 2 = middle button).
        // "&&" means AND: both must be true. "!isAttacking" means "not attacking right now".
        if (Input.GetMouseButtonDown(0) && !isAttacking)
        {
            // Start the swing as a coroutine (explained below).
            StartCoroutine(SwingSword());
        }
    }

    // A coroutine is a method that can pause and continue later, so something can happen
    // over several frames (like an animation) without freezing the game.
    // Coroutines return "IEnumerator" and are started with StartCoroutine(...).
    // "yield return" is where the coroutine pauses.
    IEnumerator SwingSword()
    {
        // Mark that we're attacking, so Update won't start another swing.
        isAttacking = true;

        // Switch the hitbox on: from now until the end of the swing, the sword
        // can hit enemies (SwordHitbox.cs handles what happens on a hit).
        if (hitbox != null)
        {
            hitbox.enabled = true;
        }

        // Start the visual effects (slash arc, blade trail, sparks).
        // Must happen BEFORE the sword starts turning, because the effect measures where
        // the sword is while it still rests in the middle of the arc.
        //   Mathf.Abs(...)  = size of the swing in degrees (always positive)
        //   Mathf.Sign(...) = +1 if the sword turns counter-clockwise, -1 if clockwise
        // The sword object is the hitbox's object (or the pivot itself if none is assigned).
        // (All the drawing and the sound are handled by SwordSlashEffect.cs.)
        effects.PlaySwing(
            transform,
            hitbox != null ? hitbox.transform : transform,
            Mathf.Abs(endAngle - startAngle),
            Mathf.Sign(endAngle - startAngle),
            attackDuration / 2
        );

        // Calculate swing positions.
        // Quaternion.Euler(x, y, z) creates a rotation from angles in degrees.
        // In 2D we only rotate around the Z axis (the axis pointing into the screen).
        // Multiplying two Quaternions ADDS the rotations together:
        //   leftRotation  = resting rotation turned by startAngle (e.g. +60 degrees)
        //   rightRotation = resting rotation turned by endAngle   (e.g. -60 degrees)
        Quaternion leftRotation = startingRotation *
            Quaternion.Euler(0, 0, startAngle);

        Quaternion rightRotation = startingRotation *
            Quaternion.Euler(0, 0, endAngle);

        // Swing from left to right.
        // "yield return <another coroutine>" waits until that coroutine is completely finished.
        // Each half of the swing gets half of the total attack time.
        yield return RotateSword(
            leftRotation,
            rightRotation,
            attackDuration / 2
        );

        // Swing back from right to left.
        yield return RotateSword(
            rightRotation,
            leftRotation,
            attackDuration / 2
        );

        // Return to original rotation (the sword points straight forward again).
        transform.localRotation = startingRotation;

        // Stop the blade trail (what's already drawn fades out on its own).
        effects.StopSwing();

        // The swing is over, so the sword can't hurt anything anymore.
        if (hitbox != null)
        {
            hitbox.enabled = false;
        }

        // Allow the next attack.
        isAttacking = false;
    }

    // Smoothly rotates this object from "start" to "end" over "duration" seconds.
    // Also a coroutine, because it has to run over many frames.
    IEnumerator RotateSword(
        Quaternion start,
        Quaternion end,
        float duration)
    {
        // How much time has passed since this rotation began.
        float timer = 0f;

        // Keep going until the time is up. Each loop = one frame.
        while (timer < duration)
        {
            // Time.deltaTime = how many seconds the last frame took (e.g. 0.016 at 60 FPS).
            // Adding it every frame makes the timer count real seconds,
            // so the swing takes the same time on fast and slow computers.
            timer += Time.deltaTime;

            // progress goes from 0 (just started) to 1 (finished).
            // Mathf.Clamp01 makes sure it never goes below 0 or above 1.
            float progress = Mathf.Clamp01(timer / duration);

            // SmoothStep bends the progress curve so the swing starts slow, speeds up
            // in the middle and slows down at the end. Looks more natural than constant speed.
            progress = Mathf.SmoothStep(0, 1, progress);

            // Quaternion.Lerp blends between two rotations:
            // progress 0 = start rotation, 0.5 = halfway, 1 = end rotation.
            transform.localRotation = Quaternion.Lerp(
                start,
                end,
                progress
            );

            // "yield return null" = pause here and continue in the next frame.
            yield return null;
        }

        // Make sure we end exactly on the end rotation (the last frame might stop
        // a tiny bit before it).
        transform.localRotation = end;
    }
}
