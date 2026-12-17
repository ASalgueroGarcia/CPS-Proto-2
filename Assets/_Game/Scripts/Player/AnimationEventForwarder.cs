using UnityEngine;

public class AnimationEventForwarder : MonoBehaviour
{
    private Player player;

    private void Awake()
    {
        player = GetComponentInParent<Player>();
    }

    public void EnableHitbox() => player?.OnAnimationEvent("EnableHitbox");
    public void EnableHitbox12() => player?.OnAnimationEvent("EnableHitbox12");
    public void EnableHitbox3() => player?.OnAnimationEvent("EnableHitbox3");
    public void DisableHitbox() => player?.OnAnimationEvent("DisableHitbox");
    public void ExecuteSpecialAttackDamage() => player?.OnAnimationEvent("ExecuteHeavyDamage");

    // The light attack clips bake an OpenComboWindow event into the animation (it is in the
    // FBX import settings of Sarah.fbx and Main_Char.fbx). The combo window itself is gone:
    // the grace period is the only clock that ends a chain (see WeaponComboSystem). The
    // receiver still has to exist, otherwise Unity logs "AnimationEvent has no receiver"
    // every time an attack reaches that frame.
    public void OpenComboWindow() => player?.OnAnimationEvent("OpenComboWindow");

    public void ReturnToIdle() => player?.OnAnimationEvent("ReturnToIdle");
}
