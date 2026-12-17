#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>What the pause menu sounds like, and how a controller changes presets in Settings.</summary>
public class PauseMuffleAndPresetPlayModeTests
{
    [TearDown]
    public void RestoreTime() => Time.timeScale = 1f;

    [UnityTest]
    public IEnumerator Pause_LeavesNoBassAndNoTreble_ButKeepsTheMiddle()
    {
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/_Game/Audio/Mixers/MasterAudioMixer.mixer");
        var tuning = AssetDatabase.LoadAssetAtPath<AudioTuning>("Assets/_Game/Data/Audio/AudioTuning.asset");
        float noise = tuning.pauseNoiseVolume;
        tuning.pauseNoiseVolume = 0f; // the vinyl hiss sits on Master and would hide what the music filter does

        SceneManager.LoadScene("MainMenu");
        yield return new WaitForSecondsRealtime(1.5f);
        SoundManager sound = SoundManager.Instance;
        sound.SetSceneMusic(SoundId.None);

        var go = new GameObject("tone");
        AudioSource source = go.AddComponent<AudioSource>();
        source.outputAudioMixerGroup = mixer.FindMatchingGroups("Music")[0];
        source.loop = true;
        try
        {
            // The first sound of a session can take a few seconds to reach the output.
            source.clip = Tone(800);
            source.Play();
            for (float waited = 0f; waited < 10f && Rms() < 0.01f; waited += 0.5f)
                yield return new WaitForSecondsRealtime(0.5f);

            foreach (int hz in new[] { 100, 150, 800, 5000, 8000 })
            {
                source.clip = Tone(hz);
                source.Play();
                yield return new WaitForSecondsRealtime(1f);
                float open = Rms();
                Assume.That(open, Is.GreaterThan(0.01f), "no audio output (is the editor muted?)");

                sound.SetPauseNoise(true);
                Time.timeScale = 0f;
                yield return new WaitForSecondsRealtime(1.2f);
                float muffled = Rms();
                Time.timeScale = 1f;
                sound.SetPauseNoise(false);
                yield return new WaitForSecondsRealtime(1f);

                float db = 20f * Mathf.Log10(Mathf.Max(muffled, 1e-6f) / open);
                Debug.Log($"[muffle] {hz} Hz: {db:0.0} dB");
                if (hz <= 150 || hz >= 5000) Assert.Less(db, -30f, $"{hz} Hz must be inaudible while paused");
                else Assert.Greater(db, -14f, $"{hz} Hz must still be heard while paused");
            }
        }
        finally
        {
            Time.timeScale = 1f;
            tuning.pauseNoiseVolume = noise;
            Object.Destroy(go);
        }
    }

    [UnityTest]
    public IEnumerator Triggers_ChangeThePreset_AndTheDpadNeverEntersTheControllerColumn()
    {
        InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode editor = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        Gamepad pad = InputSystem.AddDevice<Gamepad>();
        try
        {
            SceneManager.LoadScene("MainMenu");
            yield return new WaitForSecondsRealtime(1.5f);
            KeybindsPanel panel = Object.FindObjectsByType<KeybindsPanel>(FindObjectsSortMode.None).First();
            panel.RebindService.ApplyPreset("classic", false);

            // Settings closed: the triggers belong to the game, not to this page.
            yield return Press(pad, new GamepadState { rightTrigger = 1f });
            Assert.AreEqual("classic", panel.RebindService.ActivePresetId, "closed settings ignore the triggers");

            Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.name == "SettingsBtn").onClick.Invoke();
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Press(pad, new GamepadState(GamepadButton.DpadDown));

            yield return Press(pad, new GamepadState { rightTrigger = 1f });
            Assert.AreEqual("action", panel.RebindService.ActivePresetId, "right trigger: next preset");
            yield return Press(pad, new GamepadState { leftTrigger = 1f });
            Assert.AreEqual("classic", panel.RebindService.ActivePresetId, "left trigger: previous preset");

            for (int i = 0; i < 8; i++)
            {
                yield return Press(pad, new GamepadState(GamepadButton.DpadDown));
                string selected = EventSystem.current.currentSelectedGameObject.name;
                Assert.IsFalse(selected.StartsWith("Rebind") || selected.StartsWith("Preset"), "selected " + selected);
            }

            Assert.IsFalse(Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Any(b => b.name.StartsWith("Rebind")),
                "there are no controller rebind buttons");
            panel.RebindService.ApplyPreset("classic", false);
        }
        finally
        {
            InputSystem.RemoveDevice(pad);
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editor;
        }
    }

    private static IEnumerator Press(Gamepad pad, GamepadState state)
    {
        InputSystem.QueueStateEvent(pad, state);
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(pad, new GamepadState());
        yield return new WaitForSecondsRealtime(0.2f);
    }

    private static AudioClip Tone(int hz)
    {
        var clip = AudioClip.Create("tone" + hz, 48000, 1, 48000, false);
        var samples = new float[48000];
        for (int i = 0; i < samples.Length; i++) samples[i] = 0.5f * Mathf.Sin(2f * Mathf.PI * hz * i / 48000f);
        clip.SetData(samples, 0);
        return clip;
    }

    private static float Rms()
    {
        var data = new float[8192];
        AudioListener.GetOutputData(data, 0);
        float sum = 0f;
        foreach (float v in data) sum += v * v;
        return Mathf.Sqrt(sum / data.Length);
    }
}
#endif
