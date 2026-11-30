using UnityEngine;

public class PowerUpEnemyHealthConcrete : PowerUpConcreteBase
{
    protected override void Apply(float reduction)
    {
        EnemyHealthModifier.SetHealthReduction(reduction);
    }
}
