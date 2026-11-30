
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Names of the nine skills. The order matters: the number of each one is used as
// the array index, three per branch.
public enum SkillID
{
    FireballSize,
    FireballDamage,
    FireballCooldown,

    SwordDamage,
    SwordRange,
    SwordKnockback,

    DashDuration,
    DashKnockback,
    DashCooldown
}

// Goes on each skill button and says which skill that button is.
// SkillTree.cs only reads skillID; the methods below belong to the old
// SkillTreeManager.
public class SkillNodeUI : MonoBehaviour
{
    public SkillID skillID;

    private Button button;
    private TMP_Text label;
    private SkillTreeManager manager;

    // Called by SkillTreeManager to connect this button.
    public void Initialize(SkillTreeManager skillManager)
    {
        manager = skillManager;

        // Find the Button on this object, its parent or its children.
        button = GetComponent<Button>();

        if (button == null)
            button = GetComponentInParent<Button>();

        if (button == null)
            button = GetComponentInChildren<Button>(true);

        // Find the text label in the children.
        label = GetComponentInChildren<TMP_Text>(true);

        if (button == null)
        {
            Debug.LogError(
                "No Button found for skill: " + skillID, this);
        }
        else
        {
            // Remove before adding, so the click is never connected twice.
            button.onClick.RemoveListener(OnButtonClicked);
            button.onClick.AddListener(OnButtonClicked);
        }

        if (label == null)
        {
            Debug.LogWarning(
                "No TMP_Text found for skill: " + skillID, this);
        }

        Refresh();
    }

    // Runs when the button is clicked.
    private void OnButtonClicked()
    {
        Debug.Log("Skill button clicked: " + skillID);

        if (manager == null)
        {
            Debug.LogError("SkillTreeManager is missing!", this);
            return;
        }

        manager.TryPurchase(skillID);
    }

    // Shows locked, maxed or the current rank and cost.
    public void Refresh()
    {
        if (manager == null)
            return;

        int rank = manager.GetRank(skillID);
        int maxRank = manager.GetMaxRank(skillID);

        bool unlocked = manager.IsUnlocked(skillID);

        if (label != null)
        {
            if (!unlocked)
            {
                label.text = GetDisplayName() + "\nLOCKED";
            }
            else if (rank >= maxRank)
            {
                label.text = GetDisplayName() +
                    "\nMAX (" + rank + "/" + maxRank + ")";
            }
            else
            {
                label.text = GetDisplayName() +
                    "\n(" + rank + "/" + maxRank + ")" +
                    "\nCost: 1 SP";
            }
        }

        if (button != null)
        {
            button.interactable =
                unlocked &&
                rank < maxRank &&
                manager.HasSkillPoints();
        }
    }

    // The text for each skill (old values).
    private string GetDisplayName()
    {
        switch (skillID)
        {
            case SkillID.FireballSize:
                return "FIREBALL\n10% larger";

            case SkillID.FireballDamage:
                return "Fireball\n+1 damage";

            case SkillID.FireballCooldown:
                return "Fireball\n0.5 sec less cooldown";

            case SkillID.SwordDamage:
                return "SWORD\n+1 damage";

            case SkillID.SwordRange:
                return "Sword\n10% more reach";

            case SkillID.SwordKnockback:
                return "Sword\n10% more knockback";

            case SkillID.DashDuration:
                return "DASH\n10% longer";

            case SkillID.DashKnockback:
                return "Dash\n10% more knockback";

            case SkillID.DashCooldown:
                return "Dash\n10% less cooldown";
        }

        return skillID.ToString();
    }
}
