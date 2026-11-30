using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// ============================================================================
// GameFlow
// Level order, the Restart button and keeping progress between levels.
// Created from code - no scene setup needed.
//   Level1: all enemies killed                          -> Level2
//   Level2: all enemies killed, then open ENDLEVELDOOR  -> ENDLEVEL
//   ENDLEVEL: the final boss fight (EndBossFight)
// Progress is saved only when a level is COMPLETED, so restarting a level gives
// you exactly what you had when you entered it. The save is also written to disk,
// for the Continue button in the main menu.
// ============================================================================
public class GameFlow : MonoBehaviour
{
    // Name of the door in Level2 that leads to ENDLEVEL.
    const string EndDoorName = "ENDLEVELDOOR";

    // The name under which the save is stored in PlayerPrefs (small storage on disk).
    const string SaveKey = "SavedGame";

    [System.Serializable]   // so JsonUtility can write it to disk
    // Everything that is carried from one level to the next.
    class Progress
    {
        public string scene;   // the level to continue from
        // level, XP, unspent skill points and XP needed for the next level.
        public int level, xp, skillPoints, xpToNextLevel;
        // How many ranks you bought of each of the 9 skills.
        public int[] ranks;
    }

    // The progress in memory. "static" = it survives loading a new scene.
    // null means "new game".
    static Progress saved;

    // Unity runs this automatically when the game starts, before the first scene.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        saved = null;
        // Remove first, then add: this way the method can never be subscribed twice.
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // Runs every time any scene has loaded.
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Time.timeScale = 1f;   // the victory screen pauses the game

        if (scene.name == "MainMenu")
        {
            saved = null;   // new game
            // Also show Bob's intro again in a new game.
            EndBossFight.introSeen = false;
            return;
        }

        // Every playable scene gets a skill tree, created from code.
        new GameObject("SkillTree").AddComponent<SkillTree>();

        // The title card and, in the levels, the enemy counter.
        LevelUI.Show(scene.name);

