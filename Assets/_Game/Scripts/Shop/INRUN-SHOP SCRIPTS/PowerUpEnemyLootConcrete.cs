using UnityEngine;

public class PowerUpEnemyLootConcrete : PowerUpConcreteBase
{
    protected override void Apply(float dropChance)
    {
        Enemy.SetEnemyCoinDropChance(dropChance);
    }
}
