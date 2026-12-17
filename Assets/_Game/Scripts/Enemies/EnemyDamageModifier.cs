using UnityEngine;
public static class EnemyDamageModifier
{
    public static float m { get; private set; } = 1f;

    public static void SetDamageMultiplier(float multiplier)
    {
        m *= Mathf.Max(0f, multiplier);
    }

    public static void Reset()
    {
        m = 1f;
    }
}