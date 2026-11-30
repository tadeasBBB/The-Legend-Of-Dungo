using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// ============================================================================
// GameMenu
// Lives through all scenes. Created from code - no scene setup needed.
//   - Escape opens the pause menu
//   - the settings: music volume, effects volume, fullscreen
//   - the menu and level music ("MenuMusic" and "LevelMusic" in Assets/Resources)
// ============================================================================
public class GameMenu : MonoBehaviour
{
    const string MusicKey = "MusicVolume";
    const string EffectsKey = "MasterVolume";   // VolumeSlider applies this at startup

    // The music volume (0..1). Others can read it; only this script changes it.
    public static float MusicVolume { get; private set; } = 1f;

    // The one GameMenu that exists.
    static GameMenu instance;

    // The music player, the open panel (null = closed), whether the game is paused,
    // the game speed before pausing, whether the skill tree was open last frame,
    // the player, and the player scripts switched off while a menu is open.
    MusicPlayer music;
    GameObject panel;
    bool paused;
    float timeScaleBefore = 1f;
    bool skillTreeWasOpen;
    PlayerHealth player;
    readonly List<Behaviour> frozen = new List<Behaviour>();

    // Unity runs this automatically after the first scene has loaded.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        MusicVolume = PlayerPrefs.GetFloat(MusicKey, 1f);

        GameObject go = new GameObject("GameMenu");
        // DontDestroyOnLoad keeps the object when a new scene is loaded.
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GameMenu>();
        instance.music = go.AddComponent<MusicPlayer>();

        // Be told about every later scene, and handle the current one now.
        SceneManager.sceneLoaded += instance.OnSceneLoaded;
        instance.OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

    // Reset the menu for the new scene and choose the music.
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Close();
        paused = false;
        AudioListener.pause = false;
        frozen.Clear();
        player = FindAnyObjectByType<PlayerHealth>();

