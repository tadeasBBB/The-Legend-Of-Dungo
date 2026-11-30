using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// ============================================================================
// EndBossHazards
// What the ENDLEVEL room does in the later phases:
//   phase 2: rocks fall from the ceiling, spikes rise in waves
//   phase 3: the lights go out except the torches, the boss glows red
// Destroying this object removes every warning it made.
// ============================================================================
public class EndBossHazards : MonoBehaviour
{
    // Seconds of warning before a rock lands, and how big its danger circle is.
    const float RockWarning = 1.1f;
    const float RockRadius = 1.5f;

    // Player, boss, spike traps, door position and which side of it is "inside"
    // (+1 or -1), the impact sound, the pauses between attacks and whether running.
    PlayerHealth player;
    Transform boss;
    List<SpikeTrap> spikes;
    float doorY, inside;
    AudioClip rockSound;
    float rockPause = 2.5f;
    float wavePause = 7f;
    bool running;

    // Lights that follow the boss and player in the dark phase.
    Light2D bossGlow, playerGlow;

    // EndBossFight hands over everything this script needs.
    public void Setup(PlayerHealth player, Transform boss, List<SpikeTrap> spikes,
                      float doorY, float inside, AudioClip rockSound)
    {
        this.player = player;
        this.boss = boss;
        this.spikes = spikes;
        this.doorY = doorY;
        this.inside = inside;
        this.rockSound = rockSound;
    }

    // Called at phase 2 and again at phase 3.
    public void StartPhase(int phase)
    {
        Flare();

        if (!running)
        {
            running = true;
            StartCoroutine(Rocks());
            StartCoroutine(SpikeWaves());
        }

        if (phase == 3)
        {
            rockPause = 4f;
            wavePause = 10f;
            StartCoroutine(LightsOut());
        }
    }

    // Keep the glows on their owners and stop everything if the player dies.
    void LateUpdate()
    {
        if (bossGlow != null && boss != null) bossGlow.transform.position = boss.position;
        if (playerGlow != null && player != null) playerGlow.transform.position = player.transform.position;

        if (running && player != null && player.IsDead)
        {
            running = false;
            StopAllCoroutines();
        }
    }

    // ------------------------------------------------------------------ rocks

    // Endless loop (a coroutine pauses in between): drop rocks again and again.
    IEnumerator Rocks()
    {
        yield return new WaitForSeconds(1.5f);

        while (true)
        {
            // One aimed at you, two somewhere near.
            Vector2 at = player.transform.position;
            StartCoroutine(Rock(at + Random.insideUnitCircle));

            for (int i = 0; i < 2; i++)
            {
                Vector2 near = at + Random.insideUnitCircle * 7f;
                // Only drop rocks inside the arena.
                if ((near.y - doorY) * inside > 2f) StartCoroutine(Rock(near));
            }

            yield return new WaitForSeconds(rockPause);
        }
    }

    // One falling rock: a warning circle that fills up, then the impact.
    IEnumerator Rock(Vector2 spot)
    {
        Vector3 ground = new Vector3(spot.x, spot.y, player.transform.position.z);

        SpriteRenderer shadow = EndBossFx.Picture("RockShadow", EndBossFx.Disc, ground,
            RockRadius * 2f, new Color(1f, 0.15f, 0.1f, 0.2f), 4);
        SpriteRenderer fill = EndBossFx.Picture("RockFill", EndBossFx.Disc, ground,
            0.1f, new Color(0f, 0f, 0f, 0.55f), 5);
        SpriteRenderer rock = EndBossFx.Picture("FallingRock", EndBossFx.Disc, ground,
            1.8f, new Color(0.45f, 0.33f, 0.22f), 50, false);
        rock.enabled = false;

        shadow.transform.SetParent(transform);
        fill.transform.SetParent(transform);
        rock.transform.SetParent(transform);

        // The dark circle grows to show how much time is left.
        for (float t = 0f; t < RockWarning; t += Time.deltaTime)
        {
            float progress = t / RockWarning;
            fill.transform.localScale = Vector3.one * (RockRadius * 2f * progress);

            // The rock is seen for the last part of the fall.
            if (progress > 0.6f)
            {
                rock.enabled = true;
                rock.transform.position = ground + Vector3.up * ((1f - progress) * 18f);
            }

            yield return null;
        }

        // Hurt the player if they are still inside the circle.
        if (Vector2.Distance(player.transform.position, spot) <= RockRadius)
            player.TakeDamage(1);

        EndBossFx.Burst(ground, new Color(0.65f, 0.5f, 0.35f), 14, 6f, 0.28f);
        EndBossFx.Rubble(ground, 1f, 3);

        Camera cam = Camera.main;
        if (cam != null)
        {
            if (cam.TryGetComponent(out CameraFollow follow)) follow.Shake(0.15f, 0.2f);
            if (rockSound != null) AudioSource.PlayClipAtPoint(rockSound, cam.transform.position, 0.35f);
        }

        Destroy(shadow.gameObject);
        Destroy(fill.gameObject);
        Destroy(rock.gameObject);
    }

