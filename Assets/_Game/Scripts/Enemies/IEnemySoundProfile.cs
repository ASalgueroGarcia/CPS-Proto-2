/// <summary>Which library sounds an enemy uses. Loops left as None are not played.</summary>
public readonly struct EnemySounds
{
    public readonly SoundId Hurt;
    public readonly SoundId Death;
    public readonly SoundId Walk;
    public readonly SoundId Chase;
    public readonly SoundId Idle;

    public EnemySounds(SoundId hurt, SoundId death, SoundId walk = SoundId.None, SoundId chase = SoundId.None,
        SoundId idle = SoundId.None)
    {
        Hurt = hurt;
        Death = death;
        Walk = walk;
        Chase = chase;
        Idle = idle;
    }
}

/// <summary>Implemented by an attack strategy to give its enemy a voice.</summary>
public interface IEnemySoundProfile
{
    EnemySounds Sounds { get; }
}
