using UnityEngine;

// Plays looping music: fades in, crossfades between tracks and fades out.
// Uses real time, so it keeps working during slow motion and pause.
// The music slider in the settings controls it (the effects slider does not).
public class MusicPlayer : MonoBehaviour
{
    // Overall music loudness (0..1) before the player's slider is applied.
    const float Volume = 0.6f;

    // One "track" = an audio source plus its fading state.
    // level = current fade (0..1), target = where it is going, speed = change per second.
    class Track
    {
        public AudioSource source;
        public float level, target, speed;
    }

    // Two tracks: the one being heard and a spare, so one can fade out while the other
    // fades in (a crossfade).
    Track current, other;

    // Create both tracks when the object is created.
    void Awake()
    {
        current = NewTrack();
        other = NewTrack();
    }

    // Adds an AudioSource component set up for looping music.
    Track NewTrack()
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.loop = true;
        source.playOnAwake = false;
        source.volume = 0f;
        source.ignoreListenerVolume = true;   // not an effect
        source.ignoreListenerPause = true;    // keeps playing in the pause menu
        return new Track { source = source };
    }

    // "name" is a sound file in Assets/Resources.
    public void Play(string name, float seconds)
    {
        AudioClip clip = Resources.Load<AudioClip>(name);
        if (clip == null)
        {
            Debug.LogWarning("MusicPlayer: no sound called " + name + " in Assets/Resources.");
            return;
        }

        // Already playing it: just make sure it is not fading out.
        // Swap the two tracks so the new music starts on the free one while the old music
        // is still audible on the other.
        if (current.source.clip != clip || !current.source.isPlaying)
        {
            Track old = current;
            current = other;
            other = old;

            // Start the new music silently; Update fades it in.
            current.source.clip = clip;
            current.level = 0f;
            current.source.volume = 0f;
            current.source.Play();
        }

        // Fade the new track in and the old one out over the same time.
        Fade(current, 1f, seconds);
        Fade(other, 0f, seconds);
    }

    // Fade everything to silence.
    public void Stop(float seconds)
    {
        Fade(current, 0f, seconds);
        Fade(other, 0f, seconds);
    }

    // Only sets the goal. Max(0.01, ...) avoids dividing by zero.
    static void Fade(Track track, float target, float seconds)
    {
        track.target = target;
        track.speed = 1f / Mathf.Max(0.01f, seconds);
    }

    // Every frame, move both tracks a step toward their goals.
    void Update()
    {
        UpdateTrack(current);
        UpdateTrack(other);
    }

    static void UpdateTrack(Track track)
    {
        // unscaledDeltaTime ignores slow motion and pause.
        track.level = Mathf.MoveTowards(track.level, track.target, track.speed * Time.unscaledDeltaTime);
        // Final volume = fade * base loudness * the player's music slider.
        track.source.volume = track.level * Volume * GameMenu.MusicVolume;

        // A fully faded out track is stopped.
        if (track.level <= 0f && track.target <= 0f && track.source.isPlaying) track.source.Stop();
    }
}
