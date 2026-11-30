using System.Collections.Generic;
using UnityEngine;

// ============================================================================
// EndBossFx
// Small effects for ENDLEVEL, all made from code: sparks, damage numbers,
// and rubble on the floor.
// ============================================================================
public static class EndBossFx
{
    // Pictures and material that are created once and reused, and the stones on the floor.
    static Sprite disc;
    static Sprite square;
    static Material unlit;
    static readonly Queue<GameObject> rubble = new Queue<GameObject>();

    // A white circle, 1 world unit wide.
    // A property that builds the circle the first time somebody asks for it.
    public static Sprite Disc
    {
        get
        {
            if (disc != null) return disc;

            const int size = 64;
            Texture2D texture = new Texture2D(size, size);
            // Two loops visit every pixel. Pixels inside the radius are visible; the edge is
            // slightly see-through so it looks smooth.
            for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                {
                    float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Vector2.one * size / 2f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(size / 2f - r)));
                }
            texture.Apply();
            return disc = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
        }
    }

    // A white square, 1 world unit wide.
    public static Sprite Square
    {
        get
        {
            if (square != null) return square;
            return square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f, 4);
        }
    }

    // Not affected by lights, so warnings stay visible in the dark.
    public static Material Unlit
    {
        get
        {
            if (unlit == null) unlit = new Material(Shader.Find("Sprites/Default"));
            return unlit;
        }
    }

    // Creates a new object with a picture at a position. "glows = true" is a default
    // value, used when the caller leaves it out.
    public static SpriteRenderer Picture(string name, Sprite sprite, Vector3 position,
                                         float size, Color color, int order, bool glows = true)
    {
        GameObject go = new GameObject(name);
        go.transform.position = position;
        go.transform.localScale = new Vector3(size, size, 1f);

        SpriteRenderer picture = go.AddComponent<SpriteRenderer>();
        picture.sprite = sprite;
        picture.color = color;
        picture.sortingOrder = order;
        if (glows) picture.sharedMaterial = Unlit;
        return picture;
    }

    // Bits that fly outwards and fade.
    public static void Burst(Vector3 position, Color color, int count, float speed, float size)
    {
        // Each spark gets a random size, direction and lifetime.
        for (int i = 0; i < count; i++)
        {
            SpriteRenderer bit = Picture("Spark", Square, position,
                size * Random.Range(0.6f, 1.4f), color, 60);
            FlyingBit fly = bit.gameObject.AddComponent<FlyingBit>();
            fly.velocity = Random.insideUnitCircle * speed;
            fly.life = Random.Range(0.25f, 0.6f);
        }
    }

    // A floating damage number that rises and fades.
    public static void Number(Vector3 position, int value, bool big)
    {
        GameObject go = new GameObject("DamageNumber");
        go.transform.position = position + (Vector3)(Random.insideUnitCircle * 0.7f);

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        TextMesh text = go.AddComponent<TextMesh>();
        text.font = font;
        text.text = value.ToString();
        text.fontSize = 64;
        text.characterSize = big ? 0.17f : 0.11f;
        text.anchor = TextAnchor.MiddleCenter;
        text.color = big ? new Color(1f, 0.85f, 0.1f) : Color.white;

        MeshRenderer mesh = go.GetComponent<MeshRenderer>();
        mesh.sharedMaterial = font.material;
        mesh.sortingOrder = 100;

        FlyingBit fly = go.AddComponent<FlyingBit>();
        fly.velocity = Vector2.up * 1.6f;
        fly.life = 0.7f;
    }

    // Stones that stay on the floor. Only the newest ones are kept.
    public static void Rubble(Vector3 position, float spread, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 at = position + (Vector3)(Random.insideUnitCircle * spread);
            SpriteRenderer stone = Picture("Rubble", Square, at, Random.Range(0.12f, 0.4f),
                new Color(0.22f, 0.14f, 0.09f, 0.9f), 1, false);
            stone.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            // A queue keeps the order: first in, first out.
            rubble.Enqueue(stone.gameObject);
        }

        // More than 80 stones: remove the oldest ones.
        while (rubble.Count > 80)
        {
            GameObject old = rubble.Dequeue();
            if (old != null) Object.Destroy(old);
        }
    }
}
