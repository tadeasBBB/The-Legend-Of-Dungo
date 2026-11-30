
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Opens and closes a skill tree panel and fills in the level and XP texts.
// NOTE: the game's skill screen is built by SkillTree.cs; this is a simpler script.
public class SkillTreeUI : MonoBehaviour
{
    [Header("References")]
    // Where the numbers come from.
    public PlayerProgression progression;

    [Header("Skill Tree")]
    public GameObject skillTreePanel;

    [Header("Top Right HUD")]
    public TMP_Text levelText;
    public TMP_Text skillPointsText;
    public TMP_Text xpText;
    public Image xpFill;

    // Whether the panel is currently open.
    private bool isOpen;

    void Start()
    {
        // Make sure the menu starts closed.
        if (skillTreePanel != null)
            skillTreePanel.SetActive(false);

        isOpen = false;

        UpdateUI();
    }

    // Subscribe: UpdateUI is called automatically whenever level or XP change.
    void OnEnable()
    {
        if (progression != null)
            progression.OnProgressionChanged += UpdateUI;
    }

    // Unsubscribe again, so a disabled object is not called.
    void OnDisable()
    {
        if (progression != null)
            progression.OnProgressionChanged -= UpdateUI;
    }

    // Check the keyboard every frame.
    void Update()
    {
        // TAB opens and closes the skill tree.
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            ToggleSkillTree();
        }

        // ESC closes the skill tree.
        if (Input.GetKeyDown(KeyCode.Escape) && isOpen)
        {
            CloseSkillTree();
        }
    }

    public void ToggleSkillTree()
    {
        if (isOpen)
            CloseSkillTree();
        else
            OpenSkillTree();
    }

    // Show the panel.
    public void OpenSkillTree()
    {
        isOpen = true;

        if (skillTreePanel != null)
            skillTreePanel.SetActive(true);
    }

    public void CloseSkillTree()
    {
        isOpen = false;

        if (skillTreePanel != null)
            skillTreePanel.SetActive(false);
    }

    // Copy the current numbers into the texts and the XP bar.
    public void UpdateUI()
    {
        if (progression == null)
            return;

        if (levelText != null)
            levelText.text = "LEVEL " + progression.level;

        if (skillPointsText != null)
            skillPointsText.text =
                "Skill Points: " + progression.skillPoints;

        if (xpText != null)
            xpText.text =
                progression.currentXP + " / " +
                progression.xpToNextLevel + " XP";

        if (xpFill != null)
        {
            // fillAmount is 0..1: the filled part of the bar. (float) avoids whole-number
            // division, which would always give 0.
            xpFill.fillAmount =
                (float)progression.currentXP /
                progression.xpToNextLevel;
        }
    }
}
