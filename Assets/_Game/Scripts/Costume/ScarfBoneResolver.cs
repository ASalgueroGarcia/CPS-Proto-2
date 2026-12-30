using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(50)] // Runs after Animator and ModelTurnSmoother
public class ScarfBoneResolver : MonoBehaviour, ITeleportListener
{
    private const float FixedDt = 1f / 60f;
    private const int MaxStepsPerFrame = 4;

    [Header("Style")]
    [Tooltip("Designer-facing 0-1 feel profile (Weight, Stiffness, Movement, Breeze, Wave Speed). Uses Heavy Wool defaults if unassigned.")]
    [SerializeField] private ScarfStyleConfig styleConfig;

    [Header("Rigging & Collisions")]
    [SerializeField] private Transform scarfRoot; // Scarf_Start
    [Tooltip("Spine_04 or Spine_End: defines the plane that prevents crossing into the chest.")]
    [SerializeField] private Transform torsoRef;
    [SerializeField] private CapsuleCollider[] bodyColliders;

    [Header("Anti-Clipping & Safety")]
    [SerializeField] private float scarfRadius = 0.045f;
    [SerializeField] private float floorMargin = 0.08f;
    [SerializeField] private float backstopOffset = 0.12f;
    [SerializeField] private float backstopHalfWidth = 0.35f;
    [SerializeField] private float teleportThreshold = 1.5f;
    [SerializeField] private float maxStepDisplacement = 0.16f;
    [SerializeField] private bool debug;

    public ScarfStyleConfig StyleConfig => styleConfig;
    public Transform ScarfRoot => scarfRoot;
    public Transform TorsoRef => torsoRef;
    public CapsuleCollider[] BodyColliders => bodyColliders;

    public void SetStyleConfig(ScarfStyleConfig config) => styleConfig = config;

    private Transform[] _bones;
    private float[] _lengthsToNextBone;
    private Vector3[] _positions;
    private Vector3[] _prevPositions;
    private Vector3[] _renderPositions;
    private Vector3[] _localAxes;
    private Quaternion[] _defaultLocalRotations;

    private Vector3 _simAnchor0; // Neck at the last fixed step
    private Vector3 _frameAnchor0; // Neck at the last rendered frame
    private Vector3 _frameAnchor1;
    private Vector3 _bodyOffset; // From the body's current position to where it was at the step being solved
    private float _accumulator;
    private float _simTime;
    private bool _initialized;

    // Debug fields
    private float _realLength;
    private float _currentLength;

    private void Awake()
    {
        if (scarfRoot == null)
        {
            Debug.LogError("[ScarfBoneResolver] scarfRoot (Scarf_Start) is not assigned.", this);
            enabled = false;
            return;
        }

        var list = new List<Transform>();
        Transform current = scarfRoot;
        while (current != null)
        {
            list.Add(current);
            current = current.childCount > 0 ? current.GetChild(0) : null;
        }

        _bones = list.ToArray();
        int count = _bones.Length;

        _lengthsToNextBone = new float[count - 1];
        _localAxes = new Vector3[count - 1];
        _defaultLocalRotations = new Quaternion[count - 1];
        float totalDistance = 0f;

        for (int i = 0; i < _lengthsToNextBone.Length; i++)
        {
            _lengthsToNextBone[i] = Vector3.Distance(_bones[i].position, _bones[i + 1].position);
            _localAxes[i] = _bones[i + 1].localPosition.normalized;
            _defaultLocalRotations[i] = _bones[i].localRotation;
            totalDistance += _lengthsToNextBone[i];
        }

        if (debug)
            Debug.Log($"Bufanda lista: {count} nodos, longitud total = {totalDistance:F2} m");

        _positions = new Vector3[count];
        _prevPositions = new Vector3[count];
        _renderPositions = new Vector3[count];
        _realLength = _currentLength = totalDistance;
    }

    private void OnEnable()
    {
        _initialized = false;
        _accumulator = 0f;
    }

    private void LateUpdate() => Simulate(Time.deltaTime);

