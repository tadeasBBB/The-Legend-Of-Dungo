using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Runs the main menu: Start, Continue, Options and Quit.
public class MainMenu : MonoBehaviour
{
    // [SerializeField] shows a private field in the Inspector so it can be assigned.
    [SerializeField] Button playButton;
    [SerializeField] Button optionsButton;
    [SerializeField] Button quitButton;
    // Name of the scene a new game starts in.
    [SerializeField] string gameScene = "SampleScene";
    [Tooltip("Optional: panel shown/hidden by the Options button.")]
    [SerializeField] GameObject optionsPanel;

    // Awake runs when the menu scene loads.
    void Awake()
    {
        // Connect each button to the method it should call when clicked.
        if (playButton) playButton.onClick.AddListener(Play);
        if (optionsButton) optionsButton.onClick.AddListener(ToggleOptions);
        if (quitButton) quitButton.onClick.AddListener(Quit);
        if (optionsPanel) optionsPanel.SetActive(false);
        FillScreen();
        if (GameFlow.HasSave) AddContinueButton();
    }

    // Continue takes the Start button's place and the other buttons move down.
    // The picture is in Assets/Resources.
    void AddContinueButton()
    {
        if (!playButton) return;

        // Make a copy of the Start button, so Continue looks and behaves the same.
        Button button = Instantiate(playButton, playButton.transform.parent);
        button.name = "Continue";
        // Give it the CONTINUE picture from the Resources folder.
        button.image.sprite = Resources.Load<Sprite>("ContinueButton");
        // Throw away the copied click actions (Start a new game) and add Continue instead.
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(GameFlow.Continue);
        // Order among the UI objects decides drawing and click order.
        button.transform.SetSiblingIndex(playButton.transform.GetSiblingIndex());

        MoveDown(playButton, 92f);
        MoveDown(optionsButton, 38f);
        MoveDown(quitButton, 24f);

        // The Options picture has empty space on top: don't let it catch Start's clicks.
        if (optionsButton) optionsButton.image.raycastPadding = new Vector4(0f, 0f, 0f, 40f);
    }

    // Moves a button down. anchoredPosition is the position of a UI element.
    static void MoveDown(Button button, float distance)
    {
        if (button) ((RectTransform)button.transform).anchoredPosition += Vector2.down * distance;
    }

    // Makes the menu picture fill any window size, with the buttons scaling along.
    void FillScreen()
    {
        // The big background picture of the menu.
        RawImage picture = FindAnyObjectByType<RawImage>();
        if (picture == null) return;

        RectTransform rect = picture.rectTransform;
        // The size the picture really has on screen, and how far it is off centre.
        Vector2 designSize = Vector2.Scale(rect.rect.size, rect.localScale);
        Vector2 shift = rect.anchoredPosition;

        // Make the whole UI scale with the window height.
        if (picture.canvas.TryGetComponent(out CanvasScaler scaler))
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = designSize;
            scaler.matchWidthOrHeight = 1f;
        }

        // The picture was a bit off centre: move the buttons so they stay on the same spot of it.
        // "foreach" over a small list of the three buttons.
        foreach (Button button in new[] { playButton, optionsButton, quitButton })
            if (button) ((RectTransform)button.transform).anchoredPosition -= shift;

        // Stretch the picture over the whole screen.
        rect.localScale = Vector3.one;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    // A new game: the old save is erased.
    public void Play()
    {
        GameFlow.DeleteSave();
        SceneManager.LoadScene(gameScene);
    }

    // The same settings as in the pause menu (built by GameMenu).
    public void ToggleOptions() => GameMenu.ShowSettings();

    public void Quit()
    {
// In the Editor, Quit stops Play mode; in the built game it closes the program.
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
