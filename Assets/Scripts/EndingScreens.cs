using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// ============================================================================
// EndingScreens
// The story and the credits after BOB dies. Click, Space or Enter to go on.
// Change the texts here.
// ============================================================================
public static class EndingScreens
{
    // The story pages, shown one at a time. \n inside a text starts a new line.
    static readonly string[] Story =
    {
        "BOB is gone.\nHis laugh echoes one last time, then the cave is silent.",
        "He threw you into the depths and thought you would stay there.",
        "You fought your way back, one room at a time.",
        "Above you, for the first time in a long while, there is daylight."
    };

    // The text that scrolls by at the end.
    const string Credits =
        "THE END\n\n\n" +
        "Made by\nTadeas and Edi\n\n\n" +
        "Thank you for playing!";

    // IEnumerator makes this a coroutine: it can pause with "yield" and continue in a
    // later frame. EndBossFight waits for it to finish before showing the victory screen.
    public static IEnumerator Play()
    {
        // Build the screen from code: a Canvas is the root of all UI.
        GameObject screen = new GameObject("Ending", typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = screen.GetComponent<Canvas>();
        // Overlay = drawn on top of the whole game view. A high sorting order puts it above
        // the other UI.
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;

        // The CanvasScaler resizes the UI with the window, based on a 1280x720 design.
        // matchWidthOrHeight = 1 means the height decides the scale.
        CanvasScaler scaler = screen.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 1f;

        // A black picture stretched over the whole screen (anchors 0..1 = all corners).
        Image black = new GameObject("Black", typeof(Image)).GetComponent<Image>();
        black.transform.SetParent(screen.transform, false);
        black.color = Color.black;
        black.rectTransform.anchorMin = Vector2.zero;
        black.rectTransform.anchorMax = Vector2.one;
        black.rectTransform.sizeDelta = Vector2.zero;

        // One text in the middle, used for every page and the credits.
        Text text = GameFlow.AddText(screen.transform, "", 36, Color.white);

        // Story pages. Real time everywhere: the game is stopped.
        foreach (string page in Story)
        {
            text.text = page;

            // Each page lasts 5 seconds. unscaledDeltaTime keeps counting although the game
            // is paused (Time.timeScale = 0).
            for (float t = 0f; t < 5f; t += Time.unscaledDeltaTime)
            {
                // Fade in and out. No skipping at once, you may still be clicking at BOB.
                // The third number is the alpha: min of (1, t, 5 - t) gives a 1 second fade in and
                // a 1 second fade out.
                text.color = new Color(1f, 1f, 1f, Mathf.Min(1f, t, 5f - t));
                // After 0.8 seconds a click or key press jumps to the next page.
                if (t > 0.8f && Pressed()) break;
                // "yield return null" = wait until the next frame.
                yield return null;
            }

            // One extra frame so the same click does not also skip the next page.
            yield return null;
        }

        // Credits roll upwards.
        text.text = Credits;
        text.color = Color.white;
        // Let the long credits text go outside its box instead of being cut off.
        text.verticalOverflow = VerticalWrapMode.Overflow;

        // Scroll for 14 seconds: start 600 units below the middle, move up 85 per second.
        for (float t = 0f; t < 14f; t += Time.unscaledDeltaTime)
        {
            text.rectTransform.anchoredPosition = new Vector2(0f, -600f + t * 85f);
            if (t > 0.8f && Pressed()) break;
            yield return null;
        }

        // Remove the whole ending screen.
        Object.Destroy(screen);
    }

    // True in the frame where the left mouse button, Space or Enter is pressed.
    static bool Pressed() =>
        Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
}
