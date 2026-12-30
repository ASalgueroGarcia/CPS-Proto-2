using UnityEngine;

/// <summary>
/// The player snaps to face the input direction. This turns the model after it over a short time instead, so an
/// instant 180° doesn't whip the scarf's cloth through the body. Visual only: movement, hitboxes and attacks keep
/// the player's own (snapped) facing. It also tips the model into the turns the player asks for.
/// </summary>
public class ModelTurnSmoother : MonoBehaviour, ILeanListener, ITeleportListener
{
    [Tooltip("Seconds the model takes to follow a 180° turn of the player (0 = snap with it).")]
    [SerializeField, Min(0f)] private float turnTime = 0.1f;

    private Quaternion restLocalRotation;
    private Quaternion rotation;
    private float lean;

    private void Awake()
    {
        restLocalRotation = transform.localRotation;
    }

    private void OnEnable()
    {
        rotation = TargetRotation;
    }

    public void SetLean(float degrees) => lean = degrees;

    public void OnTeleported()
    {
        rotation = TargetRotation;
        transform.rotation = rotation;
    }

    private void LateUpdate()
    {
        Quaternion target = TargetRotation;
        rotation = turnTime > 0f ? Quaternion.RotateTowards(rotation, target, 180f / turnTime * Time.deltaTime) : target;
        // On top of the turn and never stored in it, so the lean cannot build up. It pivots on the feet.
        transform.rotation = rotation * Quaternion.Inverse(restLocalRotation) * Quaternion.AngleAxis(-lean, Vector3.forward) * restLocalRotation;
    }

    private Quaternion TargetRotation => transform.parent != null ? transform.parent.rotation * restLocalRotation : restLocalRotation;
}
