using UnityEngine;

/// <summary>
/// This class handles the player's weapon system, including equipping weapons, handling attack inputs, and managing weapon states.
/// It provides methods to equip weapons, process attack inputs, and interact with the current weapon's functionality.
/// </summary>
public class PlayerWeaponController : MonoBehaviour
{

#region Fields

    private Player _player;

#endregion
#region Methods

    public void Initialize(Player player)
    {
        _player = player;
        EquipDefaultWeapon();
    }

    private void EquipDefaultWeapon()
    {
        IWeapon weapon = GetComponent<IWeapon>();
        if (weapon != null)
            EquipWeapon(weapon);
    }

    /// <summary>
    /// Puts the body in the pose of the given weapon: the controller picks the layer
    /// with the AnimID parameter (0 = unarmed, so the Base layer takes over) and the
    /// weapon's mesh shows up in the character's rig. Passing null takes the weapons
    /// away: the body goes back to the Base layer and the meshes go out of sight.
    /// </summary>
    public void EquipWeapon(IWeapon weapon)
    {
        // The weapon that was held leaves with its mesh: the rig keeps the mesh of
        // every weapon, so two of them would be showing at the same time.
        CurrentWeapon?.OnUnequip();
        CurrentWeapon?.SetMeshVisible(false);

        CurrentWeapon = weapon;
        weapon?.Initialize(_player);
        weapon?.SetMeshVisible(true);
        CurrentWeapon?.OnEquip();

        ApplyAnimatorWeapon();
    }

    /// <summary>
    /// Tells the animator which weapon the body is holding. The controller picks the
    /// layer with the AnimID parameter (0 = unarmed, so the Base layer takes over).
    /// </summary>
    private void ApplyAnimatorWeapon()
    {
        if (_player == null || _player.animator == null) return;

        _player.animator.SetInteger(PlayerAnimator.AnimIdHash, CurrentWeapon?.AnimatorId ?? 0);
    }

    public void OnAttackInput() => OnAttackInput(Vector3.zero);

    /// <summary>
    /// Starts a light attack towards aim (zero keeps the current facing). The player only
    /// turns when the attack goes through: a press eaten by the cooldown must not spin them.
    /// </summary>
    public void OnAttackInput(Vector3 aim)
    {
        if (CurrentWeapon == null) return;

        if (!CurrentWeapon.CanAttack) return;

        _player.FaceDirection(aim);
        CurrentWeapon.OnAttackInput();
        _player.SwitchState(Player.PlayerState.Attacking);
    }

    public void OnHeavyAttackInput() => OnHeavyAttackInput(Vector3.zero);

    /// <summary>Starts the heavy attack towards aim (zero keeps the current facing).</summary>
    public void OnHeavyAttackInput(Vector3 aim)
    {
        if (CurrentWeapon == null) return;
        if (!CurrentWeapon.CanUseSpecial) return;

        _player.FaceDirection(aim);
        CurrentWeapon.OnHeavyAttackInput();
        _player.SwitchState(Player.PlayerState.SpecialAttacking);
    }

    public void OnAnimationEvent(string evt)
    {
        CurrentWeapon?.OnAnimationEvent(evt);
    }

    public void OnDamageReceived(float dmg)
    {
        CurrentWeapon?.OnDamageReceived();
    }

    public float GetPlayerDamage()
    {
        return CurrentWeapon?.GetDamage() ?? 0f;
    }

    public float GetPlayerLastAttackTime()
    {
        return CurrentWeapon?.LastAttackTime ?? 0f;
    }

    public bool ShouldResetCombo()
    {
        return CurrentWeapon?.ShouldResetCombo() ?? false;
    }

    // Weapon-specific timers and combo management are handled through IWeapon interface methods.
    public void TickWeapon()
    {
        CurrentWeapon?.TickTimers();
    }

    public void ResetCombo()
    {
        CurrentWeapon?.ResetCombo();
    }

#endregion
#region Properties

    public IWeapon CurrentWeapon { get; private set; }

#endregion

}
