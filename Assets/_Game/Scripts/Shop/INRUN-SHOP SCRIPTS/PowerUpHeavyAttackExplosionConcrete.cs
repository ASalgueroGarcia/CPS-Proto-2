using System.Collections.Generic;
using UnityEngine;

public class PowerUpHeavyAttackExplosionConcrete : PowerUpConcreteBase
{
    [SerializeField] private ScissorsWeapon s;

    [Header("HEAVY ATTACK EXPLOSION SETTINGS")]
    [SerializeField] private float explosionRadius = 5f;//
    [SerializeField] private float explosionDamage = 0f;
    [SerializeField] private string enemyLayer = "Enemy";//only the enemies.


    [Header("HEAVY ATTACK EXPLOSION VISUALS SETTINGS")]
    [SerializeField] private GameObject vfxExplosion;
    [SerializeField] private float vfxLifetime = 1f;

    private bool sb = false;
    private int enemyLayerMask =0;
    private float baseExplosionDamage; // the Inspector value, before any item

    private void Awake()
    {
        enemyLayerMask = LayerMask.GetMask(enemyLayer);
        baseExplosionDamage = explosionDamage;
    }
    protected override void OnEnable()
    {
        base.OnEnable();
        if (explosionDamage > 0f)
        {
            Subscribe();
        }
    }

    protected override void Start()
    {
        base.Start();

        PlayerStatsManager st = PlayerStatsManager.Instance;
        if (st == null)
        {
            return;
        }

        for (int i = 0; i < st.InventoryItems.Count; i++)
        {
            PowerUpData powerUp = st.InventoryItems[i];
            if (powerUp == null || powerUp.effects == null)
            {
                continue;
            }
            for (int j = 0; j < powerUp.effects.Length; j++)
            {
                if (powerUp.effects[j].type ==PowerUpData.PowerUpType.HeavyAttackExplosion)
                {
                    Apply(powerUp.effects[j].value);
                }
            }
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        Unsubscribe();
    }

    protected override void Apply(float damageToApply)
    {
        explosionDamage += damageToApply;
        Subscribe();
    }

    // Back to the Inspector value: still subscribed, but Explode does nothing at 0 damage.
    public override void ResetEffect()
    {
        explosionDamage = baseExplosionDamage;
    }

    private void Subscribe()
    {
        if (sb)
        {
            return;
        }
        if (s == null)
        {
            s = FindFirstObjectByType<ScissorsWeapon>();
        }
        if (s == null)
        {
            return;
        }
        s.OnHeavyAttackPerformed += Explode;
        sb = true;
    }
    private void Unsubscribe()
    {
        if (sb && s != null)
        {
            s.OnHeavyAttackPerformed -= Explode;
        }
        sb = false;
    }

    private void Explode(Transform player)
    {
        if (explosionDamage <= 0f || player == null)
        {
            return;
        }
        Vector3 center = player.position;
        Collider[] hits = Physics.OverlapSphere(center, explosionRadius, enemyLayerMask);
        List<Health> damaged = new List<Health>();

        for (int i = 0; i < hits.Length; i++)
        {
            Health h = hits[i].GetComponentInParent<Health>();
            if (h == null || damaged.Contains(h))
            {
                continue;
            }
            damaged.Add(h);
            h.TakeDamage(explosionDamage, center);
        }

        if (vfxExplosion != null)
        {
            GameObject vfx = Instantiate(vfxExplosion, center, Quaternion.identity);
            Destroy(vfx, vfxLifetime);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.4f);
        Transform t = s != null ? s.transform : transform;
        Gizmos.DrawWireSphere(t.position, explosionRadius);
    
    }
}