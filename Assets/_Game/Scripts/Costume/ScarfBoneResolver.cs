using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(50)] // So it runs after Animator and ModelSmoother
public class ScarfBoneResolver : MonoBehaviour, ITeleportListener
{
    [SerializeField] private Transform scarfRoot; // Scarf_Start
    
    [Header("Style and Wind")]
    [SerializeField, Range(0, 1f)] private float inertiaDamping = 0.35f;
    [SerializeField] private float teleportThreshold = 1.5f;
    [SerializeField] private float backFlowForce = 2.5f;
    [SerializeField] private float liftForce = 0.8f;
    [SerializeField] private float waveFrequency = 4.5f;
    [SerializeField] private float waveSpatialFreq = 0.7f;
    [SerializeField] private float waveSideAmplitude = 4.0f;
    [SerializeField] private float waveUpAmplitude = 1.5f;
    [Header("Basic Physics")]
    [SerializeField] private float gravity = 12f;
    [SerializeField] private float damping = 3f; // Higher = stops earlier
    [SerializeField, Range(1, 12)] private int constraintIterations = 4;
    [Header("Collisions")]
    [SerializeField] private float scarfRadius = 0.025f;
    [SerializeField] private float floorMargin = 0.08f; // Min heigh from Sarah foot
    [SerializeField] private CapsuleCollider[] bodyColliders;
    [Header("Anti-clipping (Extra)")]
    [SerializeField, Range(1, 4)] private int substeps = 4;
    [SerializeField] private float maxParticleSpeed = 12f;
    [SerializeField, Range(10f, 60f)] private float maxBendAngle = 35f;
    [Header("Backstop")]
    [Tooltip("Drag Spine_04 or Spine_End: defines the height of the plane that doesnt allow to go through the chest")]
    [SerializeField] private Transform torsoRef;
    [SerializeField] private float backstopOffset = 0.03f;
    [SerializeField] private float backstopHalfWidth = 0.35f;


    [SerializeField] private bool debug;

    private Transform[] _bones;
    private float[] _lengthsToNextBone;
    private Vector3[] _positions;
    private Vector3[] _prevPositions;
    private Vector3[] _localAxes;
    private Quaternion[] _defaultLocalRotations;

    private Vector3 _prevAnchor0;
    private Vector3 _prevAnchor1;

    private float _simTime;
    
    // Fields for debug
    private float _realLength;
    private float _currentLength;

    void Awake()
    {
        var list = new List<Transform>();
        Transform current = scarfRoot;

        while(current != null)
        {
            list.Add(current);
            current = current.childCount > 0 ? current.GetChild(0) : null;
        }

        _bones = list.ToArray();

        _lengthsToNextBone = new float[_bones.Length - 1];
        _localAxes = new Vector3[_bones.Length - 1];
        _defaultLocalRotations = new Quaternion[_bones.Length - 1];
        float totalDistance = 0f;

        for(int i = 0; i < _lengthsToNextBone.Length; i++)
        {
            _lengthsToNextBone[i] = Vector3.Distance(_bones[i].position, _bones[i + 1].position);
            _localAxes[i] = _bones[i + 1].localPosition.normalized;
            _defaultLocalRotations[i] = _bones[i].localRotation;
            totalDistance += _lengthsToNextBone[i];
        }
        
        if(debug)
            Debug.Log($"Bufanda lista: {_bones.Length} nodos, longitud total = {totalDistance:F2} m");

        _positions = new Vector3[_bones.Length];
        _prevPositions = new Vector3[_bones.Length];
        _prevAnchor0 = _bones[0].position;
        _prevAnchor1 = _bones[1].position;

        for(int i = 0; i < _bones.Length; i++)
        {
            _positions[i] = _bones[i].position;
            _prevPositions[i] = _positions[i];
        }

        _realLength = _currentLength = totalDistance;
    }

