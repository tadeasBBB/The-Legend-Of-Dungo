
using UnityEngine;
// System is needed for "Action", the type of the event below.
using System;

// Keeps track of the player's level, experience points (XP) and skill points.
public class PlayerProgression : MonoBehaviour
{
    [Header("Progression")]
    // Current level (starts at 1).
    public int level = 1;
    // XP collected toward the next level.
    public int currentXP = 0;
    // Points that can be spent in the skill tree.
    public int skillPoints = 0;

    // XP needed for the next level. The value here is replaced in Start.
    public int xpToNextLevel = 100;

    // One point to start, then one per level. Max level buys every skill.
    const int StartingPoints = 1;
    // Max level = number of points needed for every skill (18).
    public const int MaxLevel = SkillTree.PointsForEverything;

    // The XP of ALL enemies placed in the levels, so you only reach max level by
    // killing every one of them. Change this if you add or remove enemies!
    //   SampleScene: 10 enemies                        = 100
    //   Level1:      32 enemies + 9 bowmen             = 410
    //   Level2:      26 enemies + 17 bowmen + 11 tanks = 705   (tank = 25, others = 10)
    const int TotalEnemyXp = 1215;

    // XP needed to get from this level to the next. All together = TotalEnemyXp.
    static int XpForLevel(int level) =>
        TotalEnemyXp * level / (MaxLevel - 1) - TotalEnemyXp * (level - 1) / (MaxLevel - 1);

    // Other scripts can subscribe to be told when any of these numbers change.
    public event Action OnProgressionChanged;

    // Start runs once before the first frame.
    void Start()
    {
        // Coming from a finished level: keep that progress.
        if (!GameFlow.TryRestore(this))
        {
            // A new game.
            skillPoints = StartingPoints;
        }

        // Always calculate the requirement from the level, for new and restored games.
        xpToNextLevel = XpForLevel(level);

        // ?. means: only call it if somebody has subscribed.
        OnProgressionChanged?.Invoke();
    }

    // Award XP to the player.
    public void AddXP(int amount)
    {
        if (amount <= 0)
            // Ignore zero or negative rewards (boss minions give 0).
            return;

        currentXP += amount;

        // Handle multiple level-ups.
        // A "while" and not "if": one big reward can give several levels at once.
        // Leftover XP carries over to the next level.
        while (level < MaxLevel && currentXP >= xpToNextLevel)
        {
            currentXP -= xpToNextLevel;

            level++;
            skillPoints++;
            xpToNextLevel = XpForLevel(level);

            Debug.Log("Level up! New level: " + level);
            Debug.Log("Skill points: " + skillPoints);
        }

        // At max level there is nothing left to collect.
        if (level >= MaxLevel)
            currentXP = 0;

        OnProgressionChanged?.Invoke();
    }

    // Spend one skill point.
    // Returns true if a point was available and has been taken.
    public bool TrySpendSkillPoint()
    {
        if (skillPoints <= 0)
            return false;

        skillPoints--;

        OnProgressionChanged?.Invoke();

        return true;
    }
}
