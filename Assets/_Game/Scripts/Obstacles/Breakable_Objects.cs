using UnityEngine;

public class Breakable_Objects : MonoBehaviour, IBreakable
{
    [Header("General Settings")]
    [SerializeField] private int hp = 2;

    [Header("SFX Settings")]
    [SerializeField] private AudioClip hitImpactClip;

    public void TakeDamage(int dmg)
    {
        if (SoundManager.Instance != null && hitImpactClip != null) SoundManager.Instance.PlaySound(hitImpactClip);
        hp -= dmg;
        if (hp <= 0)
        {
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