        music.Play(scene.name == "MainMenu" ? "MenuMusic" : "LevelMusic", 1.5f);
    }

    // Static helpers so other scripts can control the music.
    public static void PlayMusic(string name, float seconds)
    {
        if (instance != null) instance.music.Play(name, seconds);
    }

    public static void StopMusic(float seconds)
    {
        if (instance != null) instance.music.Stop(seconds);
    }

    // The Options button in the main menu.
    public static void ShowSettings()
    {
        if (instance != null) instance.OpenPanel("SETTINGS");
    }

    // Check for the Escape key every frame.
    void Update()
    {
        // Silence when you die.
        if (player != null && player.IsDead) music.Stop(1f);

        if (!Input.GetKeyDown(KeyCode.Escape)) return;

        // Escape closes the pause menu, or the settings, or opens the pause menu.
        if (paused) Resume();
        else if (panel != null) Close();
        else if (CanPause()) Pause();
    }

    // Remembered one frame, so the Escape that closes the skill tree does not also pause.
    void LateUpdate()
    {
        skillTreeWasOpen = SkillTree.Current != null && SkillTree.Current.IsOpen;
    }

    // Not in the main menu, on the death or victory screen, or in a cutscene.
    // Is pausing allowed right now?
    bool CanPause()
    {
        if (player == null || player.IsDead || skillTreeWasOpen) return false;
        if (SceneManager.GetActiveScene().name == "MainMenu") return false;

        // 0.05 is the tiny freeze of a hit on the boss.
        return Time.timeScale == 1f || Time.timeScale == 0.05f;
    }

    // timeScale 0 stops everything that uses game time; pausing the AudioListener
    // stops the sounds (music ignores this).
    void Pause()
    {
        paused = true;
        timeScaleBefore = 1f;
        Time.timeScale = 0f;
        AudioListener.pause = true;

        HoldPlayer(player.GetComponent<PlayerMovement>());

        OpenPanel("PAUSED");
    }

    // So a click on a menu does not swing the sword or throw a fireball.
    // Switches off movement, sword and fireball so menu clicks do nothing in the game.
    public static void HoldPlayer(PlayerMovement movement)
    {
        if (instance == null || movement == null) return;

        instance.Freeze(movement);
        foreach (SwordAttack sword in movement.GetComponentsInChildren<SwordAttack>()) instance.Freeze(sword);
        foreach (FireballAttack fire in movement.GetComponentsInChildren<FireballAttack>()) instance.Freeze(fire);
    }

    public static void ReleasePlayer()
    {
        if (instance != null) instance.StartCoroutine(instance.Unfreeze());
    }

    // Switch one script off and remember it, so exactly these are switched on again.
    void Freeze(Behaviour part)
    {
        if (part == null || !part.enabled) return;
        part.enabled = false;
        frozen.Add(part);
    }

    // Undo everything Pause did.
    void Resume()
    {
        paused = false;
        Close();
        Time.timeScale = timeScaleBefore;
        AudioListener.pause = false;
        StartCoroutine(Unfreeze());
    }

    // One frame later, so the click on RESUME is not an attack.
    // A coroutine that waits one frame first.
    IEnumerator Unfreeze()
    {
        yield return null;
        if (paused) yield break;

        foreach (Behaviour part in frozen)
            if (part != null) part.enabled = true;
        frozen.Clear();
    }

    // Destroy the panel and write the settings to disk.
    void Close()
    {
        if (panel == null) return;
        Destroy(panel);
        panel = null;
        PlayerPrefs.Save();
    }

    // ------------------------------------------------------------------------
    // THE PANEL
    // ------------------------------------------------------------------------

    // Builds the whole settings / pause window from code. title is its heading.
    void OpenPanel(string title)
    {
        Close();

        if (EventSystem.current == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        // A new Canvas on top of everything (order 2000).
        panel = new GameObject("MenuPanel", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = panel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 2000;

        CanvasScaler scaler = panel.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 1f;

        // A dark see-through background over the whole screen.
        RectTransform shade = NewImage("Shade", panel.transform, new Color(0f, 0f, 0f, 0.88f));
        Stretch(shade, Vector2.zero, Vector2.one);

        Label(shade, title, 64, 260f);

        // Sliders. "value => { ... }" is the function called when the slider is moved.
        Label(shade, "Music", 28, 170f);
        NewSlider(shade, 130f, MusicVolume, value =>
        {
            MusicVolume = value;
            PlayerPrefs.SetFloat(MusicKey, value);
        });

        Label(shade, "Effects", 28, 70f);
        NewSlider(shade, 30f, AudioListener.volume, value =>
        {
            AudioListener.volume = value;
            PlayerPrefs.SetFloat(EffectsKey, value);
        });

        // The fullscreen button changes its own caption when clicked.
        Text fullscreen = null;
        bool wanted = Screen.fullScreen;
        fullscreen = Button(shade, FullscreenCaption(wanted), -50f, () =>
        {
            wanted = !wanted;
            Screen.fullScreen = wanted;     // only visible in a built game
            fullscreen.text = FullscreenCaption(wanted);
        });

        // Different buttons for the pause menu and the main menu settings.
        if (paused)
        {
            Button(shade, "RESUME", -130f, Resume);
            Button(shade, "MAIN MENU", -210f, () => SceneManager.LoadScene("MainMenu"));
            Button(shade, "QUIT GAME", -290f, Quit);
        }
        else
        {
            Button(shade, "BACK", -150f, Close);
        }
    }

    // Chooses the button text for on / off.
    static string FullscreenCaption(bool on) => on ? "FULLSCREEN: ON" : "FULLSCREEN: OFF";

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // Helper: a white text at height y (0 = middle of the screen).
    static void Label(Transform parent, string caption, int size, float y)
    {
        RectTransform rect = GameFlow.AddText(parent, caption, size, Color.white).rectTransform;
        Place(rect, y, new Vector2(600f, size + 20f));
    }

    // Helper: a button at height y; returns its text.
    static Text Button(Transform parent, string caption, float y, UnityEngine.Events.UnityAction onClick)
    {
        GameFlow.AddButton(parent, caption, onClick);

        RectTransform rect = (RectTransform)parent.GetChild(parent.childCount - 1);
        Place(rect, y, new Vector2(340f, 64f));
        return rect.GetComponentInChildren<Text>();
    }

    // Builds a slider out of three images: the background, the filled part and the handle.
    static void NewSlider(Transform parent, float y, float value, UnityEngine.Events.UnityAction<float> onChange)
    {
        RectTransform back = NewImage("Slider", parent, new Color(0.25f, 0.25f, 0.25f));
        Place(back, y, new Vector2(400f, 18f));

        RectTransform fill = NewImage("Fill", back, new Color(0.9f, 0.6f, 0.2f));
        Stretch(fill, Vector2.zero, Vector2.one);

        RectTransform handle = NewImage("Handle", back, Color.white);
        handle.sizeDelta = new Vector2(22f, 18f);

        // The Slider component moves the fill and the handle for us.
        Slider slider = back.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.value = value;
        slider.onValueChanged.AddListener(onChange);
    }

    // Helper: a plain coloured rectangle.
    static RectTransform NewImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        return (RectTransform)go.transform;
    }

    // Helper: stretch a UI element between two anchor points.
    static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.sizeDelta = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;
    }

    // Helper: centre an element at height y with the given size.
    static void Place(RectTransform rect, float y, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = new Vector2(0f, y);
    }
}
