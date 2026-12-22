using UnityEngine;

public class PlayerAttackingState : PlayerStateBase
{

#region Properties

    /// <summary>
    /// The attack states live on the weapon's layer of the controller, not on the Base
    /// layer: reading layer 0 would always report "not attacking" and cancel the attack
    /// on the very next frame.
    /// </summary>
    private int AttackLayer => player.Weapon?.CurrentWeapon?.AnimatorLayerIndex ?? PlayerAnimator.BaseLayerIndex;

#endregion

    public override void Tick()
    {
        if (Player.IsPaused) return;

        if (player.CheckHeavyAttackInput()) return;
        if (player.CheckAttackInput()) return;

        // Fallback: If the player is no longer in an attack animation, switch to idle state
        UnityEngine.Animator anim = player.animator;
        int layer = AttackLayer;
        if (anim == null || anim.IsInTransition(layer)) return;

        UnityEngine.AnimatorStateInfo info = anim.GetCurrentAnimatorStateInfo(layer);
        bool stillInAttackClip = info.IsName(PlayerAnimator.Attack01State) ||
                                 info.IsName(PlayerAnimator.Attack02State) ||
                                 info.IsName(PlayerAnimator.Attack03State);
        if (!stillInAttackClip)
            player.SwitchState(Player.PlayerState.Idle);

        // The swing keeps the aim it started with: turning with the move keys mid-swing threw
        // the hit off where the player aimed. The input is still read so the run picks up
        // as soon as the attack ends.
        Vector2 input = player.ReadMoveInput();
        Modules.Locomotion.UpdateFromInput(input, rotate: false);
    }

    // Ensure the hitbox is killed on any exit path (combo end, heavy attack interrupt, etc.)
    public override void Exit()
    {
        Modules.Weapon.OnAnimationEvent("DisableHitbox");
        Modules.Locomotion?.StopLunge();
    }
}

