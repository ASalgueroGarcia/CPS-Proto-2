using UnityEngine;

/// <summary>
/// The contract with the player's animator controller (AnimCtrl_Sarah).
///
/// The controller is layered by weapon: the Base layer carries the unarmed clips and
/// every weapon owns a layer, selected with the AnimID parameter (0 = unarmed). The
/// parameter and state names live here so a controller change is a one-file change
/// instead of a hunt through the player code.
/// </summary>
public static class PlayerAnimator
{
    // Parameters of the controller.
    public const string AnimIdParameter = "AnimID";
    public const string IsMovingParameter = "isMoving";
    public const string DashingParameter = "Dashing";
    public const string PickupParameter = "Pickup";
    public const string DamageParameter = "Damaged";

    // The layer of the unarmed body. The weapon layers are looked up by name.
    public const int BaseLayerIndex = 0;
    public const string ScissorsLayer = "Scissors";

    // States of the Scissors layer: the weapon's own animations.
    public const string Attack01State = "Scissor_Attack_01";
    public const string Attack02State = "Scissor_Attack_02";
    public const string Attack03State = "Scissor_Attack_03";
    public const string StrongAttackState = "Scissor_Attack_Strong";

    public static readonly int AnimIdHash = Animator.StringToHash(AnimIdParameter);
    public static readonly int IsMovingHash = Animator.StringToHash(IsMovingParameter);
    public static readonly int DashingHash = Animator.StringToHash(DashingParameter);
    public static readonly int PickupHash = Animator.StringToHash(PickupParameter);
    public static readonly int DamagedHash = Animator.StringToHash(DamageParameter);
    
    /// <summary>
    /// Index of the layer that plays the given weapon's clips. Falls back to the Base
    /// layer when the controller does not have it: the weapon then animates with the
    /// unarmed clips instead of leaving the state machine with no layer to read.
    /// </summary>
    public static int LayerIndex(Animator animator, string layerName)
    {
        if (animator == null) return BaseLayerIndex;

        int index = animator.GetLayerIndex(layerName);
        if (index < 0)
        {
            Debug.LogWarning($"[Animator] '{animator.name}' has no '{layerName}' layer: the weapon animations won't play.");
            return BaseLayerIndex;
        }

        return index;
    }
}
