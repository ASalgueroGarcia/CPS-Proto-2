using UnityEngine;

public class Breakable_Objects : MonoBehaviour, IBreakable
{
    [Header("General Settings")]
    [SerializeField] private int hp = 2;

    public void TakeDamage(int dmg)
    {
        Sfx.Play(SoundId.BreakableHit);
        hp -= dmg;
        if (hp <= 0)
        {
            Sfx.Play(SoundId.ObjectBreak);
            Destroy(gameObject);
        }
    }

    public void TryBreakOnPlayerContact()
    {
        PlayerStatsManager stats = PlayerStatsManager.Instance;
        if (stats != null && stats.BreakablesOnTouch)
        {
            TakeDamage(hp);
        }
    }

    private void OnCollisionEnter(Collision c)
    {
        if (!c.gameObject.CompareTag("Player") && !c.gameObject.CompareTag("Enemy"))
        {
            return;
        }

        if (c.gameObject.TryGetComponent(out Player player))
        {
            PlayerStatsManager s = PlayerStatsManager.Instance;
            if (s != null && s.BreakablesOnTouch)
            {
                TakeDamage(hp);
                return;
            }
            TakeDamage((int)player.GetPlayerDamage());
        }
    }

}