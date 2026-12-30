using UnityEngine.SceneManagement;

/// <summary>
/// A manager the bootstrapper spawned after the first scene loaded. That scene's sceneLoaded
/// event has already fired, so the manager is handed the scene to catch up on.
/// </summary>
public interface ILateSpawnedManager
{
    void OnSpawnedIntoLoadedScene(Scene scene);
}
