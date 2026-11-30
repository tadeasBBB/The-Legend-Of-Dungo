using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// ============================================================================
// EndBossFight
// Runs the boss fight in ENDLEVEL. Added by GameFlow - no scene setup needed.
//   1. walk through the arena door: it shuts and locks behind you
//   2. the camera shows the boss, he wakes up (and laughs), the health bar appears
//   3. hits freeze the game for a blink and show damage numbers;
//      sword and fireball upgrades count; a stunned boss takes double
//   4. each new phase: red light, a health potion, and the room joins in
//      (see EndBossHazards)
//   5. the boss explodes in slow motion -> victory screen with a rank
//
// Music: "BossNormal" and "FinalStageBoss" (phase 3) in Assets/Resources.
// ============================================================================
public class EndBossFight : MonoBehaviour
{
    // Name shown over the health bar, the save key for the best time, camera size,
    // and intro timing.
    const string BossName = "BOB";
    const string BestTimeKey = "BestBossTime";
    const float CameraSize = 8f;          // same view as Level2
    const float StepsPastDoor = 2.5f;     // how far inside before the door shuts
    const float CameraTime = 1.3f;

    // Boss health in percent taken away by one hit without any upgrades.
    const float SwordPercent = 1.25f / 0.85f;     // 68 sword hits
    const float DashPercent = 1f / 0.85f;
    const float FireballPercent = 5f / 0.85f;

    // The intro is shorter when you try again.
    public static bool introSeen;

    // The boss, its health, the UI, music, hazards, the path finding data, the door
    // position, whether a hit-freeze is running and the arena's spikes.
    Bosscript boss;
    BossHealth bossHealth;
    GameObject healthBar;
    Image redLight;
    MusicPlayer music;
    EndBossHazards hazards;
    NavMeshDataInstance navMesh;
    float doorY;
    float inside = 1f;
    bool freezing;
    readonly List<SpikeTrap> spikes = new List<SpikeTrap>();

    // Called right after the scene is loaded, before any Start().
    void Awake()
    {
        boss = FindAnyObjectByType<Bosscript>();
        if (boss == null)
        {
            Debug.LogWarning("EndBossFight: no boss in the scene.");
            enabled = false;
            return;
        }

        // This boss can die. This script removes him after the death show.
        bossHealth = boss.GetComponent<BossHealth>();
        if (bossHealth == null) bossHealth = boss.gameObject.AddComponent<BossHealth>();
        bossHealth.minHealth = 0f;
        bossHealth.deathDelay = 999f;
        // += subscribes: OnBossDamaged runs every time the boss is hurt.
        bossHealth.Damaged += OnBossDamaged;

        boss.phase3Damage = 2;
        // |= adds the Walls layer to the layers already set.
        boss.blockedLayers |= LayerMask.GetMask("Walls");   // no summons inside walls

        // Extra moves that only this fight has.
        boss.useSwipe = true;
        boss.tripleChargeInPhase3 = true;
        boss.bouldersDeflectable = true;
        boss.unlitWarnings = true;

        BossHealthBarVisual bar = FindAnyObjectByType<BossHealthBarVisual>(FindObjectsInactive.Include);
        if (bar != null)
        {
            bar.bossHealth = bossHealth;
            healthBar = bar.gameObject;
            AddBossName(healthBar.transform);
            healthBar.SetActive(false);
        }
    }

    // Remove the NavMesh that was built from code.
    void OnDestroy()
    {
        navMesh.Remove();
    }

