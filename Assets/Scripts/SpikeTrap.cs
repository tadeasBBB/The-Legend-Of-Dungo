using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// ============================================================================
// SpikeTrap
// Sits on the floor with its spikes hidden. When the player or an enemy steps
// on it:
//   1. WARNING  - spikes poke up halfway (the victim can still run away).
//   2. ACTIVE   - spikes fully out, everything standing on the trap is hurt.
//   3. RESET    - spikes sink back down, then the trap waits for the next victim.
// The player is NOT hurt while dashing (PlayerHealth already ignores damage
// during a dash), so you can dash across a trap.
// ============================================================================
[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(BoxCollider2D))]
public class SpikeTrap : MonoBehaviour
{
    [Header("Sprites")]
    public Sprite closedSprite;
    public Sprite halfOpenSprite;
    public Sprite fullyOpenSprite;

    [Header("Timing (seconds)")]
    public float warningTime = 0.5f;    // spikes half out, still safe
    public float activeTime = 0.8f;     // spikes fully out, damaging
    public float resetTime = 0.3f;      // spikes sinking back (half out, safe)
    public float cooldown = 0.5f;       // wait before it can trigger again

    [Header("Damage")]
    public int playerDamage = 1;
    public bool hurtEnemies = true;

    [Header("Sound")]
    public AudioClip triggerSound;      // spikes pop out
    [Range(0f, 1f)] public float volume = 1f;

    // The four states of the trap and the current one.
    private enum State { Idle, Warning, Active, Reset }
    private State state = State.Idle;

    // The picture, time left in the state, when it may trigger again, and who was
    // already hurt during this activation.
    private SpriteRenderer sr;
    private float stateTimer;
    private float cooldownEnd;
    private readonly HashSet<Component> alreadyHit = new HashSet<Component>();

    // Prepare the components; start closed.
    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        box.isTrigger = true;
        SetState(State.Idle);
    }

    // Something stepped onto the trap.
    void OnTriggerEnter2D(Collider2D other)
    {
        if (state == State.Idle && Time.time >= cooldownEnd && IsVictim(other))
            SetState(State.Warning);
    }

    // Runs every physics frame for everything standing on the trap.
    void OnTriggerStay2D(Collider2D other)
    {
        if (state == State.Idle && Time.time >= cooldownEnd && IsVictim(other))
        {
            SetState(State.Warning);
            return;
        }

        if (state == State.Active)
            Hurt(other);
    }

    // Sets the trap off without anyone stepping on it (ENDLEVEL spike waves).
    public void Trigger()
    {
        if (state == State.Idle) SetState(State.Warning);
    }

    // Every frame: count down and move to the next state.
    void Update()
    {
        if (state == State.Idle) return;

        stateTimer -= Time.deltaTime;
        if (stateTimer > 0f) return;

        switch (state)
        {
            case State.Warning: SetState(State.Active); break;
            case State.Active:  SetState(State.Reset);  break;
            case State.Reset:
                cooldownEnd = Time.time + cooldown;
                SetState(State.Idle);
                break;
        }
    }

    // Changes state and sets the matching picture and timer.
    void SetState(State next)
    {
        state = next;

        switch (next)
        {
            case State.Idle:
                sr.sprite = closedSprite;
                break;
            case State.Warning:
                sr.sprite = halfOpenSprite;
                stateTimer = warningTime;
                break;
            case State.Active:
                sr.sprite = fullyOpenSprite;
                stateTimer = activeTime;
                alreadyHit.Clear();
                PlaySound();
                break;
            case State.Reset:
                sr.sprite = halfOpenSprite;
                stateTimer = resetTime;
                break;
        }
    }

    // Only the player and (optionally) enemies set off the trap.
    bool IsVictim(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerHealth>() != null) return true;
        return hurtEnemies && other.GetComponentInParent<Enemy>() != null;
    }

    // Hurts one victim, at most once per activation.
    void Hurt(Collider2D other)
    {
        PlayerHealth player = other.GetComponentInParent<PlayerHealth>();
        if (player != null)
        {
            if (alreadyHit.Add(player))
                player.TakeDamage(playerDamage);   // ignores damage while dashing
            return;
        }

        if (!hurtEnemies) return;

        Enemy enemy = other.GetComponentInParent<Enemy>();
        if (enemy != null && alreadyHit.Add(enemy))
            enemy.TakeDamage();
    }

    void PlaySound()
    {
        if (triggerSound == null) return;

        // Plain 2D sound so it is not quiet because of camera distance.
        GameObject go = new GameObject("SpikeSound");
        AudioSource src = go.AddComponent<AudioSource>();
        src.clip = triggerSound;
        src.volume = volume;
        src.spatialBlend = 0f;
        src.Play();
        Destroy(go, triggerSound.length + 0.1f);
    }
}
