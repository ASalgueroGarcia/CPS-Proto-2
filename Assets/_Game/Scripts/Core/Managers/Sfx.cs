using UnityEngine;

/// <summary>Gameplay's short way to the sound libraries. Does nothing without a SoundManager.</summary>
public static class Sfx
{
    /// <summary>Plays the sound in that library row, if it has one.</summary>
    public static void Play(SoundId id)
    {
        if (SoundManager.Instance != null && id != SoundId.None) SoundManager.Instance.Play(id);
    }

    /// <summary>Starts or stops a looping sound that belongs to one object.</summary>
    public static void Loop(Object owner, SoundId id, bool playing)
    {
        if (SoundManager.Instance != null && id != SoundId.None) SoundManager.Instance.SetLoop(owner, id, playing);
    }
}