    // The whole fight as one coroutine, from walking in until the victory screen.
    IEnumerator Start()
    {
        if (boss == null) yield break;

        PlayerHealth playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (playerHealth == null)
        {
            Debug.LogWarning("EndBossFight: no player in the scene.");
            yield break;
        }

        Transform player = playerHealth.transform;

        Camera cam = Camera.main;
        CameraFollow follow = null;
        if (cam != null)
        {
            cam.orthographicSize = CameraSize;
            if (!cam.TryGetComponent(out follow))
                follow = cam.gameObject.AddComponent<CameraFollow>();
        }

        // ----- build the arena -----
        Door door = FindArenaDoor(out Vector2 doorCenter);
        // Mathf.Sign gives +1 or -1: on which side of the door the arena is.
        inside = Mathf.Sign(boss.transform.position.y - doorCenter.y);
        doorY = door != null ? doorCenter.y : player.position.y;

        // The boss gets stuck on the four big blocks, so take them away.
        // (Before the NavMesh, so enemies can walk there too.)
        foreach (BoxCollider2D block in FindObjectsByType<BoxCollider2D>())
        {
            if (block.name == "Dungeon_Tileset_1" || block.name.StartsWith("Dungeon_Tileset_1 ("))
                block.gameObject.SetActive(false);
        }
        Physics2D.SyncTransforms();

        navMesh = EndBossArena.BuildNavMesh(
            boss.enemyPrefab != null ? boss.enemyPrefab.transform.position.z : 0f);

        // Arena spikes are harmless until phase 2.
        foreach (SpikeTrap trap in FindObjectsByType<SpikeTrap>())
        {
            if (door != null && (trap.transform.position.y - doorCenter.y) * inside < 0f) continue;

            trap.GetComponent<Collider2D>().enabled = false;
            spikes.Add(trap);
        }

        // ----- wait until the player is inside the arena -----
        if (door != null)
        {
            while ((player.position.y - doorCenter.y) * inside < StepsPastDoor)
                yield return null;
        }
        else
        {
            Debug.LogWarning("EndBossFight: no horizontal arena door found.");
            while (Vector2.Distance(player.position, boss.transform.position) > 12f)
                yield return null;
        }

        // ----- intro -----
        PlayerMovement movement = player.GetComponent<PlayerMovement>();
        if (movement != null)
        {
            // Freeze the player during the intro.
            movement.enabled = false;
            player.GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;
        }

        if (door != null)
        {
            while (door.IsOpen)
            {
                door.Close();            // ignored while the door is still swinging
                yield return null;
            }
            door.enabled = false;        // locked: E does nothing any more
        }

        float cameraTime = introSeen ? 0.35f : CameraTime;
        introSeen = true;

        ApplyUpgrades(player);

        if (follow != null) follow.FocusOn(boss.transform);
        yield return new WaitForSeconds(cameraTime);

        boss.Wake();
        if (healthBar != null) healthBar.SetActive(true);
        GameMenu.StopMusic(1.5f);
        music = gameObject.AddComponent<MusicPlayer>();
        music.Play("BossNormal", 2f);
        yield return new WaitForSeconds(cameraTime);

        hazards = new GameObject("EndBossHazards").AddComponent<EndBossHazards>();
        hazards.Setup(playerHealth, boss.transform, spikes, doorY, inside,
            boss.boulderImpactSound != null ? boss.boulderImpactSound : boss.boulderThrowSound);

        if (follow != null) follow.ReturnToPlayer();
        if (movement != null) movement.enabled = true;

        // ----- the fight -----
        float startTime = Time.time;
        int phase = 1;
        int hearts = playerHealth.CurrentHealth;
        int hitsTaken = 0;

        // One loop per frame while the boss is alive.
        while (!bossHealth.IsDead)
        {
            // Fewer hearts than last frame = you were hit (used for the rank).
            if (playerHealth.CurrentHealth < hearts) hitsTaken++;
            hearts = playerHealth.CurrentHealth;

            if (playerHealth.IsDead)
            {
                music.Stop(1.5f);
                yield break;
            }

            if (boss.Phase > phase)
            {
                phase = boss.Phase;
                EnterPhase(phase, player.position);
            }

            // A stunned boss takes double damage.
            bossHealth.damageTakenMultiplier = boss.IsStunned ? 2f : 1f;
            ApplyUpgrades(player);   // skills can be bought during the fight

            yield return null;
        }

        if (playerHealth.IsDead) yield break;

        // ----- the boss dies -----
        float fightTime = Time.time - startTime;

        // Stop the boss completely before the death animation.
        boss.Stun(999f);          // also hides his warnings
        boss.enabled = false;
        boss.GetComponent<Rigidbody2D>().simulated = false;

        ClearDangers();
        if (healthBar != null) healthBar.SetActive(false);
        music.Stop(3f);

        yield return DeathShow(cam, follow);

        Time.timeScale = 0f;
        GameFlow.DeleteSave();   // the game is beaten, nothing to continue
        GameMenu.PlayMusic("MenuMusic", 2f);
        yield return EndingScreens.Play();
        ShowVictory(fightTime, hitsTaken);
    }

