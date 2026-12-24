#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

public partial class CaterpillarStateMachine
{
    /// <summary>Starts a slam now, whatever the distance and the cooldown. Ignored while one is in progress.</summary>
    public void StartWindup(Vector3 currentPosition, Vector3 playerPosition)
    {
        if (!CanMove && Phase != CaterpillarPhase.Hold) return;

        IsAware = true;
        CooldownRemaining = 0f;
        UpdateTrackedDirection(currentPosition, playerPosition);
        EnterWindup(currentPosition, playerPosition);
    }
}
#endif
