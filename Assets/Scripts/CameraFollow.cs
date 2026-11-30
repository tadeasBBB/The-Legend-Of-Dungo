
using UnityEngine;

// Sits on the camera. Follows the player, can look at something else during a
// cutscene, and can shake.
public class CameraFollow : MonoBehaviour
{
    [Header("Normal Follow")]
    // Who to follow, and how soft the smooth movement is (bigger = slower).
    public Transform player;
    public float smoothTime = 0.35f;

    // Memory used by SmoothDamp between frames.
    private Vector3 currentVelocity;

    [Header("Screen Shake")]
    // How strong the shake is, how long it lasts and how much time is left.
    private float shakeStrength;
    private float shakeDuration;
    private float shakeTimeLeft;

    // A temporary target used during cutscenes.
    private Transform cinematicTarget;
    // True while looking at the cutscene target / while gliding back afterwards.
    private bool isCinematic;
    private bool isReturningToPlayer;

    // Other scripts call this to shake the screen.
    public void Shake(float strength, float duration)
    {
        shakeStrength = strength;
        shakeDuration = Mathf.Max(0.01f, duration);
        shakeTimeLeft = shakeDuration;
    }

    // Make the camera follow a different target temporarily.
    public void FocusOn(Transform target)
    {
        if (target == null) return;

        cinematicTarget = target;
        isCinematic = true;
        isReturningToPlayer = false;
        currentVelocity = Vector3.zero;
    }

    // Smoothly return the camera to the player.
    public void ReturnToPlayer()
    {
        isCinematic = false;
        cinematicTarget = null;
        isReturningToPlayer = true;
        currentVelocity = Vector3.zero;
    }

    // LateUpdate runs after everything has moved, so the camera does not lag a frame.
    void LateUpdate()
    {
        // If no player was assigned, find it by tag.
        if (player == null)
        {
            GameObject found = GameObject.FindWithTag("Player");

            if (found != null)
                player = found.transform;
        }

        // ? : means: if cinematic use the cutscene target, otherwise the player.
        Transform target = isCinematic ? cinematicTarget : player;

        if (target == null)
            return;

        // Same x and y as the target; z = -10 keeps the camera in front of the 2D world.
        Vector3 targetPosition = new Vector3(
            target.position.x,
            target.position.y,
            -10f
        );

        Vector3 position;

        if (isCinematic || isReturningToPlayer)
        {
            // Smooth movement during cutscenes and when returning.
            // SmoothDamp moves gently toward the goal, slowing down as it gets close.
            position = Vector3.SmoothDamp(
                transform.position,
                targetPosition,
                ref currentVelocity,
                smoothTime
            );

            // Stop smoothing once the camera reaches the player.
            if (isReturningToPlayer &&
                Vector3.Distance(position, targetPosition) < 0.01f)
            {
                position = targetPosition;
                isReturningToPlayer = false;
                currentVelocity = Vector3.zero;
            }
        }
        else
        {
            // Instantly follow the player during normal gameplay.
            position = targetPosition;
        }

        // Preserve screen shake functionality.
        // Add a random offset that gets weaker as the shake runs out.
        if (shakeTimeLeft > 0f)
        {
            shakeTimeLeft -= Time.deltaTime;

            float fade = Mathf.Clamp01(shakeTimeLeft / shakeDuration);

            position += (Vector3)(
                Random.insideUnitCircle * shakeStrength * fade
            );
        }

        // Finally move the camera.
        transform.position = position;
    }
}