    private void LateUpdate()
    {
        if(_bones == null) return;

        float frameDt = Mathf.Min(Time.deltaTime, 0.033f); // MIN 30 FPS so it doesnt break the simulation

        if (frameDt <= 0f) return;

        float subDt = frameDt / substeps;

        Vector3 targetAnchor0 = _bones[0].position;
        Vector3 targetAnchor1 = _bones[1].position;
        Vector3 frameDelta = targetAnchor0 - _prevAnchor0;

        if(frameDelta.sqrMagnitude > teleportThreshold * teleportThreshold)
        {
            ShiftParticles(frameDelta);
            _prevAnchor0 = targetAnchor0;
            _prevAnchor1 = targetAnchor1;
            ApplyToScarf();
            return;
        }

        Vector3 stepCarry = (frameDelta / substeps) * inertiaDamping;

        for(int s = 0; s < substeps; s++)
        {
            float alpha = (s + 1f) / substeps;
            Vector3 anchor0 = Vector3.Lerp(_prevAnchor0, targetAnchor0, alpha);
            Vector3 anchor1 = Vector3.Lerp(_prevAnchor1, targetAnchor1, alpha);

            for(int i = 2; i < _bones.Length; i++)
            {
                _positions[i] += stepCarry;
                _prevPositions[i] += stepCarry;
            }

            SimulateVerlet(subDt);
            SolveConstraints(anchor0, anchor1);
        }

        _prevAnchor0 = targetAnchor0;
        _prevAnchor1 = targetAnchor1;

        ApplyToScarf();

        if(debug)
            _currentLength = GetSimulatedLength();
    }

    public void OnTeleported()
    {
        if(_bones == null) return;
        Vector3 delta = _bones[0].position - _prevAnchor0;
        ShiftParticles(delta);
        _prevAnchor0 = _bones[0].position;
        _prevAnchor1 = _bones[1].position;
    }

    private void ShiftParticles(Vector3 delta)
    {
        for(int i = 0; i < _positions.Length; i++)
        {
            _positions[i] += delta;
            _prevPositions[i] += delta;
        }
    }

    private void SimulateVerlet(float dt)
    {
        _simTime += dt;
        float drag = Mathf.Clamp01(1f- damping * dt);
        Vector3 rightAxis = transform.right;
        Vector3 backAxis = -transform.forward;

        // Ignore two first knots that is inside the neck 
        for(int i = 2; i < _bones.Length; i++)
        {
            float t = (float)(i - 1) / (_bones.Length - 2);
            float waveMask = t * t;

            Vector3 vel = (_positions[i] - _prevPositions[i]) * drag;
            vel = Vector3.ClampMagnitude(vel, maxParticleSpeed * dt);
            _prevPositions[i] = _positions[i];

            float phase = _simTime * waveFrequency - i * waveSpatialFreq;
            Vector3 waveAccel = rightAxis * (Mathf.Sin(phase) * waveSideAmplitude * waveMask) + Vector3.up * (Mathf.Cos(phase * 0.7f) * waveUpAmplitude * waveMask);

            Vector3 accel = Vector3.down * gravity
                + backAxis * (backFlowForce * t)
                + Vector3.up * (liftForce * t)
                + waveAccel;

            _positions[i] += vel + accel * (dt * dt);
        }
    }

    private void SolveConstraints(Vector3 anchor0, Vector3 anchor1)
    {
        for(int cI = 0; cI < constraintIterations; cI++)
        {
            _positions[0] = anchor0;
            _positions[1] = anchor1;

            for(int i = 1; i < _bones.Length - 1; i++)
            {
                Vector3 delta = _positions[i + 1] - _positions[i];
                float dist = delta.magnitude;

                if(dist < 0.0001f) continue;

                Vector3 dir = delta / dist;
                // > 0 if it streched, < 0 if it shrank
                float error = dist - _lengthsToNextBone[i];

                if(i == 1)
                {
                    // Point 0 is fixed so we only move first point
                    _positions[2] -= dir * error;
                }
                else
                {
                    // Distribute between both the error
                    _positions[i] += dir * (error * 0.5f);
                    _positions[i + 1] -= dir * (error * 0.5f);
                }
            }
            SolveAngleConstraints();
            SolveBackstop();
            SolveCollisions();
        }
    }

    private void SolveAngleConstraints()
    {
        float maxRad = maxBendAngle * Mathf.Deg2Rad;

        for(int i  = 2; i < _bones.Length - 1; i++)
        {
            Vector3 prevDir = (_positions[i] - _positions[i - 1]).normalized;
            Vector3 delta = _positions[i + 1] - _positions[i];
            float len = delta.magnitude;
            if(len < 0.0001f) continue;

            Vector3 currDir = delta / len;
            if(Vector3.Angle(prevDir, currDir) > maxBendAngle)
            {
                Vector3 clampedDir = Vector3.RotateTowards(prevDir, currDir, maxRad, 0f);
                _positions[i + 1] = _positions[i] + clampedDir * _lengthsToNextBone[i];
            }
        }
    }

