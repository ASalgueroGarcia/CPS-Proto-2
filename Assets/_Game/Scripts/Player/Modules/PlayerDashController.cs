using UnityEngine;
using System.Collections.Generic;
using System;

/// <summary>
/// This class handles the player's dash ability, including movement, invulnerability, and visual/audio effects during the dash.
/// References to Health and Animator are delegated to the Player facade.
/// Dash tunables (speed, duration) are read from the shared PlayerConfig ScriptableObject.
/// </summary>
public class PlayerDashController : MonoBehaviour
{

#region Fields

    [Header("References")]
    [SerializeField] private TrailRenderer dashTrail;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private List<AudioClip> dashClips;

    [Header("PowerUps Settings")]
    [SerializeField] private float dashHitRadius = 0.8f;
    [SerializeField] private float dashAOERadius = 2.0f;

    public event Action DashFinished;
    private Vector3 _dashDirection = Vector3.zero;
    private float _dashTimer = 0f;
    private readonly List<Health> dashHitTargets = new List<Health>();
    private float dashDamage;
    private float dashAOEDamage;
    private float dashDistanceMultiplier = 1f;
    private float dashCooldown = 0f;
    private float _nextDashTime = 0f;
    private static readonly int IsDashingHash = Animator.StringToHash("IsDashing");
    private Player _player;

#endregion
#region Methods

    public void Initialize(Player player)
    {
        _player = player;
        if (dashTrail == null) dashTrail = GetComponent<TrailRenderer>();
    }

    public void StartDash(Vector3 moveDirection)
    {
        _dashDirection = moveDirection != Vector3.zero ? moveDirection : _player.transform.forward;
        _dashTimer = _player.dashDuration * dashDistanceMultiplier;
        _dashDirection.y = 0;
        dashHitTargets.Clear();

        if (SoundManager.Instance != null && dashClips != null && dashClips.Count > 0)
            SoundManager.Instance.PlayRandomSound(dashClips);

        if (dashTrail != null)
        {
            dashTrail.Clear();
            dashTrail.emitting = true;
        }

        if (Animator != null) Animator.SetBool(IsDashingHash, true);

        if (PlayerHealth != null)
            PlayerHealth.SetStateInvulnerability(true);

        int enemyLayerIndex = LayerMask.NameToLayer("Enemy");
        if (enemyLayerIndex != -1) Physics.IgnoreLayerCollision(_player.gameObject.layer, enemyLayerIndex, true);
    }

    public void Tick()
    {
        _player.Locomotion.SetMoveDirection(_dashDirection * _player.dashSpeed);
        DamageEnemiesAlongDash();
        _dashTimer -= Time.deltaTime;
    }

    public bool IsDashFinished()
    {
        return _dashTimer <= 0f;
    }

    public void SetDashDamage(float damage)
    {
        dashDamage = Mathf.Max(dashDamage, damage);
    }

    public void SetDashAOEDamage(float AOEdamage)
    {
        dashAOEDamage = Mathf.Max(dashAOEDamage, AOEdamage);
    }

    public void MultiplyDashDistance(float multiplier)
    {
        dashDistanceMultiplier *= Mathf.Max(multiplier, 0f);
    }

    public void EndDash()
    {
        _nextDashTime = Time.time + dashCooldown; // 0 without the item.
        DamageEnemiesInDashAOE();
        dashHitTargets.Clear();

        if (dashTrail != null)
        {
            dashTrail.Clear();
            dashTrail.emitting = false;
        }

        if (Animator != null) Animator.SetBool(IsDashingHash, false);

        // The dash velocity must not carry over: the player goes back to the movement ramp.
        if (_player.Locomotion != null) _player.Locomotion.ClearMoveOverride();

        if (PlayerHealth != null)
            PlayerHealth.SetStateInvulnerability(false);

        int enemyLayerIndex = LayerMask.NameToLayer("Enemy");
        if (enemyLayerIndex != -1) Physics.IgnoreLayerCollision(_player.gameObject.layer, enemyLayerIndex, false);
    }

#endregion
#region Properties

    public Vector3 CurrentDirection => _dashDirection;
    public float DashTimer => _dashTimer;

    private Health PlayerHealth => _player.playerHealth;
    private Animator Animator => _player.animator;

    private void DamageEnemiesAlongDash()
    {
        if (dashDamage <= 0f){
            return;
        }

        Collider[] hits = Physics.OverlapSphere(
            _player.transform.position,
            dashHitRadius,
            _player.enemyLayer,
            QueryTriggerInteraction.Collide);

        foreach (Collider hit in hits)
        {
            Health enemyHealth = hit.GetComponentInParent<Health>();
            if (enemyHealth == null || dashHitTargets.Contains(enemyHealth)) continue;

            dashHitTargets.Add(enemyHealth);
            enemyHealth.TakeDamage(dashDamage, _player.transform.position);
        }
    }

    private void DamageEnemiesInDashAOE()
    {
        if (dashAOEDamage <= 0f)
            return;

        Collider[] hits = Physics.OverlapSphere(
            _player.transform.position,
            dashAOERadius,
            _player.enemyLayer,
            QueryTriggerInteraction.Collide);

        List<Health> damagedEnemies = new List<Health>();

        foreach (Collider hit in hits)
        {
            Health enemyHealth = hit.GetComponentInParent<Health>();

            if (enemyHealth == null ||
                damagedEnemies.Contains(enemyHealth))
            {
                continue;
            }

            damagedEnemies.Add(enemyHealth);
            enemyHealth.TakeDamage(
                dashAOEDamage,
                _player.transform.position);
        }
    }

    public bool CanDash()
    {
        if (Time.time >= _nextDashTime)
        {
            return true;
        }
        return false;
    }
    public void DashCooldown(float s)
    {
        dashCooldown +=Mathf.Max(0f, s);
    }
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, dashAOERadius);
    }
#endregion

}
