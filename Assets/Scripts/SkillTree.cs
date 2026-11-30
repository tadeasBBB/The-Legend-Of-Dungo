using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// ============================================================================
// SkillTree
// The skill tree of every level. Created from code by GameFlow - no scene setup.
// The look is in Assets/Resources: SkillTreePanel and ProgressionHUD (prefabs).
//   - TAB opens and closes it (the game stops while it is open)
//   - 3 branches with 3 skills, each skill has 2 ranks (18 points = everything)
//   - the next skill in a branch needs 1 rank in the one above it
// Change the strength of the skills in the numbers below.
// ============================================================================
public class SkillTree : MonoBehaviour
{
    // Each skill can be bought twice; there are 9 skills.
    const int MaxRank = 2;
    const int Skills = 9;
    public const int PointsForEverything = Skills * MaxRank;

    // How much one rank of each skill improves things.
    const float FireballSizePerRank = 0.2f;
    const float FireballCooldownPerRank = 1f;      // seconds
    const float SwordReachPerRank = 0.15f;
    const float SwordPushPerRank = 6f;             // speed enemies are pushed with
    const float DashDurationPerRank = 0.15f;
    const float DashPushPerRank = 0.3f;
    const float DashCooldownPerRank = 0.15f;

    // Button texts, same order as SkillID.
    static readonly string[] Names =
    {
        "FIREBALL\n20% larger", "Fireball\n+1 damage", "Fireball\n1 sec less cooldown",
        "SWORD\n+1 damage", "Sword\n15% more reach", "Sword\nmore knockback",
        "DASH\n15% longer", "Dash\n30% more knockback", "Dash\n15% less cooldown"
    };

    // The skill tree of the current level, and whether its window is open.
    public static SkillTree Current { get; private set; }
    public bool IsOpen => panel != null && panel.activeSelf;

    // Bought ranks of each skill (index = SkillID number).
    readonly int[] ranks = new int[Skills];

    // The player's abilities that skills change.
    PlayerMovement movement;
    FireballAttack fireball;
    SwordHitbox sword;
    BoxCollider2D swordBox;
    Vector2 swordSize;
    PlayerProgression progression;

    // The window, its buttons and the texts of the display in the corner.
    GameObject panel;
    SkillNodeUI[] nodes;
    TMP_Text levelText, pointsText, xpText;
    Image xpFill;
    Text message;
    // Skill points seen last frame (to notice new ones) and when the message ends.
    int pointsBefore = -1;
    float messageUntil;

    // Returns a copy, so saving cannot be changed afterwards by accident.
    public int[] CopyRanks() => (int[])ranks.Clone();

    // Awake finds the player and abilities.
    void Awake()
    {
        Current = this;
        HideOldSkillTree();

        movement = FindAnyObjectByType<PlayerMovement>();
        if (movement == null)
        {
            enabled = false;
            return;
        }

        fireball = movement.GetComponentInChildren<FireballAttack>(true);
        sword = movement.GetComponentInChildren<SwordHitbox>(true);
        // Remember the sword's original hitbox size, so upgrades are calculated from it.
        if (sword != null && sword.TryGetComponent(out swordBox)) swordSize = swordBox.size;
        progression = FindAnyObjectByType<PlayerProgression>();

        // SampleScene has no XP system on its player yet.
        if (progression == null) progression = movement.gameObject.AddComponent<PlayerProgression>();
    }

    // The first version of the skill tree is still in Level1: switch it off.
    // Switches off the older skill tree scripts, if a scene still has them.
    static void HideOldSkillTree()
    {
        foreach (SkillTreeUI old in FindObjectsByType<SkillTreeUI>(FindObjectsInactive.Include))
        {
            old.enabled = false;
            if (old.skillTreePanel != null) old.skillTreePanel.SetActive(false);
            if (old.xpText != null) old.xpText.transform.parent.gameObject.SetActive(false);
        }

        foreach (SkillTreeManager old in FindObjectsByType<SkillTreeManager>(FindObjectsInactive.Include))
            old.enabled = false;
    }

    void Start()
    {
        if (movement == null) return;

        GameFlow.RestoreRanks(ranks);   // skills bought in earlier levels
        for (int i = 0; i < Skills; i++) ranks[i] = Mathf.Min(ranks[i], MaxRank);
        Apply();   // also resets the fireball prefab when nothing is bought

        if (progression != null) BuildScreen();
    }