    // ------------------------------------------------------------------ spikes

    // The spikes rise row after row, from one end of the arena to the other.
    // Sets off spike traps row by row.
    IEnumerator SpikeWaves()
    {
        bool upwards = true;

        while (true)
        {
            yield return new WaitForSeconds(wavePause);

            // LINQ: group the traps into rows by height, then sort the rows.
            var rows = spikes.Where(s => s != null)
                .GroupBy(s => Mathf.RoundToInt(s.transform.position.y / 4f));
            var ordered = (upwards ? rows.OrderBy(r => r.Key) : rows.OrderByDescending(r => r.Key)).ToList();
            upwards = !upwards;

            foreach (var row in ordered)
            {
                foreach (SpikeTrap trap in row) trap.Trigger();
                yield return new WaitForSeconds(0.3f);
            }
        }
    }

    // ------------------------------------------------------------------ lights

    // Torches are recognised by their name.
    static bool IsTorch(Light2D light) => light.name.ToLowerInvariant().Contains("torch");

    // The torches blaze up for a moment.
    // Brightens every torch for a moment.
    void Flare()
    {
        foreach (Light2D light in FindObjectsByType<Light2D>())
            if (IsTorch(light)) StartCoroutine(FlareOne(light, light.intensity));
    }

    static IEnumerator FlareOne(Light2D light, float normal)
    {
        for (float t = 0f; t < 1.2f; t += Time.deltaTime)
        {
            if (light == null) yield break;
            // Sin from 0 to PI rises and falls once: a smooth flash.
            light.intensity = normal * (1f + 2f * Mathf.Sin(t / 1.2f * Mathf.PI));
            yield return null;
        }

        if (light != null) light.intensity = normal;
    }

    // Dims every light except torches and the player's own.
    IEnumerator LightsOut()
    {
        // A list of tuples: each entry holds the light, its old and its new brightness.
        var lamps = new List<(Light2D light, float from, float to)>();

        foreach (Light2D light in FindObjectsByType<Light2D>())
        {
            if (IsTorch(light) || light.transform.IsChildOf(player.transform)) continue;

            float keep = light.lightType == Light2D.LightType.Global ? 0.35f : 0.12f;
            lamps.Add((light, light.intensity, light.intensity * keep));
        }

        bossGlow = NewGlow("BossGlow", new Color(1f, 0.2f, 0.1f), 1.6f, 7f);
        playerGlow = NewGlow("PlayerGlow", new Color(1f, 0.85f, 0.65f), 0.8f, 5.5f);

        for (float t = 0f; t < 1.2f; t += Time.deltaTime)
        {
            foreach (var lamp in lamps)
                if (lamp.light != null) lamp.light.intensity = Mathf.Lerp(lamp.from, lamp.to, t / 1.2f);
            yield return null;
        }

        foreach (var lamp in lamps)
            if (lamp.light != null) lamp.light.intensity = lamp.to;
    }

    // Creates a point light.
    Light2D NewGlow(string name, Color color, float intensity, float radius)
    {
        Light2D light = new GameObject(name).AddComponent<Light2D>();
        light.transform.SetParent(transform);
        light.lightType = Light2D.LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.pointLightInnerRadius = 1f;
        light.pointLightOuterRadius = radius;
        return light;
    }
}
