using UnityEngine;

public class PowerUpEnemyDamageConcrete : PowerUpConcreteBase
{
    protected override void Apply(float multiplier)
    {
        EnemyDamageModifier.SetDamageMultiplier(multiplier);

    }
}