    private void Simulate(float deltaTime)
    {
        if (_bones == null) return;

        // First animated frame: warm-start directly into a clean draped pose outside colliders
        if (!_initialized)
        {
            ResetToDrapedPose();
            ApplyToScarf(_positions);
            _initialized = true;
            return;
        }

        float frameDt = Mathf.Min(deltaTime, 0.05f);
        if (frameDt <= 0f) return;

        Vector3 targetAnchor0 = _bones[0].position;
        Vector3 targetAnchor1 = _bones[1].position;

        // Automatic teleport safety net
        if ((targetAnchor0 - _frameAnchor0).sqrMagnitude > teleportThreshold * teleportThreshold)
        {
            ResetToDrapedPose();
            ApplyToScarf(_positions);
            return;
        }

        // Fixed 60 Hz steps. Each one samples the neck at its own moment inside this frame, so the movement
        // after the last step carries into the next one and a steady run feels steady at any framerate.
        float leftover = _accumulator;
        _accumulator += frameDt;
        int steps = Mathf.Min(Mathf.FloorToInt(_accumulator / FixedDt), MaxStepsPerFrame);

        if (steps > 0)
        {
            _accumulator -= steps * FixedDt;

            ScarfPhysicsSettings phys = styleConfig != null
                ? styleConfig.Evaluate()
                : ScarfStyleConfig.DefaultPhysics;

            for (int s = 0; s < steps; s++)
            {
                float alpha = Mathf.Clamp01(((s + 1) * FixedDt - leftover) / frameDt);
                Vector3 anchor0 = Vector3.Lerp(_frameAnchor0, targetAnchor0, alpha);
                Vector3 anchor1 = Vector3.Lerp(_frameAnchor1, targetAnchor1, alpha);
                Vector3 stepDelta = anchor0 - _simAnchor0;
                float speed01 = Mathf.Clamp01(stepDelta.magnitude / FixedDt / 14f);

                // The colliders are already where this frame ends: collide as if they were at the step's moment.
                _bodyOffset = anchor0 - targetAnchor0;
                StepKawaii60Hz(anchor0, anchor1, stepDelta * phys.InertiaDamping, speed01, in phys);
                _simAnchor0 = anchor0;
            }
        }

        _frameAnchor0 = targetAnchor0;
        _frameAnchor1 = targetAnchor1;

        // Keep scarf glued to the neck: add the movement since the last step
        Vector3 unsteppedOffset = targetAnchor0 - _simAnchor0;
        _renderPositions[0] = targetAnchor0;
        _renderPositions[1] = targetAnchor1;
        for (int i = 2; i < _bones.Length; i++)
            _renderPositions[i] = _positions[i] + unsteppedOffset;

        ApplyToScarf(_renderPositions);

        if (debug)
            _currentLength = GetSimulatedLength(_renderPositions);
    }

    public void OnTeleported()
    {
        // Defer reset to the next LateUpdate so Animator & ModelTurnSmoother finish snapping first
        _initialized = false;
        _accumulator = 0f;
    }

    /// <summary>
    /// Places the scarf in a calm, collision-free draped curve behind Sarah with zero velocity.
    /// Eliminates first-frame bind-pose drops and post-teleport whips.
    /// </summary>
    private void ResetToDrapedPose()
    {
        int count = _bones.Length;
        _positions[0] = _bones[0].position;
        _positions[1] = _bones[1].position;

        Vector3 drapeDir = (Vector3.down - transform.forward * 0.35f).normalized;
        for (int i = 2; i < count; i++)
            _positions[i] = _positions[i - 1] + drapeDir * _lengthsToNextBone[i - 1];

        _bodyOffset = Vector3.zero;

        // Resolve initial pose cleanly outside body colliders and backstop
        for (int iter = 0; iter < 6; iter++)
        {
            for (int i = 2; i < count; i++)
            {
                _positions[i] = ResolvePointCollisions(_positions[i]);
                Vector3 dir = (_positions[i] - _positions[i - 1]).normalized;
                if (dir.sqrMagnitude > 1e-6f)
                    _positions[i] = _positions[i - 1] + dir * _lengthsToNextBone[i - 1];
            }
        }

        for (int i = 0; i < count; i++)
        {
            _prevPositions[i] = _positions[i];
            _renderPositions[i] = _positions[i];
        }

        _simAnchor0 = _frameAnchor0 = _positions[0];
        _frameAnchor1 = _positions[1];
        _accumulator = 0f;
    }

