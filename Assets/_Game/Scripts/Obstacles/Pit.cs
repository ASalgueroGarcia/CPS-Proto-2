using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Marks a floor pit obstacle. Its solid collider and NavMeshObstacle block normal walking and
/// enemy pathfinding while projectiles pass over on Ignore Raycast; dashing into it makes the player fall.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public class Pit : MonoBehaviour, IPit
{
    private const int MAX_SHADER_PITS = 8;
    private static readonly int PitCountId = Shader.PropertyToID("_PitCount");
    private static readonly int PitBoundsId = Shader.PropertyToID("_PitBounds");
    private static readonly List<Pit> ActivePits = new List<Pit>();
    private static readonly Vector4[] BoundsBuffer = new Vector4[MAX_SHADER_PITS];
    private Collider pitCollider;

    public Collider PitCollider
    {
        get
        {
            if (pitCollider == null)
                pitCollider = GetComponent<Collider>();

            return pitCollider;
        }
    }

    public Bounds WorldBounds => PitCollider != null && PitCollider.bounds.size.sqrMagnitude > 0.0001f
        ? PitCollider.bounds
        : new Bounds(transform.position, Vector3.Scale(Vector3.one, transform.lossyScale));

    private void Awake()
    {
        pitCollider = GetComponent<Collider>();
    }

    private void OnEnable()
    {
        if(!ActivePits.Contains(this))
            ActivePits.Add(this);
        SyncShaderBounds();
    }

    private void OnDisable()
    {
        ActivePits.Remove(this);
        SyncShaderBounds();
    }

    private void Update()
    {
        if(transform.hasChanged)
        {
            transform.hasChanged = false;
            SyncShaderBounds();
        }
    }

    public static void SyncShaderBounds()
    {
        int pitCount = 0;

        for (int i = ActivePits.Count - 1; i >= 0; i--)
        {
            Pit pit = ActivePits[i];
            if(pit == null)
            {
                ActivePits.RemoveAt(i);
                continue;
            }

            if (pitCount >= MAX_SHADER_PITS)
                continue;

            Bounds b = pit.WorldBounds;
            BoundsBuffer[pitCount++] = new Vector4(b.min.x, b.min.z, b.max.x, b.max.z);
        }

        Shader.SetGlobalInt(PitCountId, pitCount);
        Shader.SetGlobalVectorArray(PitBoundsId, BoundsBuffer);
    }
}
