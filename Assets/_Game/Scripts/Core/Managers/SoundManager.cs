using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

/// <summary>
/// Central public audio facade for the game. Plays the sound library rows and the scene's
/// music, syncs mixer volumes with SettingsService, and offers runtime mix controls
/// (music pitch, music speed, SFX pitch, pause vinyl noise and settings-menu distortion).
/// </summary>
public class SoundManager : MonoBehaviour, ILateSpawnedManager
{
    [Header("General Settings")]
    [SerializeField] private AudioMixer mixer;
    [SerializeField] private AudioManager audioManager;

    [Header("SFX Settings")]
    [SerializeField] private AudioSource sfxSource;

    [Header("Music Settings")]
    [SerializeField] private AudioSource musicSource;

    private readonly Dictionary<(Object owner, SoundId id), AudioSource> loops = new Dictionary<(Object, SoundId), AudioSource>();
    private readonly Dictionary<AudioClip, int> musicPositions = new Dictionary<AudioClip, int>();
    private readonly List<AudioSource> pitchedSources = new List<AudioSource>();
    private SoundId sceneMusic = SoundId.MusicMainMenu;
    private bool pauseMusic;
    private bool settingsMusic;

    public static SoundManager Instance;

    /// <summary>The track slot the current scene asks for.</summary>
    public SoundId SceneMusic => sceneMusic;

    public float MusicPitch => ResolveAudioManager(false) != null ? audioManager.MusicPitch : 1f;
    public float MusicSpeed => ResolveAudioManager(false) != null ? audioManager.MusicSpeed : 1f;
    public float SfxPitch => ResolveAudioManager(false) != null ? audioManager.SfxPitch : 1f;
    public bool IsPauseNoiseActive => ResolveAudioManager(false) != null && audioManager.IsPauseNoiseActive;
    public bool IsPauseNoiseAudible => ResolveAudioManager(false) != null && audioManager.IsPauseNoiseAudible;
    public bool IsMenuDistortionActive => ResolveAudioManager(false) != null && audioManager.IsMenuDistortionActive;
    public float CurrentLowpassHz => ResolveAudioManager(false) != null ? audioManager.CurrentLowpassHz : AudioFilter.OpenLowpassHz;
    public float CurrentHighpassHz => ResolveAudioManager(false) != null ? audioManager.CurrentHighpassHz : AudioFilter.OpenHighpassHz;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            if (Application.isPlaying)
                DontDestroyOnLoad(gameObject);