        // Levels get this script (to watch for completion); the last scene gets the boss fight.
        if (scene.name == "Level1" || scene.name == "Level2")
            new GameObject("GameFlow").AddComponent<GameFlow>();
        else if (scene.name == "ENDLEVEL")
            new GameObject("EndBossFight").AddComponent<EndBossFight>();
    }

    // ------------------------------------------------------------------------
    // LEVEL COMPLETION
    // ------------------------------------------------------------------------

    // A coroutine: it waits until the level is finished, then loads the next one.
    IEnumerator Start()
    {
        bool isLevel2 = SceneManager.GetActiveScene().name == "Level2";
        Door endDoor = null;

        // Level2 is finished by opening one special door.
        if (isLevel2)
        {
            // Find the door by its name in the scene.
            GameObject door = GameObject.Find(EndDoorName);
            if (door != null) endDoor = door.GetComponent<Door>();

            if (endDoor == null)
            {
                Debug.LogWarning("GameFlow: no Door named " + EndDoorName + " in Level2.");
                yield break;
            }

            // The door itself now refuses to open while an enemy is alive.
            endDoor.requireNoEnemies = true;

            // Wait one frame at a time until it is open.
            while (!endDoor.IsOpen)
                yield return null;

            // Let the door finish swinging.
            yield return new WaitForSeconds(endDoor.swingDuration + 0.3f);
        }
        else
        {
            // Wait until there have been enemies, so an empty level is not "won".
            // FindAnyObjectByType returns null when no Enemy exists.
            while (FindAnyObjectByType<Enemy>() == null)
                yield return null;

            // Check four times a second until the last enemy is dead.
            while (FindAnyObjectByType<Enemy>() != null)
                yield return new WaitForSeconds(0.25f);

            yield return new WaitForSeconds(1.5f);
        }

        // If the player died at the same moment, do not continue to the next level.
        PlayerHealth health = FindAnyObjectByType<PlayerHealth>();
        if (health != null && health.IsDead)
            yield break;

        // Save first, then load.
        string next = isLevel2 ? "ENDLEVEL" : "Level2";
        Save(next);
        SceneManager.LoadScene(next);
    }

    // ------------------------------------------------------------------------
    // PROGRESS
    // ------------------------------------------------------------------------

    // Small helper: finds a component even on switched-off objects.
    static T Find<T>() where T : Object => FindAnyObjectByType<T>(FindObjectsInactive.Include);

    // Remembers the player's progress, in memory and on disk.
    public static void Save(string nextScene)
    {
        PlayerProgression progression = Find<PlayerProgression>();
        if (progression == null)
        {
            Debug.LogWarning("GameFlow: no PlayerProgression, progress not saved.");
            return;
        }

        // The skill tree of the current level (may not exist).
        SkillTree skills = SkillTree.Current;

        // Fill a new Progress object. "saved?.ranks" = keep the old ranks if there is no
        // skill tree (?. avoids an error when saved is null).
        saved = new Progress
        {
            scene = nextScene,
            level = progression.level,
            xp = progression.currentXP,
            skillPoints = progression.skillPoints,
            xpToNextLevel = progression.xpToNextLevel,
            ranks = skills != null ? skills.CopyRanks() : saved?.ranks
        };

        // JsonUtility turns the object into a text, which PlayerPrefs can store.
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(saved));
        PlayerPrefs.Save();
    }

    // True if there is a save on disk (the menu then shows Continue).
    public static bool HasSave => PlayerPrefs.HasKey(SaveKey);

    // Loads the level you reached, with your level, XP and skills.
    public static void Continue()
    {
        // Turn the stored text back into a Progress object.
        saved = JsonUtility.FromJson<Progress>(PlayerPrefs.GetString(SaveKey));
        SceneManager.LoadScene(saved.scene);
    }

    // Removes the save on disk (new game, or the game is beaten).
    public static void DeleteSave()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
    }

    // Called by PlayerProgression.Start. False = new game, keep the defaults.
    public static bool TryRestore(PlayerProgression progression)
    {
        if (saved == null) return false;

        // Copy the saved numbers onto the player.
        progression.level = saved.level;
        progression.currentXP = saved.xp;
        progression.skillPoints = saved.skillPoints;
        progression.xpToNextLevel = saved.xpToNextLevel;
        return true;
    }

    // Called by SkillTree.Start.
    public static void RestoreRanks(int[] ranks)
    {
        // Copy the saved skill ranks into the skill tree's array.
        saved?.ranks?.CopyTo(ranks, 0);
    }

    // ------------------------------------------------------------------------
    // DEATH SCREEN
    // ------------------------------------------------------------------------

    // Shows the "you died" screen and adds its two buttons.
    public static void ShowDeathScreen(GameObject screen)
    {
        // Some scenes point at the screen inside the Canvas prefab FILE, which is
        // never visible. Make a real copy and show only the death screen in it.
        // scene.IsValid() is false for an object that only exists in a prefab file.
        if (!screen.scene.IsValid())
        {
            GameObject canvasCopy = Instantiate(screen.transform.root.gameObject);
            Transform copy = null;

            // Go through all children of the Canvas and switch on only the death screen.
            foreach (Transform child in canvasCopy.transform)
            {
                child.gameObject.SetActive(child.name == screen.name);
                if (child.name == screen.name) copy = child;
            }

            if (copy == null)
            {
                Debug.LogWarning("GameFlow: death screen not found in its Canvas.");
                return;
            }

            screen = copy.gameObject;
        }

        // Make it visible.
        screen.SetActive(true);

        // Buttons need a raycaster on the Canvas and an EventSystem in the scene.
        Canvas canvas = screen.GetComponentInParent<Canvas>();
        if (canvas != null && canvas.GetComponent<GraphicRaycaster>() == null)
            canvas.gameObject.AddComponent<GraphicRaycaster>();

        // Reloads only the current level.
        AddButton(screen.transform, "RESTART",
            // () => ... is a small unnamed function, run when the button is clicked.
            () => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex));

        AddButton(screen.transform, "MAIN MENU", () => SceneManager.LoadScene("MainMenu"));
        // The button just added is the last child; move it down.
        RectTransform menu = (RectTransform)screen.transform.GetChild(screen.transform.childCount - 1);
        menu.anchoredPosition = new Vector2(0f, -75f);   // below RESTART
    }

    // Builds a simple grey button with a caption, from code. Also used by other menus.
    public static void AddButton(Transform parent, string caption, UnityEngine.Events.UnityAction onClick)
    {
        // Without an EventSystem, UI clicks are not detected.
        if (EventSystem.current == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        GameObject button = new GameObject(caption, typeof(Image), typeof(Button));
        button.transform.SetParent(parent, false);

        // Position: horizontally centred, at 30% of the height, size 220 x 60.
        RectTransform rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.3f);
        rect.sizeDelta = new Vector2(220f, 60f);

        button.GetComponent<Image>().color = new Color(0.85f, 0.85f, 0.85f, 1f);

        button.GetComponent<Button>().onClick.AddListener(onClick);
        AddText(button.transform, caption, 32, Color.black);
    }

    // A text that fills its parent.
    // Creates a centred text and returns it so the caller can change it.
    public static Text AddText(Transform parent, string caption, int size, Color color)
    {
        GameObject label = new GameObject("Label", typeof(Text));
        label.transform.SetParent(parent, false);

        RectTransform labelRect = (RectTransform)label.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.sizeDelta = Vector2.zero;

        Text text = label.GetComponent<Text>();
        text.text = caption;
        // The font that is built into Unity.
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        return text;
    }
}
