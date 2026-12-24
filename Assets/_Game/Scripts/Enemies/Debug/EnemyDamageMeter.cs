#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

/// <summary>
/// Adds up the hits an enemy takes. The damage per second covers the current burst of hits only:
/// a pause longer than <see cref="BurstGap"/> starts a new one, so waiting does not water it down.
/// </summary>
public class EnemyDamageMeter
{
    public const float BurstGap = 3f;

    private float _burstStart;
    private float _burstEnd;
    private float _burstDamage;

    public float LastHit { get; private set; }
    public float Total { get; private set; }
    public int Hits { get; private set; }

    /// <summary>Damage of the current burst over its length. A burst counts as one second at least.</summary>
    public float DamagePerSecond => Hits == 0 ? 0f : _burstDamage / Mathf.Max(1f, _burstEnd - _burstStart);

    public void Add(float damage, float time)
    {
        if (Hits == 0 || time - _burstEnd > BurstGap)
        {
            _burstStart = time;
            _burstDamage = 0f;
        }

        _burstEnd = time;
        _burstDamage += damage;
        LastHit = damage;
        Total += damage;
        Hits++;
    }

    public void Reset()
    {
        _burstStart = _burstEnd = _burstDamage = 0f;
        LastHit = Total = 0f;
        Hits = 0;
    }
}
#endif