    /// <summary>
    /// Single fixed 60 Hz top-down KawaiiPhysics-style step:
    /// Parent -> child sequential solve guarantees exact segment lengths (zero stretch),
    /// smooth heavy wool curves, zero collider clipping, and zero energy-pump instability.
    /// </summary>
    private void StepKawaii60Hz(
        Vector3 anchor0,
        Vector3 anchor1,
        Vector3 stepCarry,
        float speed01,
        in ScarfPhysicsSettings phys)
    {
        int count = _bones.Length;
        _simTime += FixedDt;

        Vector3 rightAxis = transform.right;
        Vector3 backAxis = -transform.forward;
        Vector3 drapeDir = (Vector3.down + backAxis * (0.22f + 0.65f * speed01)).normalized;

        float maxRad = phys.MaxBendAngle * Mathf.Deg2Rad;
        float keepVel = 1f - phys.Damping;
        float dtSq = FixedDt * FixedDt;

        _positions[0] = anchor0;
        _positions[1] = anchor1;
        _prevPositions[0] = anchor0;
        _prevPositions[1] = anchor1;

        for (int i = 2; i < count; i++)
        {
            Vector3 cur = _positions[i] + stepCarry;
            Vector3 prv = _prevPositions[i] + stepCarry;

            // 1. Damped inertia (heavy wool resists upward bounce above neck height)
            Vector3 vel = (cur - prv) * keepVel;
            if (cur.y > anchor1.y && vel.y > 0f)
                vel.y *= 0.4f;
            vel = Vector3.ClampMagnitude(vel, maxStepDisplacement);

            // 2. Gravity + speed-scaled gentle backflow & broad slow wave
            float t = (float)(i - 1) / (count - 2);
            float waveMask = t * t;
            float phase = _simTime * phys.WaveFrequency - i * phys.WaveSpatialFreq;
            float activeWave = phys.WaveSideAmplitude + phys.MoveWaveSideBoost * speed01;
            float activeBack = phys.BackFlowForce + phys.MoveBackFlowBoost * speed01;

            Vector3 accel = Vector3.down * phys.Gravity
                          + backAxis * (activeBack * t)
                          + rightAxis * (Mathf.Sin(phase) * activeWave * waveMask);

            Vector3 next = cur + vel + accel * dtSq;

            // 3. Soft wool body restoration toward parent-continuation draped curve
            Vector3 parentDir = (_positions[i - 1] - _positions[i - 2]).normalized;
            Vector3 restDir = (i == 2)
                ? drapeDir
                : Vector3.Lerp(parentDir, drapeDir, 0.28f).normalized;
            Vector3 poseTarget = _positions[i - 1] + restDir * _lengthsToNextBone[i - 1];
            next = Vector3.Lerp(next, poseTarget, phys.Stiffness);

            // 4. Collisions first (Backstop + Capsules + Floor)
            next = ResolvePointCollisions(next);

            // 5. Top-down exact length + smooth angular limit (starts at i=3 so base drapes freely)
            Vector3 dir = (next - _positions[i - 1]).normalized;
            if (dir.sqrMagnitude < 1e-6f) dir = drapeDir;
            if (i >= 3 && Vector3.Angle(parentDir, dir) > phys.MaxBendAngle)
                dir = Vector3.RotateTowards(parentDir, dir, maxRad, 0f);
            next = _positions[i - 1] + dir * _lengthsToNextBone[i - 1];

            // 6. Final collision clearance + exact length re-projection
            next = ResolvePointCollisions(next);
            dir = (next - _positions[i - 1]).normalized;
            if (dir.sqrMagnitude > 1e-6f)
                next = _positions[i - 1] + dir * _lengthsToNextBone[i - 1];

            _prevPositions[i] = cur;
            _positions[i] = next;
        }
    }

    private Vector3 ResolvePointCollisions(Vector3 p)
    {
        p -= _bodyOffset;

        // 1. Backstop (chest/front exclusion plane)
        if (torsoRef != null)
        {
            Vector3 frontDir = transform.forward;
            Vector3 rightDir = transform.right;
            Vector3 planeOrigin = torsoRef.position - frontDir * backstopOffset;

            Vector3 toPoint = p - planeOrigin;
            if (Mathf.Abs(Vector3.Dot(toPoint, rightDir)) < backstopHalfWidth)
            {
                float frontDistance = Vector3.Dot(toPoint, frontDir);
                if (frontDistance > 0f)
                    p -= frontDir * frontDistance;
            }
        }

        // 2. Body capsule colliders
        if (bodyColliders != null)
        {
            for (int c = 0; c < bodyColliders.Length; c++)
            {
                CapsuleCollider col = bodyColliders[c];
                if (col == null) continue;

                GetCapsuleWorld(col, out Vector3 a, out Vector3 b, out float capRadius);
                PushOutOfCapsule(ref p, a, b, capRadius + scarfRadius);
            }
        }

        // 3. Floor height clamp
        float minY = transform.position.y + floorMargin;
        if (p.y < minY) p.y = minY;

        return p + _bodyOffset;
    }

