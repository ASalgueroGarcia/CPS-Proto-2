using UnityEngine;

/// <summary>
/// Resolved 60 Hz physics parameters consumed by <see cref="ScarfBoneResolver"/>.
/// Computed from the designer-facing 0..1 sliders in <see cref="ScarfStyleConfig"/>
/// so every combination stays inside a tested, non-clipping stability envelope.
/// </summary>
public readonly struct ScarfPhysicsSettings
{
    public readonly float Gravity;
    public readonly float Damping;
    public readonly float Stiffness;
    public readonly float MaxBendAngle;
    public readonly float InertiaDamping;
    public readonly float BackFlowForce;
    public readonly float MoveBackFlowBoost;
    public readonly float WaveFrequency;
    public readonly float WaveSpatialFreq;
    public readonly float WaveSideAmplitude;
    public readonly float MoveWaveSideBoost;

    public ScarfPhysicsSettings(
        float gravity,
        float damping,
        float stiffness,
        float maxBendAngle,
        float inertiaDamping,
        float backFlowForce,
        float moveBackFlowBoost,
        float waveFrequency,
        float waveSpatialFreq,
        float waveSideAmplitude,
        float moveWaveSideBoost)
    {
        Gravity = gravity;
        Damping = damping;
        Stiffness = stiffness;
        MaxBendAngle = maxBendAngle;
        InertiaDamping = inertiaDamping;
        BackFlowForce = backFlowForce;
        MoveBackFlowBoost = moveBackFlowBoost;
        WaveFrequency = waveFrequency;
        WaveSpatialFreq = waveSpatialFreq;
        WaveSideAmplitude = waveSideAmplitude;
        MoveWaveSideBoost = moveWaveSideBoost;
    }
}

/// <summary>
/// Designer-facing style profile for Sarah's scarf.
/// Exposes 5 normalized 0..1 artistic controls that map into verified, anti-clipping physics ranges.
/// Can be edited live in Play Mode or swapped at runtime (e.g. windy zones or alternate outfits)
/// without modifying <c>Player.prefab</c>.
/// </summary>
[CreateAssetMenu(fileName = "ScarfStyle_New", menuName = "Player/Scarf Style Config")]
public class ScarfStyleConfig : ScriptableObject
{
    public const float DefaultWeight = 0.75f;
    public const float DefaultStiffness = 0.50f;
    public const float DefaultMovementResponse = 0.50f;
    public const float DefaultIdleBreeze = 0.25f;
    public const float DefaultWaveSpeed = 0.40f;

    [Header("Scarf Feel (0 - 1)")]
    [Tooltip("0 = light silk, 1 = heavy thick wool. Higher values make the scarf hang heavier and settle faster.")]
    [Range(0f, 1f)]
    public float weight = DefaultWeight;

    [Tooltip("0 = soft and floppy, 1 = thick and structured. Higher values keep wider, firmer curves.")]
    [Range(0f, 1f)]
    public float stiffness = DefaultStiffness;

    [Tooltip("0 = barely reacts when running/dashing, 1 = trails and flows strongly with movement.")]
    [Range(0f, 1f)]
    public float movementResponse = DefaultMovementResponse;

    [Tooltip("0 = completely still while idle, 1 = noticeable continuous breeze sway when standing.")]
    [Range(0f, 1f)]
    public float idleBreeze = DefaultIdleBreeze;

    [Tooltip("0 = slow heavy sway, 1 = faster, livelier ripples.")]
    [Range(0f, 1f)]
    public float waveSpeed = DefaultWaveSpeed;

    public static ScarfPhysicsSettings DefaultPhysics =>
        Evaluate(DefaultWeight, DefaultStiffness, DefaultMovementResponse, DefaultIdleBreeze, DefaultWaveSpeed);

    public ScarfPhysicsSettings Evaluate() =>
        Evaluate(weight, stiffness, movementResponse, idleBreeze, waveSpeed);

    /// <summary>
    /// Maps normalized 0..1 artistic controls into calibrated 60 Hz solver values.
    /// Defaults (0.75, 0.50, 0.50, 0.25, 0.40) reproduce the validated Heavy Wool tuning exactly.
    /// </summary>
    public static ScarfPhysicsSettings Evaluate(
        float weight,
        float stiffness,
        float movementResponse,
        float idleBreeze,
        float waveSpeed)
    {
        float w = Mathf.Clamp01(weight);
        float s = Mathf.Clamp01(stiffness);
        float m = Mathf.Clamp01(movementResponse);
        float b = Mathf.Clamp01(idleBreeze);
        float f = Mathf.Clamp01(waveSpeed);

        return new ScarfPhysicsSettings(
            gravity: Mathf.Lerp(16f, 32f, w),
            damping: Mathf.Lerp(0.20f, 0.50f, w),
            stiffness: Mathf.Lerp(0.04f, 0.22f, s),
            maxBendAngle: Mathf.Lerp(28f, 12f, s),
            inertiaDamping: Mathf.Lerp(0.90f, 0.60f, m),
            backFlowForce: Mathf.Lerp(0.0f, 1.6f, b),
            moveBackFlowBoost: Mathf.Lerp(0.4f, 4.4f, m),
            waveFrequency: Mathf.Lerp(0.8f, 2.8f, f),
            waveSpatialFreq: Mathf.Lerp(0.15f, 0.40f, f),
            waveSideAmplitude: Mathf.Lerp(0.0f, 0.8f, b),
            moveWaveSideBoost: Mathf.Lerp(0.0f, 2.0f, m));
    }

    public void ApplyHeavyWoolPreset()
    {
        weight = DefaultWeight;
        stiffness = DefaultStiffness;
        movementResponse = DefaultMovementResponse;
        idleBreeze = DefaultIdleBreeze;
        waveSpeed = DefaultWaveSpeed;
    }

    public void ApplyCalmPreset()
    {
        weight = 0.85f;
        stiffness = 0.65f;
        movementResponse = 0.25f;
        idleBreeze = 0.05f;
        waveSpeed = 0.25f;
    }

    public void ApplyLightBreezyPreset()
    {
        weight = 0.25f;
        stiffness = 0.30f;
        movementResponse = 0.80f;
        idleBreeze = 0.65f;
        waveSpeed = 0.70f;
    }
}
