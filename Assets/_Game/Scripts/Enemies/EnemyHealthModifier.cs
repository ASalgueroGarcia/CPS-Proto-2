using UnityEngine;

public static class EnemyHealthModifier
{
    public static float m { get; private set; } = 1f;
    public static void SetHealthReduction(float healthToReduce)
    {
        m *= Mathf.Max(0f, 1f - healthToReduce);
    }

    public static void SetHealthMultiplier(float multiplier)
    {
        m *= Mathf.Max(0f, multiplier);
    }

    public static void Reset()
    {
        m = 1f;
    }
}