    // Nothing may hurt you while he dies.
    void ClearDangers()
    {
        if (hazards != null) Destroy(hazards.gameObject);

        foreach (Enemy minion in FindObjectsByType<Enemy>()) Destroy(minion.gameObject);
        foreach (BossBoulder rock in FindObjectsByType<BossBoulder>()) Destroy(rock.gameObject);
        foreach (BossShockwave wave in FindObjectsByType<BossShockwave>()) Destroy(wave.gameObject);
        foreach (Arrow arrow in FindObjectsByType<Arrow>()) Destroy(arrow.gameObject);

        foreach (SpikeTrap trap in spikes)
            if (trap != null) trap.GetComponent<Collider2D>().enabled = false;
    }

    // Slow motion, the camera moves close, explosions, a white flash.
    IEnumerator DeathShow(Camera cam, CameraFollow follow)
    {
        Time.timeScale = 0.25f;          // reset by GameFlow when the next scene loads
        if (follow != null) follow.FocusOn(boss.transform);

        Vector3 home = boss.transform.position;
        float nextBang = 0f;
        const float length = 2.4f;

        // Shake the boss, zoom the camera in and make explosions for 2.4 seconds.
        for (float t = 0f; t < length; t += Time.unscaledDeltaTime)
        {
            boss.transform.position = home + (Vector3)(Random.insideUnitCircle * 0.25f);
            if (cam != null) cam.orthographicSize = Mathf.Lerp(CameraSize, 5.5f, t / length);

            if (t >= nextBang)
            {
                nextBang += 0.22f;
                Vector3 spot = home + (Vector3)(Random.insideUnitCircle * 1.8f);
                EndBossFx.Burst(spot, new Color(1f, 0.6f, 0.15f), 14, 14f, 0.35f);
                if (follow != null) follow.Shake(0.3f, 0.1f);
            }

            yield return null;
        }

        Image flash = NewOverlay("Flash", 500);
        flash.raycastTarget = false;
        flash.color = Color.white;

        EndBossFx.Burst(home, new Color(1f, 0.85f, 0.3f), 90, 28f, 0.5f);
        EndBossFx.Rubble(home, 2.5f, 20);

        foreach (SpriteRenderer sprite in boss.GetComponentsInChildren<SpriteRenderer>())
            sprite.enabled = false;

        for (float t = 0f; t < 0.9f; t += Time.unscaledDeltaTime)
        {
            flash.color = new Color(1f, 1f, 1f, 1f - t / 0.9f);
            yield return null;
        }

        Destroy(flash.transform.parent.gameObject);
        Destroy(boss.gameObject);
    }

    // Phase 2 and 3: redder light, spikes on, hazards, a potion between you and the boss.
    void EnterPhase(int phase, Vector3 playerPosition)
    {
        if (redLight == null)
        {
            redLight = NewOverlay("RedLight", -10);
            redLight.raycastTarget = false;
        }

        redLight.color = new Color(0.7f, 0f, 0f, phase == 2 ? 0.08f : 0.12f);

        foreach (SpikeTrap trap in spikes)
            if (trap != null) trap.GetComponent<Collider2D>().enabled = true;

        if (hazards != null) hazards.StartPhase(phase);
        if (phase == 3) music.Play("FinalStageBoss", 2.5f);

        GameObject potion = Resources.Load<GameObject>("HealthPotion");
        if (potion != null && boss != null)
        {
            Vector3 position = Vector3.MoveTowards(playerPosition, boss.transform.position, 2f);
            position.z = playerPosition.z;
            Instantiate(potion, position, Quaternion.identity);
        }
    }

    // Sword and fireball upgrades from the skill tree also count against the boss.
    void ApplyUpgrades(Transform player)
    {
        SwordHitbox sword = player.GetComponentInChildren<SwordHitbox>(true);
        int swordRank = sword != null ? Mathf.Max(0, sword.damage - 1) : 0;
        // Sword damage above 1 tells how many sword damage skills were bought.

        FireballAttack fire = player.GetComponentInChildren<FireballAttack>(true);
        int fireRank = fire != null && fire.fireballPrefab != null
            ? Mathf.Max(0, fire.fireballPrefab.damage - 1) : 0;

        bossHealth.swordDamage = SwordPercent * (1f + 0.25f * swordRank);
        bossHealth.dashDamage = DashPercent;
        bossHealth.fireballDamage = FireballPercent * (1f + 0.2f * fireRank);
    }

