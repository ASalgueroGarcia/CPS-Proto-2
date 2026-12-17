using UnityEngine;

public class PowerUpEnemyHealthMultiplierConcrete : PowerUpConcreteBase
{
    protected override void Apply(float multiplier)
    {
        EnemyHealthModifier.SetHealthMultiplier(multiplier);
    }
}