    private static void GetCapsuleWorld(CapsuleCollider col, out Vector3 pointA, out Vector3 pointB, out float worldRadius)
    {
        Vector3 s = col.transform.lossyScale;
        float ax = Mathf.Abs(s.x), ay = Mathf.Abs(s.y), az = Mathf.Abs(s.z);

        Vector3 localAxis;
        float heightScale, radiusScale;

        if (col.direction == 0)
        {
            localAxis = Vector3.right;
            heightScale = ax;
            radiusScale = Mathf.Max(ay, az);
        }
        else if (col.direction == 1)
        {
            localAxis = Vector3.up;
            heightScale = ay;
            radiusScale = Mathf.Max(ax, az);
        }
        else
        {
            localAxis = Vector3.forward;
            heightScale = az;
            radiusScale = Mathf.Max(ax, ay);
        }

        worldRadius = col.radius * radiusScale;
        float worldHeight = col.height * heightScale;
        float halfSeg = Mathf.Max(0f, worldHeight * 0.5f - worldRadius);

        Vector3 center = col.transform.TransformPoint(col.center);
        Vector3 worldAxis = col.transform.TransformDirection(localAxis).normalized;

        pointA = center + worldAxis * halfSeg;
        pointB = center - worldAxis * halfSeg;
    }

    private static bool PushOutOfCapsule(ref Vector3 p, Vector3 a, Vector3 b, float radius)
    {
        Vector3 ab = b - a;
        float abLenSq = ab.sqrMagnitude;
        float t = (abLenSq > 1e-6f) ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / abLenSq) : 0f;
        Vector3 closest = a + ab * t;

        Vector3 diff = p - closest;
        float distSq = diff.sqrMagnitude;
        if (distSq >= radius * radius) return false;

        float dist = Mathf.Sqrt(distSq);
        p = (dist > 1e-5f) ? closest + (diff / dist) * radius : closest + Vector3.up * radius;
        return true;
    }

    private void ApplyToScarf(Vector3[] pts)
    {
        for (int i = 1; i < _bones.Length - 1; i++)
        {
            Vector3 targetDir = (pts[i + 1] - pts[i]).normalized;
            if (targetDir.sqrMagnitude < 0.0001f) continue;

            // Parallel Transport: inherit parent bone frame so the ribbon never twists 180 deg
            Quaternion baseRotation = _bones[i - 1].rotation * _defaultLocalRotations[i];
            Vector3 baseDirection = baseRotation * _localAxes[i];

            _bones[i].rotation = Quaternion.FromToRotation(baseDirection, targetDir) * baseRotation;
        }
    }

    private static float GetSimulatedLength(Vector3[] pts)
    {
        float total = 0f;
        for (int i = 0; i < pts.Length - 1; i++)
            total += Vector3.Distance(pts[i], pts[i + 1]);
        return total;
    }

    private void OnDrawGizmos()
    {
        if (!debug) return;

        if (bodyColliders != null)
        {
            Gizmos.color = new Color(0f, 1f, 0.5f, 0.7f);
            for (int c = 0; c < bodyColliders.Length; c++)
            {
                CapsuleCollider col = bodyColliders[c];
                if (col == null) continue;

                GetCapsuleWorld(col, out Vector3 a, out Vector3 b, out float capRadius);
                float totalRadius = capRadius + scarfRadius;

                Gizmos.DrawWireSphere(a, totalRadius);
                Gizmos.DrawWireSphere(b, totalRadius);
                Gizmos.DrawLine(a, b);
            }
        }

        Vector3[] drawPts = _renderPositions ?? _positions;
        if (drawPts == null) return;
        for (int i = 0; i < drawPts.Length; i++)
        {
            Gizmos.color = (i <= 1) ? Color.red : Color.yellow;
            Gizmos.DrawWireSphere(drawPts[i], scarfRadius);
            if (i < drawPts.Length - 1)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(drawPts[i], drawPts[i + 1]);
            }
        }
    }
}