    // Every hit: sparks, a number, a shake and a tiny freeze.
    void OnBossDamaged(float percent)
    {
        bool big = bossHealth.damageTakenMultiplier > 1f;
        Vector3 position = boss.transform.position;

        EndBossFx.Number(position + Vector3.up * 2f, Mathf.RoundToInt(percent * 10f), big);
        EndBossFx.Burst(position, new Color(1f, 0.75f, 0.35f), big ? 14 : 6, 8f, 0.22f);

        if (Camera.main != null && Camera.main.TryGetComponent(out CameraFollow follow))
            follow.Shake(big ? 0.25f : 0.12f, 0.15f);

        // Freeze the game for a split second to make the hit feel strong.
        if (!freezing && Time.timeScale == 1f) StartCoroutine(HitStop(big ? 0.09f : 0.05f));
    }

    IEnumerator HitStop(float seconds)
    {
        freezing = true;
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(seconds);
        if (Time.timeScale == 0.05f) Time.timeScale = 1f;   // not if the death show started
        freezing = false;
    }

    // The arena door is the one lying sideways; the corridor doors stand upright.
    // Looks for a door that is wider than it is tall.
    static Door FindArenaDoor(out Vector2 center)
    {
        foreach (Door door in FindObjectsByType<Door>())
        {
            Bounds bounds = new Bounds();
            bool found = false;

            foreach (SpriteRenderer sprite in door.GetComponentsInChildren<SpriteRenderer>())
            {
                if (sprite.sprite == null) continue;
                if (found) bounds.Encapsulate(sprite.bounds);
                else bounds = sprite.bounds;
                found = true;
            }

            if (found && bounds.size.x > bounds.size.y)
            {
                center = bounds.center;
                return door;
            }
        }

        center = default;
        return null;
    }

    static void AddBossName(Transform bar)
    {
        Text title = GameFlow.AddText(bar, BossName, 28, Color.white);
        RectTransform rect = title.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(0f, 40f);
        rect.anchoredPosition = Vector2.zero;
    }

    // A full-screen coloured picture on its own canvas.
    static Image NewOverlay(string name, int sortingOrder)
    {
        GameObject screen = new GameObject(name, typeof(Canvas), typeof(GraphicRaycaster));
        Canvas canvas = screen.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        GameObject shade = new GameObject("Shade", typeof(Image));
        shade.transform.SetParent(screen.transform, false);

        RectTransform rect = (RectTransform)shade.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;

        return shade.GetComponent<Image>();
    }

    void ShowVictory(float time, int hitsTaken)
    {
        // Save the time if it is the best so far.
        float best = PlayerPrefs.GetFloat(BestTimeKey, 0f);
        bool newBest = best <= 0f || time < best;
        if (newBest)
        {
            best = time;
            PlayerPrefs.SetFloat(BestTimeKey, best);
            PlayerPrefs.Save();
        }

        // Rank S, A or B from hits taken and time. ? : chooses between two values.
        string rank = hitsTaken <= 2 && time <= 210f ? "S"
            : hitsTaken <= 5 && time <= 330f ? "A" : "B";

        Image shade = NewOverlay("VictoryScreen", 1000);
        shade.color = new Color(0f, 0f, 0f, 0.8f);

        Row(shade.transform, "VICTORY", 80, Color.white, 0.76f, 0.92f);
        Row(shade.transform, "RANK " + rank, 64, new Color(1f, 0.82f, 0.2f), 0.6f, 0.74f);

        string stats = $"Time {Clock(time)}    Hits taken {hitsTaken}\n" +
                       (newBest ? "New best time!" : $"Best time {Clock(best)}");
        Row(shade.transform, stats, 32, Color.white, 0.44f, 0.58f);

        GameFlow.AddButton(shade.transform, "FIGHT AGAIN",
            () => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex));
        GameFlow.AddButton(shade.transform, "MAIN MENU", () => SceneManager.LoadScene("MainMenu"));

        PlaceButton(shade.transform, "FIGHT AGAIN", -125f);
        PlaceButton(shade.transform, "MAIN MENU", 125f);
    }

    static void Row(Transform parent, string caption, int size, Color color, float bottom, float top)
    {
        RectTransform rect = GameFlow.AddText(parent, caption, size, color).rectTransform;
        rect.anchorMin = new Vector2(0f, bottom);
        rect.anchorMax = new Vector2(1f, top);
    }

    static void PlaceButton(Transform parent, string name, float x)
    {
        ((RectTransform)parent.Find(name)).anchoredPosition = new Vector2(x, 0f);
    }

    // Turns seconds into minutes:seconds; ":00" always shows two digits.
    static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";
}
