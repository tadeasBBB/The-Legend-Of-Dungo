// UnityEngine gives us MonoBehaviour, Vector2, Time, SpriteRenderer and so on.
using UnityEngine;

// Moves, fades out and removes itself (sparks and damage numbers).
public class FlyingBit : MonoBehaviour
{
    // Speed and direction in world units per second. Set by whoever creates the object.
    public Vector2 velocity;
    // How many seconds the object exists before it is removed.
    public float life = 0.5f;

    // How many seconds it has existed so far.
    float age;

    // Update is called by Unity once every frame.
    void Update()
    {
        // Time.deltaTime = seconds since the last frame, so adding it up measures real age.
        age += Time.deltaTime;
        // Move by speed * time, so the movement is equally fast at any frame rate.
        // (Vector3) turns the 2D speed into a 3D value with z = 0.
        transform.position += (Vector3)(velocity * Time.deltaTime);

        // Alpha = how visible it is (1 = solid, 0 = invisible).
        // age / life goes from 0 to 1. Subtracting 0.5 and doubling means:
        // stay solid for the first half of the life, then fade out during the second half.
        float alpha = 1f - Mathf.Clamp01((age / life - 0.5f) * 2f);

        // A spark has a SpriteRenderer (a picture). A color is a struct (a copy), so we
        // read it, change the alpha and write it back.
        if (TryGetComponent(out SpriteRenderer picture))
        {
            Color c = picture.color;
            c.a = alpha;
            picture.color = c;
        }
        // A damage number has a TextMesh instead of a picture: fade it the same way.
        else if (TryGetComponent(out TextMesh text))
        {
            Color c = text.color;
            c.a = alpha;
            text.color = c;
        }

        // Life is over: remove the object from the scene.
        if (age >= life) Destroy(gameObject);
    }
}
