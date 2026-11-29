using UnityEngine;
using System.Collections.Generic;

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

    private Vector3 _dashDirection = Vector3.zero;
    private float _dashTimer = 0f;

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

        _dashDirection = moveDirection != Vector3.zero ? moveDirection : _player.transform.forward;
        _dashTimer = _player.dashDuration;
        _dashDirection.y = 0;

        if (SoundManager.Instance != null && dashClips != null && dashClips.Count > 0)
            SoundManager.Instance.PlayRandomSound(dashClips);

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
        _dashTimer -= Time.deltaTime;
    }

    public bool IsDashFinished()
    {
        return _dashTimer <= 0f;
    }

    public void EndDash()
    {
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

    private Health PlayerHealth => _player.playerHealth;
    private Animator Animator => _player.animator;

#endregion

}
