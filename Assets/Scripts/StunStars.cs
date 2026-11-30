using UnityEngine;

// Stars circling over a stunned boss.
public class StunStars : MonoBehaviour
{
    // The boss the stars circle around.
    Bosscript boss;
    // The transforms (position and rotation) of the three star pictures.
    Transform[] stars;

    // Called by the boss when it gets stunned. "static" = callable without an object.
    public static void Show(Bosscript boss)
    {
        // If stars are already showing, do not make a second set.
        if (FindAnyObjectByType<StunStars>() != null) return;
        // Create an empty object, add this script to it and tell it which boss to follow.
        new GameObject("StunStars").AddComponent<StunStars>().boss = boss;
    }

    // Start runs once before the first frame: build the stars here.
    void Start()
    {
        stars = new Transform[3];
        for (int i = 0; i < stars.Length; i++)
        {
            // EndBossFx.Picture makes a simple sprite: here a yellow square, size 0.45,
            // drawn on top of most things (sorting order 70).
            SpriteRenderer star = EndBossFx.Picture("Star", EndBossFx.Square, Vector3.zero,
                0.45f, new Color(1f, 0.9f, 0.2f), 70);
            // Make the star a child of this object, so destroying this object removes the stars.
            star.transform.SetParent(transform);
            stars[i] = star.transform;
        }
    }

    // LateUpdate runs after all Update calls, so the boss has already moved this frame
    // and the stars do not lag behind.
    void LateUpdate()
    {
        // Stop when the boss is gone or no longer stunned.
        if (boss == null || !boss.IsStunned)
        {
            Destroy(gameObject);
            return;
        }

        for (int i = 0; i < stars.Length; i++)
        {
            // Each star gets an angle that grows with time (5 = turning speed). The extra
            // i * 2PI / 3 spreads the three stars evenly around the circle.
            float angle = Time.time * 5f + i * Mathf.PI * 2f / stars.Length;
            // Place the star on a flat ellipse above the boss: 1.6 wide, 0.5 high, centred
            // 1.8 units over the boss. The flat shape looks like a halo seen at an angle.
            stars[i].position = boss.transform.position +
                new Vector3(Mathf.Cos(angle) * 1.6f, 1.8f + Mathf.Sin(angle) * 0.5f, 0f);
            // Also spin each star around itself, 300 degrees per second.
            stars[i].rotation = Quaternion.Euler(0f, 0f, Time.time * 300f);
        }
    }
}
