using UnityEngine;
using UnityEngine.UI;

// Controls the EFFECTS volume with a UI slider.
// [RequireComponent] makes Unity add a Slider if the object does not have one.
[RequireComponent(typeof(Slider))]
public class VolumeSlider : MonoBehaviour
{
    // The name under which the volume is stored in PlayerPrefs (Unity's small save
    // storage on the computer). GameMenu uses the same name, so they share the value.
    const string Key = "MasterVolume";
    // The slider this script is attached to.
    Slider slider;

    // Applies the saved volume at startup, even if the options panel is never opened.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    // Reads the saved volume (1 = full if nothing was saved yet) and sets the master
    // volume. AudioListener.volume affects every sound that does not ignore it.
    static void ApplySavedVolume() => AudioListener.volume = PlayerPrefs.GetFloat(Key, 1f);

    // Awake runs once when the object is created.
    void Awake()
    {
        // Find the Slider on this object and give it the range 0 (silent) to 1 (full).
        slider = GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        // Move the handle to the saved value. "WithoutNotify" = do not fire the change
        // event, because nothing was actually changed by the player.
        slider.SetValueWithoutNotify(PlayerPrefs.GetFloat(Key, 1f));
        AudioListener.volume = slider.value;
        // From now on, call SetVolume every time the player moves the slider.
        slider.onValueChanged.AddListener(SetVolume);
    }

    // Called by the slider with its new value.
    void SetVolume(float value)
    {
        // Change the volume right away and remember it for next time.
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(Key, value);
    }
}
