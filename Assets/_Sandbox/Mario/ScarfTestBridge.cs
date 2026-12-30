using UnityEngine;

/// <summary>
/// Sandbox bridge: drives Player's AnimCtrl_Sarah ("isMoving" / "Dashing") from
/// CostumeTestMover's course steps and forwards Teleported events to ITeleportListener
/// components under this character (such as ScarfBoneResolver).
/// </summary>
[RequireComponent(typeof(CostumeTestMover))]
public class ScarfTestBridge : MonoBehaviour
{
    private static readonly int IsMovingHash = Animator.StringToHash("isMoving");
    private static readonly int DashingHash = Animator.StringToHash("Dashing");

    private CostumeTestMover mover;
    private Animator animator;
    private ITeleportListener[] teleportListeners;
    private string lastStep;

    private void Awake()
    {
        mover = GetComponent<CostumeTestMover>();
        animator = GetComponentInChildren<Animator>(true);
        teleportListeners = GetComponentsInChildren<ITeleportListener>(true);
    }

    private void OnEnable()
    {
        if (mover != null) mover.Teleported += OnTeleported;
    }

    private void OnDisable()
    {
        if (mover != null) mover.Teleported -= OnTeleported;
    }

    private void Update()
    {
        if (animator == null || mover == null) return;

        string step = mover.CurrentStep;
        bool moving = step == "Walk" || step == "WalkBack" || step == "Dash";
        animator.SetBool(IsMovingHash, moving);

        if (step == "Dash" && lastStep != "Dash")
            animator.SetTrigger(DashingHash);

        lastStep = step;
    }

    private void OnTeleported()
    {
        if (teleportListeners == null) return;
        for (int i = 0; i < teleportListeners.Length; i++)
            teleportListeners[i].OnTeleported();
    }
}