    private void SolveBackstop()
    {
        if(torsoRef == null) return;

        Vector3 frontDir = transform.forward;
        Vector3 rightDir = transform.right;
        Vector3 planeOrigin = torsoRef.position - frontDir * backstopOffset;

        for(int i = 2; i < _bones.Length; i++)
        {
            Vector3 toPoint = _positions[i] - planeOrigin;
            float sideDistance = Mathf.Abs(Vector3.Dot(toPoint, rightDir));

            if(sideDistance > backstopHalfWidth) continue;

            float frontDistance = Vector3.Dot(toPoint, frontDir);

            if(frontDistance > 0f)
            {
                _positions[i] -= frontDir * frontDistance;
            }
        }
    }

    private void SolveCollisions()
    {
        if(bodyColliders != null)
        {
            for(int c = 0; c < bodyColliders.Length; c++)
            {
                CapsuleCollider col = bodyColliders[c];
                if(col == null) continue;

                GetCapsuleWorld(col, out Vector3 a, out Vector3 b, out float capRadius);
                float totalRadius = capRadius + scarfRadius;

                for(int i = 2; i < _bones.Length; i++)
                {
                    PushOutOfCapsule(ref _positions[i], a, b, totalRadius);

                    // Push middle point
                    Vector3 mid = (_positions[i - 1] + _positions[i]) * 0.5f;
                    Vector3 pushedMid = mid;

                    if(PushOutOfCapsule(ref pushedMid, a, b, totalRadius))
                    {
                        Vector3 push = pushedMid - mid;
                        if(i == 2)
                        {
                            _positions[2] += push;
                        }
                        else
                        {
                            _positions[i - 1] += push;
                            _positions[i] += push;
                        }
                    }
                }
            }
        }

        float minY = transform.position.y + floorMargin;
        for(int i = 2; i < _bones.Length; i++)
        {
            if(_positions[i].y < minY)
                _positions[i].y = minY;
        }
    }

    private static void GetCapsuleWorld(CapsuleCollider col, out Vector3 pointA, out Vector3 pointB, out float worldRadius)
    {
        Vector3 s = col.transform.lossyScale;
        float ax = Mathf.Abs(s.x), ay = Mathf.Abs(s.y), az = Mathf.Abs(s.z);

        Vector3 localAxis;
        float heightScale, radiusScale;

        if(col.direction == 0)
        {
            localAxis = Vector3.right;
            heightScale = ax;
            radiusScale = Mathf.Max(ay, az);
        }
        else if(col.direction == 1)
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
        if(distSq >= radius * radius) return false;

        float dist = Mathf.Sqrt(distSq);
        p = (dist > 1e-5f) ? closest + (diff / dist) * radius : closest + Vector3.up * radius;
        return true;
    }

    private void ApplyToScarf()
    {
        for(int i = 1; i < _bones.Length - 1; i++)
        {
            Vector3 targetDir = (_positions[i + 1] - _positions[i]).normalized;

            if(targetDir.sqrMagnitude < 0.0001f) continue;

            // Orientation that inherits the one of the previous bone
            Quaternion baseRotation = _bones[i - 1].rotation * _defaultLocalRotations[i];

            // Where are now facing the bone axis (+Y)
            Vector3 baseDirection = baseRotation * _localAxes[i];

            _bones[i].rotation = Quaternion.FromToRotation(baseDirection, targetDir) * baseRotation;
        }
    }

    private float GetSimulatedLength()
    {
        float total = 0f;
        for (int i = 0; i < _positions.Length - 1; i++)
            total += Vector3.Distance(_positions[i], _positions[i + 1]);
        return total;
    }

    private void OnDrawGizmos()
    {
        if(!debug) return;
        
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

        if (_positions == null) return;
        for (int i = 0; i < _positions.Length; i++)
        {
            Gizmos.color = (i <= 1) ? Color.red : Color.yellow;
            Gizmos.DrawWireSphere(_positions[i], scarfRadius);
            if (i < _positions.Length - 1)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(_positions[i], _positions[i + 1]);
            }
        }
    }
}
