using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ExplodingTrap : MonoBehaviour, IExplosive
{
    /// <summary>
    /// How much the blast pushes upwards, relative to the horizontal push. Kept small so the
    /// explosion lifts the player a little instead of throwing them into the sky.
    /// </summary>
    private const float LiftFactor = 0.25f;

    [Header("DAMAGE SETTINGS")]
    [SerializeField] private float damageToPlayer = 40f;
    [SerializeField] private float damageToEnemy = 50f;

    [Header("EXPLODING TRAP SETTINGS")]
    [SerializeField] private float explosionRadius = 5.0f;
    [SerializeField] private float delayBetweenTrigger = 1.5f;
    [SerializeField] private float knockbackEffect = 10.0f;

    [Header("VFX")]
    [SerializeField] private ParticleSystem explosionEffectRef;
    [SerializeField] private float expTime = 2.0f;
    [SerializeField] private Renderer trapRender;
    
    private bool _isTriggered = false;
    private bool _exploded;

    /// <summary>Explodes at once, without the fuse. Used when an enemy is knocked into it.</summary>
    public void Detonate()
    {
        StopAllCoroutines();
        _isTriggered = true;
        Explode();
    }

    // detect -> player or enemy tag.
    private void OnTriggerEnter(Collider other)
    {
        if (_isTriggered)return;

        if (other.CompareTag("Player") || other.CompareTag("Enemy"))
        {
            float distanceToEnter = Vector3.Distance(other.transform.position, transform.position);
            if (distanceToEnter > explosionRadius)
            {
                return;
            }

            StartCoroutine(ExplodeC());
            _isTriggered = true;
        }
    }

    IEnumerator ExplodeC()
    {
        if (trapRender != null){
            trapRender.material.color = Color.yellow;
        }

        if (trapRender != null){
            trapRender.material.color = Color.red;
        }

        yield return new WaitForSeconds(delayBetweenTrigger);
        Explode();
    }

    private void Explode()
    {
        if (_exploded) return;
        _exploded = true;

        if(explosionEffectRef != null)
        {
            ParticleSystem ef= Instantiate(explosionEffectRef, transform.position, Quaternion.identity);
            ef.Play();
            Sfx.Play(SoundId.Explosion);
            Destroy(ef.gameObject,expTime);
        }

        Collider[] hits = Physics.OverlapSphere(transform.position, explosionRadius);
        bool playerHit = false;
        var damagedEnemies = new HashSet<Health>();
        for (int i = 0; i < hits.Length; i++)
        {
            // The player has several colliders (body, model, hitboxes), so the same explosion
            // would knock it back once per collider. Only the first one counts.
            if (hits[i].CompareTag("Player"))
            {
                if (playerHit) continue;
                playerHit = true;

                Vector3 dir = (hits[i].transform.position - transform.position).normalized;
                // A little lift, so the blast reads as an explosion and not just a shove.
                Vector3 pushDir = (dir + Vector3.up * LiftFactor).normalized;

                PlayerStatsManager s = PlayerStatsManager.Instance;
                if (s == null || !s.TrapImmunity)
                {
                    hits[i].GetComponent<Health>()?.TakeDamage(damageToPlayer);
                }
                var playerController = hits[i].GetComponent<Player>();
                if (playerController != null)
                {
                    playerController.ApplyKnockback(pushDir, knockbackEffect, 0.2f);
                }
            }
            else if (hits[i].CompareTag("Enemy"))
            {
                Vector3 dir = (hits[i].transform.position - transform.position).normalized;
                Vector3 pushDir = (dir + Vector3.up * LiftFactor).normalized;

                // The Health may sit above the collider (the Caterpillar's pieces), and counts once.
                Health enemyHealth = hits[i].GetComponentInParent<Health>();
                if (enemyHealth != null && damagedEnemies.Add(enemyHealth))
                {
                    float damageToDeal = damageToEnemy;
                    PlayerStatsManager stats = PlayerStatsManager.Instance;
                    if (stats != null)
                    {
                        damageToDeal = damageToDeal * stats.EnemyTrapDamageMultiplier;
                    }
                    enemyHealth.TakeDamage(damageToDeal);
                }
                Rigidbody rb = hits[i].GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.AddForce(pushDir * knockbackEffect, ForceMode.Impulse);
                }
            }
        }
        Destroy(gameObject);
    }
}