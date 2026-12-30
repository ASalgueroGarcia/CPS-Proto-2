# Scripts / Core / Managers
Managers that span several features.
SoundManager: core public entry point for all audio — plays clips and named SoundLibrary sounds, syncs settings volumes to MasterAudioMixer, and controls runtime mix effects (SetMusicPitch, SetMusicSpeed, SetSfxPitch, ResetPitchAndSpeed, SetPauseNoise, SetMenuDistortion).
AudioManager: runtime mix/pool backend coordinated by SoundManager. Limits and filter/noise tuning live in Data/Audio/AudioTuning.
Not here: feature-local managers (WaveManager -> Waves/).
Owner: Antonio. New manager: keep the singleton pattern used by SoundManager.
Bootstrap: `Bootstrap/ManagerBootstrapper` spawns every prefab listed in `Resources/EssentialManagers` that the
first scene lacks, so any scene can be played straight from the editor. Audio lives in
`Prefabs/Managers/Manager_Audio` (MainMenu still has its own copy: change both, or replace the scene one with the prefab).
A manager spawned that way misses the first sceneLoaded: implement `ILateSpawnedManager` to catch up.
