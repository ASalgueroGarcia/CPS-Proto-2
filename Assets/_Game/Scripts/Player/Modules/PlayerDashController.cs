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

    [Header("PowerUps Settings")]
    [SerializeField] private float dashHitRadius = 0.8f;
    [SerializeField] private float dashAOERadius = 2.0f;

    public event Action DashFinished;
    
    private Vector3 _dashDirection = Vector3.zero;
    private float _dashTimer = 0f;
    private readonly List<Health> _dashHitTargets = new List<Health>();
    private float _dashDamage;
    private float _dashAOEDamage;
    private float _dashDistanceMultiplier = 1f;
    private float _dashCooldown = 0f;
    private float _nextDashTime = 0f;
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
        _player.PitFall?.RecordSafePositionBeforeDash();

        _dashDirection = ResolveDirection(moveDirection);
        _dashTimer = _player.dashDuration * _dashDistanceMultiplier;
        _dashDirection.y = 0;
        // The turn is instant: easing it in left the player dashing one way and looking another.
        _player.transform.rotation = Quaternion.LookRotation(_dashDirection, Vector3.up);
        _dashHitTargets.Clear();

        Sfx.Play(SoundId.PlayerDash);

        if (dashTrail != null)
        {
            dashTrail.Clear();
            dashTrail.emitting = true;
        }

        // The controller enters the dash with the Dashing trigger, not with a bool. The
        // layer that is not driving the body sits in an empty state that does not listen
        // to the trigger, so it always reaches the layer that plays the dash.
        if (Animator != null) Animator.SetTrigger(PlayerAnimator.DashingHash);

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

    /// <summary>
    /// The direction held right now, or else the last one the player asked for. The facing is
    /// only for a player who has not moved yet: an attack can leave them looking elsewhere.
    /// </summary>
    private Vector3 ResolveDirection(Vector3 moveDirection)
    {
        if (moveDirection != Vector3.zero) return moveDirection;

        Vector3 lastInput = _player.Locomotion.LastInputDirection;
        return lastInput != Vector3.zero ? lastInput : _player.transform.forward;
    }

    public bool IsDashFinished()
    {
        return _dashTimer <= 0f;
    }

    public void SetDashDamage(float damage)
    {
        _dashDamage = Mathf.Max(_dashDamage, damage);
    }

    public void SetDashAOEDamage(float AOEdamage)
    {
        _dashAOEDamage = Mathf.Max(_dashAOEDamage, AOEdamage);
    }

    public void MultiplyDashDistance(float multiplier)
    {
        _dashDistanceMultiplier *= Mathf.Max(multiplier, 0f);
    }

    /// <summary>The dash with no item bought: no damage, no AOE, base distance, no cooldown.</summary>
    public void ResetPowerUpModifiers()
    {
        _dashDamage = 0f;
        _dashAOEDamage = 0f;
        _dashDistanceMultiplier = 1f;
        _dashCooldown = 0f;
    }

    public void EndDash()
    {
        _nextDashTime = Time.time + _dashCooldown; // 0 without the item.
        DamageEnemiesInDashAOE();
        _dashHitTargets.Clear();

        if (dashTrail != null)
        {
            dashTrail.Clear();
            dashTrail.emitting = false;
        }

        // The trigger is consumed by the transition that starts the dash. Clearing it here
        // is the safety net for a dash that was cut before the animator picked it up.
        if (Animator != null) Animator.ResetTrigger(PlayerAnimator.DashingHash);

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
    public float DistanceMultiplier => _dashDistanceMultiplier;
    public float Cooldown => _dashCooldown;
    public float Damage => _dashDamage;

    private Health PlayerHealth => _player.playerHealth;
    private Animator Animator => _player.animator;

    private void DamageEnemiesAlongDash()
    {
        if (_dashDamage <= 0f){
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
            if (enemyHealth == null || _dashHitTargets.Contains(enemyHealth)) continue;

            _dashHitTargets.Add(enemyHealth);
            enemyHealth.TakeDamage(_dashDamage, _player.transform.position);
        }
    }

    private void DamageEnemiesInDashAOE()
    {
        if (_dashAOEDamage <= 0f)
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
                _dashAOEDamage,
                _player.transform.position);
        }
    }

    /// <summary>Lets the player dash again right away.</summary>
    public void ClearCooldown() => _nextDashTime = 0f;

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
        _dashCooldown +=Mathf.Max(0f, s);
    }
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, dashAOERadius);
    }
#endregion

}