            ResolveAudioManager(false);
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
        }
    }

    // Volumes come from settings.json (Settings Menu sliders). Start, not Awake: the mixer
    // ignores SetFloat before then.
    private void Start()
    {
        if (Instance != this || Services.Settings == null) return;

        Services.Settings.AudioChanged += ApplyVolumes;
        ApplyVolumes(Services.Settings.Data);
    }

    private void ApplyVolumes(SettingsData settings)
    {
        AudioVolume.Apply(mixer, settings);
    }

    private AudioManager ResolveAudioManager(bool createIfMissing)
    {
        if (audioManager == null)
            audioManager = GetComponent<AudioManager>();

        if (audioManager == null)
            audioManager = AudioManager.Instance;

        if (audioManager == null && createIfMissing)
            audioManager = gameObject.AddComponent<AudioManager>();

        if (audioManager != null)
        {
            audioManager.SetFallbackMixer(mixer);
            audioManager.NoiseClip = audioManager.TryGetSound(SoundId.PauseNoise, out SoundLibrary.Sound noise) ? noise.First : null;
            audioManager.EnsureInitialized();
        }

        return audioManager;
    }

    #region Library playback

    /// <summary>Switches the background track to the given slot. A slot without a clip is silence.</summary>
    public void SetSceneMusic(SoundId id)
    {
        sceneMusic = id;
        RefreshMusic();
    }

    private SoundLibrary.Sound Find(SoundId id)
    {
        AudioManager manager = ResolveAudioManager(false);
        return manager != null && manager.TryGetSound(id, out SoundLibrary.Sound sound) ? sound : null;
    }

    private void RefreshMusic()
    {
        if (musicSource == null) return;

        SoundLibrary.Sound row = Find(sceneMusic);
        // A pause or settings track replaces the scene's; without one the mixer muffles what plays.
        if (pauseMusic) row = Find(SoundId.MusicPause) ?? row;
        if (settingsMusic) row = Find(SoundId.MusicSettings) ?? row;

        AudioClip wanted = row?.First;
        if (row != null)
        {
            musicSource.volume = row.volume;
            musicSource.pitch = row.pitch;
        }

        // Already playing: keep it running across scene loads instead of restarting it.
        if (musicSource.clip == wanted && (wanted == null || musicSource.isPlaying)) return;

        if (musicSource.clip != null && musicSource.isPlaying) musicPositions[musicSource.clip] = musicSource.timeSamples;
        musicSource.Stop();
        musicSource.clip = wanted;
        if (wanted == null) return;

        if (musicPositions.TryGetValue(wanted, out int samples) && samples < wanted.samples) musicSource.timeSamples = samples;
        musicSource.loop = true;
        musicSource.Play();
    }

    /// <summary>Plays a game sound once. A blank library row is silence.</summary>
    public void Play(SoundId id)
    {
        SoundLibrary.Sound sound = sfxSource != null ? Find(id) : null;
        if (sound == null) return;

        float variation = sound.randomizePitch ? sound.pitchVariation : 0f;
        float pitch = sound.pitch * Random.Range(1f - variation, 1f + variation);

        // A source's pitch bends everything it is playing, so a re-pitched sound gets one to itself.
        AudioSource source = Mathf.Approximately(pitch, 1f) ? sfxSource : FreePitchedSource();
        source.pitch = pitch;
        source.PlayOneShot(sound.Pick(), sound.volume);
    }

    private AudioSource FreePitchedSource()
    {
        foreach (AudioSource used in pitchedSources)
        {
            if (!used.isPlaying) return used;
        }

        AudioSource added = gameObject.AddComponent<AudioSource>();
        added.playOnAwake = false;
        added.volume = sfxSource.volume;
        added.outputAudioMixerGroup = sfxSource.outputAudioMixerGroup;
        pitchedSources.Add(added);
        return added;
    }

    /// <summary>Starts or stops a looping library sound belonging to one object.</summary>
    public void SetLoop(Object owner, SoundId id, bool playing)
    {
        var key = (owner, id);
        if (loops.TryGetValue(key, out AudioSource source))
        {
            if (playing) return;
            Destroy(source);
            loops.Remove(key);
            return;
        }

        SoundLibrary.Sound sound = playing ? Find(id) : null;
        if (sound == null) return;

        source = gameObject.AddComponent<AudioSource>();
        source.clip = sound.Pick();
        source.volume = sound.volume;
        source.pitch = sound.pitch;
        source.loop = true;
        source.outputAudioMixerGroup = sfxSource != null ? sfxSource.outputAudioMixerGroup : null;
        source.Play();
        loops.Add(key, source);
    }

    private void Update()
    {
        // A loop whose object is gone (a dead enemy, an unloaded room) stops with it.
        List<(Object, SoundId)> orphaned = null;
        foreach (var key in loops.Keys)
        {
            if (key.owner == null) (orphaned ??= new List<(Object, SoundId)>()).Add(key);
        }

        if (orphaned == null) return;
        foreach (var key in orphaned)
        {
            Destroy(loops[key]);
            loops.Remove(key);
        }
    }

    #endregion

    #region Runtime mix and distortion controls

    /// <summary>Changes the music's pitch without changing its speed. 1 = as recorded.</summary>
    public void SetMusicPitch(float pitch, float seconds = 0f)
    {
        ResolveAudioManager(true)?.SetMusicPitch(pitch, seconds);
    }

    /// <summary>Changes how fast the music plays without changing its pitch. 1 = as recorded.</summary>
    public void SetMusicSpeed(float speed, float seconds = 0f)
    {
        ResolveAudioManager(true)?.SetMusicSpeed(speed, seconds);
    }

    /// <summary>Changes the pitch of every sound effect. 1 = as recorded.</summary>
    public void SetSfxPitch(float pitch, float seconds = 0f)
    {
        ResolveAudioManager(true)?.SetSfxPitch(pitch, seconds);
    }

    /// <summary>Glides music pitch, music speed and SFX pitch back to 1.</summary>
    public void ResetPitchAndSpeed(float seconds = 0f)
    {
        ResolveAudioManager(true)?.ResetPitchAndSpeed(seconds);
    }

    /// <summary>Enables or fades out the muffled old-record pause filter and vinyl noise.</summary>
    public void SetPauseNoise(bool active)
    {
        ResolveAudioManager(true)?.SetPauseNoise(active);

        pauseMusic = active;
        RefreshMusic();
        foreach (AudioSource loop in loops.Values)
        {
            if (active) loop.Pause();
            else loop.UnPause();
        }
    }

    /// <summary>Enables or fades out the settings-menu music distortion filter.</summary>
    public void SetMenuDistortion(bool active)
    {
        ResolveAudioManager(true)?.SetMenuDistortion(active);

        settingsMusic = active;
        RefreshMusic();
    }

    /// <summary>Steps active audio fades manually (used by Update or deterministic tests).</summary>
    public void TickAudio(float unscaledDeltaTime)
    {
        ResolveAudioManager(false)?.Tick(unscaledDeltaTime);
    }

    #endregion

    public bool IsMusicPlaying() => musicSource != null && musicSource.isPlaying;

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu") sceneMusic = SoundId.MusicMainMenu;
        else if (scene.name == "_MapScene" || scene.name == "SetScene") sceneMusic = ActMusic();
        RefreshMusic();

        if (scene.name == "SetScene") SetLoop(this, SoundId.Ambience, true);
        else if (mode == LoadSceneMode.Single) SetLoop(this, SoundId.Ambience, false);

        foreach (var button in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (button.GetComponent<UIButtonSounds>() == null) button.gameObject.AddComponent<UIButtonSounds>();
        }
    }

    // Spawned by ManagerBootstrapper after the first scene loaded: pick that scene's music now.
    public void OnSpawnedIntoLoadedScene(Scene scene) => OnSceneLoaded(scene, LoadSceneMode.Single);

    private void OnSceneUnloaded(Scene scene)
    {
        if (scene.name == "SetScene") SetLoop(this, SoundId.Ambience, false);
    }

    private static SoundId ActMusic()
    {
        int act = Services.Run != null && Services.Run.IsActive ? Services.Run.Act : 0;
        return act <= 0 ? SoundId.MusicAct1 : act == 1 ? SoundId.MusicAct2 : SoundId.MusicAct3;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        if (Instance == this)
        {
            if (Services.Settings != null)
                Services.Settings.AudioChanged -= ApplyVolumes;

            Instance = null;
        }
    }
}
