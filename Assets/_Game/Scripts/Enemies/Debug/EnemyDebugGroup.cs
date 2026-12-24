#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Parent of the enemies the debug window makes. It is not under the room's WaveManager, so the
/// room does not wait for them, and it lives in the player's scene, so leaving the room removes them.
/// Whatever they make (a Deck's soldiers, a Flower's seedlings) lands here too.
/// </summary>
public class EnemyDebugGroup : MonoBehaviour
{
    private const string GroupName = "~ Debug enemies";
    private const float NavMeshReach = 3f;

    /// <summary>The group in the scene, or null when no test enemy was made yet.</summary>
    public static EnemyDebugGroup Current => FindFirstObjectByType<EnemyDebugGroup>();

    public static bool IsTestEnemy(Enemy enemy) =>
        enemy != null && enemy.transform.parent != null && enemy.transform.parent.GetComponent<EnemyDebugGroup>() != null;

    /// <summary>Makes a test enemy on the walkable floor closest to the position. Null when there is none nearby.</summary>
    public static EnemyDebugControl Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Scene scene)
    {
        if (!NavMesh.SamplePosition(position, out NavMeshHit floor, NavMeshReach, NavMesh.AllAreas)) return null;

        EnemyDebugGroup group = Current;
        if (group == null)
        {
            var root = new GameObject(GroupName);
            SceneManager.MoveGameObjectToScene(root, scene);
            group = root.AddComponent<EnemyDebugGroup>();
        }

        GameObject instance = Instantiate(prefab, floor.position, rotation, group.transform);
        instance.name = prefab.name;
        EnemyDebugControl control = Adopt(instance.GetComponent<Enemy>());
        control.SourcePrefab = prefab;
        return control;
    }

    public void Clear()
    {
        foreach (Transform child in transform) Destroy(child.gameObject);
    }

    private void OnTransformChildrenChanged()
    {
        foreach (Transform child in transform)
        {
            if (child.TryGetComponent(out Enemy enemy)) enemy.DropsLoot = false;
        }
    }

    private static EnemyDebugControl Adopt(Enemy enemy)
    {
        enemy.DropsLoot = false;
        return EnemyDebugControl.For(enemy);
    }
}
#endif