    // Every frame: update the display and watch for TAB.
    void Update()
    {
        if (movement == null || progression == null) return;

        // Before the last fight you always have enough points for everything.
        if (pointsBefore < 0 && SceneManager.GetActiveScene().name == "ENDLEVEL")
        {
            int spent = 0;
            foreach (int rank in ranks) spent += rank;
            progression.skillPoints = Mathf.Max(progression.skillPoints, PointsForEverything - spent);
        }

        // More points than last frame means a new one was earned.
        if (pointsBefore >= 0 && progression.skillPoints > pointsBefore)
        {
            message.text = "New skill point!  Press TAB";
            messageUntil = Time.unscaledTime + 3f;
        }
        pointsBefore = progression.skillPoints;
        message.enabled = Time.unscaledTime < messageUntil;

        bool maxLevel = progression.level >= PlayerProgression.MaxLevel;
        levelText.text = "LEVEL " + progression.level;
        pointsText.text = "Skill Points: " + progression.skillPoints;
        xpText.text = maxLevel ? "MAX LEVEL" : progression.currentXP + " / " + progression.xpToNextLevel + " XP";
        xpFill.fillAmount = maxLevel ? 1f : (float)progression.currentXP / progression.xpToNextLevel;

        if (IsOpen)
        {
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Escape)) Close();
        }
        else if (Input.GetKeyDown(KeyCode.Tab) && CanOpen())
        {
            Open();
        }
    }

    // Not when dead, paused or in a cutscene. 0.05 is the tiny freeze of a boss hit.
    bool CanOpen() =>
        !movement.IsDead && movement.enabled && (Time.timeScale == 1f || Time.timeScale == 0.05f);

    void Open()
    {
        Time.timeScale = 0f;
        GameMenu.HoldPlayer(movement);   // a click here must not swing the sword
        panel.SetActive(true);
        Refresh();
    }

    void Close()
    {
        panel.SetActive(false);
        Time.timeScale = 1f;
        GameMenu.ReleasePlayer();
    }

    // ------------------------------------------------------------------------
    // SKILLS
    // ------------------------------------------------------------------------

    // (int) turns a SkillID into its number, which is the array index.
    int Rank(SkillID id) => ranks[(int)id];

    // The first skill of a branch is free to take, the others need the one above.
    // Skills come in rows of 3 (one branch each). % 3 == 0 is the first of a branch.
    bool IsUnlocked(int skill) => skill % 3 == 0 || ranks[skill - 1] > 0;

    // Spends a point and raises one skill.
    void Buy(int skill)
    {
        if (!IsUnlocked(skill) || ranks[skill] >= MaxRank) return;
        if (!progression.TrySpendSkillPoint()) return;

        ranks[skill]++;
        pointsBefore = progression.skillPoints;
        Apply();
        Refresh();
    }

    // Calculates all abilities from the ranks. Always from the base values, so calling
    // it again never stacks bonuses twice.
    void Apply()
    {
        if (fireball != null)
        {
            fireball.cooldown = fireball.baseCooldown - Rank(SkillID.FireballCooldown) * FireballCooldownPerRank;

            if (fireball.fireballPrefab != null)
            {
                // The prefab is changed, so every new fireball gets the stronger values.
                fireball.fireballPrefab.damage = 1 + Rank(SkillID.FireballDamage);
                fireball.fireballPrefab.explosionRadius =
                    1.8f * (1f + Rank(SkillID.FireballSize) * FireballSizePerRank);
            }
        }

        if (sword != null)
        {
            sword.damage = 1 + Rank(SkillID.SwordDamage);
            sword.pushSpeed = Rank(SkillID.SwordKnockback) * SwordPushPerRank;
        }

        if (swordBox != null)
            swordBox.size = new Vector2(swordSize.x,
                swordSize.y * (1f + Rank(SkillID.SwordRange) * SwordReachPerRank));

        movement.dashDuration = movement.baseDashDuration *
            (1f + Rank(SkillID.DashDuration) * DashDurationPerRank);
        movement.dashCooldown = movement.baseDashCooldown *
            (1f - Rank(SkillID.DashCooldown) * DashCooldownPerRank);
        movement.dashPushMultiplier = 1f + Rank(SkillID.DashKnockback) * DashPushPerRank;
    }

    // ------------------------------------------------------------------------
    // SCREEN
    // ------------------------------------------------------------------------

    // Creates the skill window and corner display from the prefabs in Resources.
    void BuildScreen()
    {
        if (EventSystem.current == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        // A canvas set up like the game's own (Canvas prefab).
        GameObject screen = new GameObject("SkillScreen", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        screen.transform.SetParent(transform, false);

        Canvas canvas = screen.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        CanvasScaler scaler = screen.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject hud = Instantiate(Resources.Load<GameObject>("ProgressionHUD"), screen.transform, false);
        hud.SetActive(true);

        foreach (TMP_Text text in hud.GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.name == "LevelText") levelText = text;
            else if (text.name == "SkillPointsText") pointsText = text;
            else if (text.name == "XPText") xpText = text;
        }

        foreach (Image image in hud.GetComponentsInChildren<Image>(true))
            if (image.name == "XPFill") xpFill = image;

        panel = Instantiate(Resources.Load<GameObject>("SkillTreePanel"), screen.transform, false);
        panel.SetActive(false);
        nodes = panel.GetComponentsInChildren<SkillNodeUI>(true);

        // Connect every skill button to Buy. "() => Buy(skill)" remembers which skill.
        foreach (SkillNodeUI node in nodes)
        {
            int skill = (int)node.skillID;
            node.GetComponent<Button>().onClick.AddListener(() => Buy(skill));
        }

        message = GameFlow.AddText(screen.transform, "", 45, new Color(1f, 0.85f, 0.2f));
        message.raycastTarget = false;
        message.rectTransform.anchorMin = new Vector2(0f, 0.8f);
        message.rectTransform.anchorMax = new Vector2(1f, 0.88f);
        message.enabled = false;
    }

    // Updates every button's text and whether it can be clicked.
    void Refresh()
    {
        foreach (SkillNodeUI node in nodes)
        {
            int skill = (int)node.skillID;
            int rank = ranks[skill];
            bool unlocked = IsUnlocked(skill);

            TMP_Text label = node.GetComponentInChildren<TMP_Text>(true);
            label.text = Names[skill] + (!unlocked ? "\nLOCKED"
                : rank >= MaxRank ? "\nMAX (" + rank + "/" + MaxRank + ")"
                : "\n(" + rank + "/" + MaxRank + ")\nCost: 1 SP");

            node.GetComponent<Button>().interactable =
                unlocked && rank < MaxRank && progression.skillPoints > 0;
        }
    }
}
