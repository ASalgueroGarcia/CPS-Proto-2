using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Lets any scene be played straight from the editor: once the first scene has loaded, spawns
/// every essential manager it does not already hold. Scenes that bring their own (MainMenu)
/// keep them, so a normal run from MainMenu is unchanged.
/// </summary>
public static class ManagerBootstrapper
{
    // After the scene's Awake/OnEnable, so its own managers are already registered, and before Start.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EssentialManagers config = Resources.Load<EssentialManagers>(EssentialManagers.ResourcePath);
        if (config == null)
        {
            Debug.LogWarning($"[ManagerBootstrapper] Resources/{EssentialManagers.ResourcePath} not found: no managers spawned.");
            return;
        }

        SpawnMissing(config.Prefabs, SceneManager.GetActiveScene());
    }

    /// <summary>Spawns each prefab the loaded scenes lack and returns the new instances.</summary>
    public static List<GameObject> SpawnMissing(IEnumerable<GameObject> prefabs, Scene scene)
    {
        var spawned = new List<GameObject>();
        if (prefabs == null) return spawned;

        foreach (GameObject prefab in prefabs)
        {
            if (prefab == null || IsPresent(prefab)) continue;

            GameObject instance = Object.Instantiate(prefab);
            instance.name = prefab.name;
            spawned.Add(instance);

            foreach (ILateSpawnedManager manager in instance.GetComponentsInChildren<ILateSpawnedManager>(true))
                manager.OnSpawnedIntoLoadedScene(scene);
        }

        return spawned;
    }

    /// <summary>A prefab counts as present when any component on its root already lives in a loaded scene.</summary>
    public static bool IsPresent(GameObject prefab)
    {
        foreach (MonoBehaviour component in prefab.GetComponents<MonoBehaviour>())
        {
            if (component == null) continue;
            if (Object.FindAnyObjectByType(component.GetType(), FindObjectsInactive.Include) != null) return true;
        }

        return false;
    }
}
