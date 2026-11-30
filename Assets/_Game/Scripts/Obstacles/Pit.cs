using UnityEngine;

// Block ground-based movement (Player, Enemies) but allow projectiles to pass over them.
public class Pit : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if(other.CompareTag("Player") || other.CompareTag("Enemy"))
        {
            Health h = other.GetComponent<Health>();
            if(h != null)
            {
                PlayerStatsManager stats = PlayerStatsManager.Instance;
                if (other.CompareTag("Player"))
                {
                    if (stats != null && stats.TrapImmunity)
                    {
                        return;
                    }

                    h.TakeDamage(100);//instakill.
                }
                else if (other.CompareTag("Enemy"))
                {
                    float damageToDeal = 100f;
                    if (stats != null)
                    {
                        damageToDeal *= stats.EnemyTrapDamageMultiplier;
                    }

                    h.TakeDamage(damageToDeal);
                }
            }
        }
    }
}
