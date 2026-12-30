using UnityEngine;

/// <summary>
/// The manager prefabs every scene needs. ManagerBootstrapper reads it from
/// Resources/EssentialManagers and spawns each one the first scene does not already have.
/// </summary>
[CreateAssetMenu(fileName = "EssentialManagers", menuName = "Spectracle/Essential Managers")]
public class EssentialManagers : ScriptableObject
{
    public const string ResourcePath = "EssentialManagers";

    [Tooltip("Persistent manager prefabs (they call DontDestroyOnLoad themselves). A prefab is skipped when the scene already holds any of the components on its root.")]
    [SerializeField] private GameObject[] prefabs = new GameObject[0];

    public GameObject[] Prefabs => prefabs;
}
