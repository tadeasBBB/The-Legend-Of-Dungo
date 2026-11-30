
using UnityEngine;

// The FIRST version of the skill tree. SkillTree.cs replaces it and switches this
// one off when a level starts, so these numbers have no effect in the game.
public class SkillTreeManager : MonoBehaviour
{
    [Header("References")]
    public PlayerProgression progression;
    public GameObject skillTreePanel;

    [Header("Player abilities")]
    public PlayerMovement playerMovement;
    public FireballAttack fireballAttack;
    public Fireball fireballPrefab;
    public BoxCollider2D swordHitbox;

    [Header("Fireball balance")]
    public int baseFireballDamage = 1;
    public float baseExplosionRadius = 1.8f;
    public float fireballDamagePerRank = 1f;
    public float fireballSizePerRank = 0.10f;
    public float fireballCooldownReduction = 0.5f;

    [Header("Sword balance")]
    public int baseSwordDamage = 1;
    public int swordDamagePerRank = 1;
    public float swordRangePerRank = 0.10f;

    [Header("Dash balance")]
    public float dashDurationPerRank = 0.10f;
    public float dashCooldownReductionPerRank = 0.10f;

    // Ranks of the 9 skills.
    private int[] ranks = new int[9];
    private SkillNodeUI[] nodes;

    private Vector2 originalSwordColliderSize;

    // Awake: find the progression script.
    private void Awake()
    {
        if (progression == null)
        {
            progression = FindFirstObjectByType<PlayerProgression>();
        }
    }

    // Subscribe to changes while enabled, unsubscribe when disabled.
    private void OnEnable()
    {
        if (progression != null)
        {
            progression.OnProgressionChanged += RefreshAll;
        }
    }

    private void OnDisable()
    {
        if (progression != null)
        {
            progression.OnProgressionChanged -= RefreshAll;
        }
    }

    // Check the references, connect the buttons and apply the upgrades.
    private void Start()
    {
        if (progression == null)
        {
            Debug.LogError("PlayerProgression is missing!", this);
            return;
        }

        if (skillTreePanel == null)
        {
            Debug.LogError("Skill Tree Panel is missing!", this);
            return;
        }

        nodes = skillTreePanel.GetComponentsInChildren<SkillNodeUI>(true);

        foreach (SkillNodeUI node in nodes)
        {
            if (node != null)
            {
                node.Initialize(this);
            }
        }

        if (swordHitbox != null)
        {
            originalSwordColliderSize = swordHitbox.size;
        }

        GameFlow.RestoreRanks(ranks);   // skills bought in earlier levels
        ApplyAllUpgrades();
        RefreshAll();
    }

    public int[] CopyRanks() => (int[])ranks.Clone();

    // Rank of one skill.
    public int GetRank(SkillID id)
    {
        return ranks[(int)id];
    }

    // How many ranks a skill has in this old version.
    public int GetMaxRank(SkillID id)
    {
        switch (id)
        {
            // "case" labels stacked together share the same result.
            case SkillID.FireballSize:
            case SkillID.FireballDamage:
            case SkillID.SwordDamage:
            case SkillID.SwordRange:
            case SkillID.DashDuration:
                return 4;

            default:
                return 3;
        }
    }

    public bool HasSkillPoints()
    {
        return progression != null &&
               progression.skillPoints > 0;
    }

    // Sequential skill unlocking.
    // A skill needs at least one rank in the one before it in its branch.
    public bool IsUnlocked(SkillID id)
    {
        switch (id)
        {
            // Main skills are always unlocked.
            case SkillID.FireballSize:
            case SkillID.SwordDamage:
            case SkillID.DashDuration:
                return true;

            // Fireball branch.
            case SkillID.FireballDamage:
                return GetRank(SkillID.FireballSize) > 0;

            case SkillID.FireballCooldown:
                return GetRank(SkillID.FireballDamage) > 0;

            // Sword branch.
            case SkillID.SwordRange:
                return GetRank(SkillID.SwordDamage) > 0;

            case SkillID.SwordKnockback:
                return GetRank(SkillID.SwordRange) > 0;

            // Dash branch.
            case SkillID.DashKnockback:
                return GetRank(SkillID.DashDuration) > 0;

            case SkillID.DashCooldown:
                return GetRank(SkillID.DashKnockback) > 0;
        }

        return false;
    }

    // Checks all conditions, then spends a point.
    public void TryPurchase(SkillID id)
    {
        Debug.Log("Trying to purchase: " + id);

        if (!IsUnlocked(id))
            return;

        if (GetRank(id) >= GetMaxRank(id))
            return;

        if (progression == null)
            return;

        if (!progression.TrySpendSkillPoint())
            return;

        ranks[(int)id]++;

        ApplyAllUpgrades();

        Debug.Log(id + " upgraded to rank " + GetRank(id));

        RefreshAll();
    }

    // Turns the ranks into numbers on fireball, sword and dash.
    private void ApplyAllUpgrades()
    {
        // FIREBALL
        if (fireballPrefab != null)
        {
            fireballPrefab.damage =
                baseFireballDamage +
                // RoundToInt turns a decimal number into a whole number.
                Mathf.RoundToInt(
                    GetRank(SkillID.FireballDamage) *
                    fireballDamagePerRank
                );

            fireballPrefab.explosionRadius =
                baseExplosionRadius *
                (1f + GetRank(SkillID.FireballSize) *
                fireballSizePerRank);
        }

        if (fireballAttack != null)
        {
            fireballAttack.cooldown = Mathf.Max(
                3f,
                fireballAttack.baseCooldown -
                GetRank(SkillID.FireballCooldown) *
                fireballCooldownReduction
            );
        }

        // SWORD RANGE
        if (swordHitbox != null)
        {
            swordHitbox.size = new Vector2(
                originalSwordColliderSize.x,
                originalSwordColliderSize.y *
                (1f + GetRank(SkillID.SwordRange) *
                swordRangePerRank)
            );
        }

        // SWORD DAMAGE
        SwordHitbox sword = swordHitbox != null
            ? swordHitbox.GetComponent<SwordHitbox>()
            : null;

        if (sword != null)
        {
            sword.damage =
                baseSwordDamage +
                GetRank(SkillID.SwordDamage) *
                swordDamagePerRank;
        }

        // DASH
        if (playerMovement != null)
        {
            playerMovement.dashDuration =
                playerMovement.baseDashDuration *
                (1f + GetRank(SkillID.DashDuration) *
                dashDurationPerRank);

            playerMovement.dashCooldown = Mathf.Max(
                0.2f,
                playerMovement.baseDashCooldown *
                (1f - GetRank(SkillID.DashCooldown) *
                dashCooldownReductionPerRank)
            );
        }
    }

    // Redraw all skill buttons.
    public void RefreshAll()
    {
        if (nodes == null)
            return;

        foreach (SkillNodeUI node in nodes)
        {
            if (node != null)
            {
                node.Refresh();
            }
        }
    }
}
