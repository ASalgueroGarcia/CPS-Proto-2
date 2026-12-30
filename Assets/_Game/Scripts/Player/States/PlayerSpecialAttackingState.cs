using UnityEngine;

public class PlayerSpecialAttackingState : PlayerStateBase
{

    /// <summary>
    /// The strong attack plays on the weapon's layer of the controller, not on the Base
    /// layer: reading layer 0 would always report "not attacking" and cancel it.
    /// </summary>
    private int AttackLayer => player.Weapon?.CurrentWeapon?.AnimatorLayerIndex ?? PlayerAnimator.BaseLayerIndex;

    public override void Tick()
    {
        if (Modules.Locomotion != null)
            Modules.Locomotion.SetMoveDirection(Vector3.zero);

        // Fallback: If the player is no longer in a heavy attack animation, switch to idle state
        Animator anim = player.animator;
        int layer = AttackLayer;
        if (anim == null || anim.IsInTransition(layer)) return;

        AnimatorStateInfo info = anim.GetCurrentAnimatorStateInfo(layer);
        if (!info.IsName(PlayerAnimator.StrongAttackState))
            player.SwitchState(Player.PlayerState.Idle);
    }

    // Defense in depth: kill any residual hitbox on exit.
    public override void Exit()
    {
        Modules.Weapon.OnAnimationEvent("DisableHitbox");
        Modules.Locomotion?.StopLunge();
    }
}
