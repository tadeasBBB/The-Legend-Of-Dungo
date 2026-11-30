using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// ============================================================================
// LevelUI
// The level's own Canvas, created from code by GameFlow - no scene setup needed.
//   - a title card that fades in and out when a level starts
//   - an "Enemies left" counter at the top (Level1 and Level2, where every
//     enemy has to be defeated)
// Change the titles in Titles() below.
// ============================================================================
public class LevelUI : MonoBehaviour
{
    // How long the title card takes to appear, stay and disappear (seconds).
    const float FadeIn = 0.5f;
    const float Hold = 1.8f;
    const float FadeOut = 0.8f;

    // The Canvas that holds everything this script draws.
    Transform screen;
    // The counter text (null in scenes without a counter).
    Text counter;
    // The player, so the counter can be hidden on the death screen.
    PlayerHealth player;
    // The title and subtitle of this level.
    string title, subtitle;
    // True in the levels where all enemies must be defeated.
    bool countEnemies;
    bool isLevel2;

    // Called by GameFlow for every scene. Scenes without a title get nothing.
    public static void Show(string scene)
    {
        if (!Titles(scene, out string title, out string subtitle)) return;

        LevelUI ui = new GameObject("LevelUI").AddComponent<LevelUI>();
        ui.title = title;
        ui.subtitle = subtitle;
        ui.countEnemies = scene == "Level1" || scene == "Level2";
        ui.isLevel2 = scene == "Level2";
    }

    // The texts of the title cards. "out" means the method fills these in.
    static bool Titles(string scene, out string title, out string subtitle)
    {
        switch (scene)
        {
            case "SampleScene": title = "BOB'S CAVE";      subtitle = "Face him";             return true;
            case "Level1":      title = "LEVEL 1";         subtitle = "The Dungeon";          return true;
            case "Level2":      title = "LEVEL 2";         subtitle = "The Depths";           return true;
            case "ENDLEVEL":    title = "THE FINAL FIGHT"; subtitle = "There is no way back"; return true;
            default:            title = subtitle = null;                                      return false;
        }
    }

    // Start runs once, after Show has filled in the texts.
    IEnumerator Start()
    {
        player = FindAnyObjectByType<PlayerHealth>();
        screen = NewCanvas("LevelCanvas", 40).transform;

        if (countEnemies)
        {
            counter = NewText(screen, "", 40, Color.white, 0.92f, 0.99f);
            StartCoroutine(CountEnemies());
        }

        yield return TitleCard();
    }

    // Updates the counter a few times a second (cheaper than every frame).
    IEnumerator CountEnemies()
    {
        while (true)
        {
            int left = FindObjectsByType<Enemy>().Length;

            counter.text = left > 0 ? "Enemies left: " + left
                : isLevel2 ? "All enemies defeated! Open the end door"
                : "All enemies defeated!";

            // Nothing on top of the death screen.
            counter.enabled = player == null || !player.IsDead;

            yield return new WaitForSeconds(0.25f);
        }
    }

    // A dark band with the level's name that fades in, waits and fades out.
    IEnumerator TitleCard()
    {
        // Its own Canvas, above the other game UI but below the pause menu (2000).
        Canvas card = NewCanvas("TitleCanvas", 800);

        // A CanvasGroup fades everything inside it with one number (alpha).
        CanvasGroup group = card.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;   // never catches mouse clicks

        Image band = new GameObject("Band", typeof(Image)).GetComponent<Image>();
        band.transform.SetParent(card.transform, false);
        band.color = new Color(0f, 0f, 0f, 0.7f);
        Stretch(band.rectTransform, 0.4f, 0.68f);

        NewText(card.transform, title, 80, new Color(1f, 0.82f, 0.3f), 0.52f, 0.66f);
        NewText(card.transform, subtitle, 36, Color.white, 0.43f, 0.52f);

        for (float t = 0f; t < FadeIn + Hold + FadeOut; t += Time.deltaTime)
        {
            // The smallest of: fading in, fully visible (1), fading out.
            group.alpha = Mathf.Min(t / FadeIn, 1f, (FadeIn + Hold + FadeOut - t) / FadeOut);
            yield return null;
        }

        Destroy(card.gameObject);
    }

    // A screen-wide Canvas that scales with the window (designed for 1280 x 720).
    Canvas NewCanvas(string canvasName, int sortingOrder)
    {
        GameObject go = new GameObject(canvasName, typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(transform, false);   // removed together with the level

        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 1f;
        return canvas;
    }

    // A centred text between two heights (0 = bottom of the screen, 1 = top),
    // with a black outline so it can be read on any background.
    static Text NewText(Transform parent, string caption, int size, Color color, float bottom, float top)
    {
        Text text = GameFlow.AddText(parent, caption, size, color);
        text.raycastTarget = false;
        text.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2f, -2f);
        Stretch(text.rectTransform, bottom, top);
        return text;
    }

    // Full width, from height "bottom" to height "top".
    static void Stretch(RectTransform rect, float bottom, float top)
    {
        rect.anchorMin = new Vector2(0f, bottom);
        rect.anchorMax = new Vector2(1f, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
