using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// ============================================================================
// BossDeathFall
// Cutscene for dying in the boss room:
//   1. the screen fades to black
//   2. the cave-falling sound plays (on the black screen)
//   3. when the sound is finished, "Level1" loads
// Created from code by PlayerHealth.Die() when the boss is awake - no scene setup.
// ============================================================================
public class BossDeathFall : MonoBehaviour
{
    // The scene loaded after the cutscene.
    public const string TargetScene = "Level1";

    // Length of the fade and the extra pause after the sound, in seconds.
    const float FadeTime = 0.8f;
    const float PauseAfterSound = 0.5f;

    // "static": PlayerHealth calls BossDeathFall.Play(...) without needing an object.
    public static BossDeathFall Play(AudioClip sound, float volume)
    {
        // Keep running even if the window loses focus (the project has this turned off).
        Application.runInBackground = true;

        // Create an empty object, add this script and start the cutscene on it.
        BossDeathFall fall = new GameObject("BossDeathFall").AddComponent<BossDeathFall>();
        fall.StartCoroutine(fall.Run(sound, volume));
        return fall;
    }

    // A coroutine: it runs over many frames, pausing at every "yield".
    IEnumerator Run(AudioClip sound, float volume)
    {
        Debug.Log("BossDeathFall: 1) fade to black");
        // 1) Fade to black.
        Image overlay = CreateFadeOverlay();
        // Every frame make the black picture a bit less transparent. Clamp01 keeps the
        // value between 0 and 1. Unscaled time works even if the game is paused.
        for (float t = 0f; t < FadeTime; t += Time.unscaledDeltaTime)
        {
            Color c = overlay.color;
            c.a = Mathf.Clamp01(t / FadeTime);
            overlay.color = c;
            yield return null;
        }
        overlay.color = Color.black;

        Debug.Log("BossDeathFall: 2) cave sound");
        // 2) Play the sound on the black screen and wait until it is finished.
        if (sound != null)
        {
            AudioSource src = gameObject.AddComponent<AudioSource>();
            src.clip = sound;
            src.volume = volume;
            src.spatialBlend = 0f;   // plain 2D sound
            src.Play();
            // Wait in real seconds until the sound is over.
            yield return new WaitForSecondsRealtime(sound.length + PauseAfterSound);
        }
        else
        {
            Debug.LogWarning("BossDeathFall: no cave falling sound assigned.");
            yield return new WaitForSecondsRealtime(1f);
        }

        Debug.Log("BossDeathFall: 3) loading " + TargetScene);
        // 3) Next level.
        GameFlow.Save(TargetScene);   // XP and skills come with you
        SceneManager.LoadScene(TargetScene);
    }

    // Builds a black picture covering the whole screen, from code.
    Image CreateFadeOverlay()
    {
        GameObject canvasObject = new GameObject("FallFadeCanvas");
        canvasObject.transform.SetParent(transform, false);
        // A Canvas is needed to draw UI. Sorting order 32000 puts it above everything.
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;

        GameObject imageObject = new GameObject("Black");
        imageObject.transform.SetParent(canvasObject.transform, false);
        Image image = imageObject.AddComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0f);
        // The picture must not block mouse clicks.
        image.raycastTarget = false;

        // Stretch it from the bottom left (0,0) to the top right (1,1) of the screen.
        RectTransform rt = image.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return image;
    }
}
