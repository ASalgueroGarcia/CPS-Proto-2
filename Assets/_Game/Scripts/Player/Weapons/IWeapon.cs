/// <summary>
/// Interface for player weapons, defining the required methods and properties for weapon behavior.
/// </summary>
public interface IWeapon
{
    string Name { get; }

    /// <summary>
    /// Id of this weapon in the animator controller (0 = unarmed). It is the AnimID
    /// parameter: it is what makes the controller switch the body to the weapon's layer.
    /// </summary>
    int AnimatorId { get; }

    /// <summary>
    /// Index of the controller layer that plays this weapon's animations, resolved when
    /// the weapon is equipped. The attack states live there, not on the Base layer.
    /// </summary>
    int AnimatorLayerIndex { get; }

    float BaseDamage { get; set; }
    float BaseCritChance { get; set; }

    float SpecialTimer { get; }
    float SpecialCooldown { get; }
    bool CanUseSpecial { get; }
    float AttackAnimationSpeed { get; }
    float SpecialAnimationSpeed { get; }

    float LastAttackTime { get; }
    int CurrentComboStep { get; }
    bool HasActiveHitbox { get; }

    bool CanAttack { get; }
    float AttackCooldownRemaining { get; }

    void TickTimers();
    void ResetCombo();

    void Initialize(Player player);
    void OnEquip();
    void OnUnequip();

    /// <summary>
    /// Shows or hides the weapon's mesh in the character's rig. The rig keeps the mesh
    /// of every weapon, so the ones that are not held have to be taken out of sight:
    /// the AnimID picks the animation layer, the mesh is what the eye sees.
    /// </summary>
    void SetMeshVisible(bool visible);

    void OnAttackInput();
    void OnHeavyAttackInput();

    void OnAnimationEvent(string evt);

    void OnDamageReceived();

    bool ShouldResetCombo();
    float GetDamage();
}
