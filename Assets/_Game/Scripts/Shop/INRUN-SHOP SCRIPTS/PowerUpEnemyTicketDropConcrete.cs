using UnityEngine;

public class PowerUpEnemyTicketDropConcrete : PowerUpConcreteBase
{
    [SerializeField] private GameObject ticketPrefab;

    protected override void Apply(float dropChance)
    {
        if (ticketPrefab == null)
        {
            return;
        }
        Enemy.SetEnemyTicketDropChance(dropChance, ticketPrefab);
    }
}
