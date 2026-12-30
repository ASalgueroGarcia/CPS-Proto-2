using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

public class SceneController : MonoBehaviour
{
    public static SceneController Instance { get; private set; }

    [Header("Level Prefabs")]
    [SerializeField] private GameObject[] hl1Layouts;
    [SerializeField] private GameObject[] hl2Layouts;
    [SerializeField] private GameObject[] hl3Layouts;
    [SerializeField] private GameObject shopLevel;
    [SerializeField] private GameObject bossLevel;

    [Header("Special Room Prefabs (optional)")]
    [SerializeField] private GameObject restRoomPrefab;
    [SerializeField] private GameObject healthRoomPrefab;
    [SerializeField] private GameObject treasureRoomPrefab;
    [SerializeField] private GameObject dealRoomPrefab;
    [SerializeField] private GameObject narrativeRoomPrefab;

    [Header("Map References")]
    [SerializeField] private Canvas mapCanvas;
    [SerializeField] private GameObject mapCamera;
    [SerializeField] private GameObject mapEventSystem;

    private GameObject spawnedInstance;
    private RoomType pendingRoom = RoomType.Medium;
    private Action<WaveManager> pendingSetup;
    private GameObject pendingLayout;
    private SpecialRoomKind pendingSpecialRoom = SpecialRoomKind.None;
    private RoomRewards? pendingRewards;

    private readonly Dictionary<GameObject[], List<GameObject>> bags = new Dictionary<GameObject[], List<GameObject>>();
    private readonly HashSet<GameObject> usedInNode = new HashSet<GameObject>();
    private GameObject[] earlyRows;
    private GameObject[] lateRows;
    private const string CurrentLevelScene = "SetScene";

    private void Awake()
    {
        Instance = this;
        earlyRows = hl1Layouts.Concat(hl2Layouts).ToArray();
        lateRows = hl2Layouts.Concat(hl3Layouts).ToArray();
        if (ScreenFader.Instance != null) ScreenFader.Instance.Set(0f);
    }

    public void LoadLevel(
        RoomType room,
        Action<WaveManager> setup = null,
        int mapRow = 0,
        bool firstOfNode = true,
        bool eliteLayout = false,
        SpecialRoomKind specialRoom = SpecialRoomKind.None,
        RoomRewards? rewards = null,
        GameObject layout = null)
    {
        SetMapVisible(false);
        pendingRoom = room;
        pendingSetup = setup;
        pendingSpecialRoom = specialRoom;
        pendingRewards = rewards;
        if (specialRoom != SpecialRoomKind.None) pendingLayout = SpecialPrefabFor(specialRoom);
        else pendingLayout = layout != null ? layout : PrefabFor(room, mapRow, firstOfNode, eliteLayout);

        if (spawnedInstance) Destroy(spawnedInstance);
        if (SceneManager.GetSceneByName(CurrentLevelScene).isLoaded)
        {
            SceneManager.UnloadSceneAsync(CurrentLevelScene).completed += _ => LoadLevelScene();
            return;
        }

        LoadLevelScene();
    }

    public void UnloadLevel()
    {
        if (SceneManager.GetSceneByName(CurrentLevelScene).isLoaded)
        {
            SceneManager.UnloadSceneAsync(CurrentLevelScene);
        }
        SetMapVisible(true);
        Time.timeScale = 1f;
        if (spawnedInstance) Destroy(spawnedInstance);
    }

    private void LoadLevelScene()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.LoadScene(CurrentLevelScene, LoadSceneMode.Additive);
    }

    private void SetMapVisible(bool visible)
    {
        mapCanvas.gameObject.SetActive(visible);
        if (mapCamera != null) mapCamera.SetActive(visible);
        if (mapEventSystem != null) mapEventSystem.SetActive(visible);
        if (visible && ScreenFader.Instance != null) ScreenFader.Instance.Set(0f);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != CurrentLevelScene) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;

        if (pendingSpecialRoom != SpecialRoomKind.None)
        {
            spawnedInstance = pendingLayout != null
                ? Instantiate(pendingLayout)
                : SpecialRoomController.CreateRuntimeRoom(pendingSpecialRoom, pendingRewards);

            SpecialRoomController special = spawnedInstance.GetComponentInChildren<SpecialRoomController>(true);
            if (special != null) special.Initialize(pendingSpecialRoom, pendingRewards);

            RoomDoorTransition specialDoor = FindFirstObjectByType<RoomDoorTransition>();
            if (specialDoor != null) specialDoor.Bind(null);
            return;
        }

        spawnedInstance = Instantiate(pendingLayout);
        WaveManager waveManager = spawnedInstance.GetComponentInChildren<WaveManager>(true);
        if (waveManager != null)
        {
            waveManager.SetRoomType(pendingRoom);
            pendingSetup?.Invoke(waveManager);
        }

        RoomDoorTransition door = FindFirstObjectByType<RoomDoorTransition>();
        if (door != null) door.Bind(waveManager);
    }

    private GameObject SpecialPrefabFor(SpecialRoomKind kind)
    {
        switch (kind)
        {
            case SpecialRoomKind.Rest: return restRoomPrefab;
            case SpecialRoomKind.Health: return healthRoomPrefab;
            case SpecialRoomKind.Treasure: return treasureRoomPrefab;
            case SpecialRoomKind.Deal: return dealRoomPrefab;
            case SpecialRoomKind.Narrative: return narrativeRoomPrefab;
            default: return null;
        }
    }

    private GameObject PrefabFor(RoomType room, int mapRow, bool firstOfNode, bool eliteLayout = false)
    {
        switch (room)
        {
            case RoomType.Shop:
                return shopLevel;
            case RoomType.MiniBoss:
            case RoomType.Boss:
                if (bossLevel != null) return bossLevel;
                // Until a dedicated arena is assigned, use an open layout for the final boss.
                if (room == RoomType.Boss && hl1Layouts.Length > 0) return Draw(hl1Layouts);
                break;
        }

        if (firstOfNode) usedInNode.Clear();
        // GDD > Arena Layouts: Elite rooms use HL3; only the very first room of a scene is forced calm; else the row decides.
        bool firstOfScene = firstOfNode && mapRow == 0;
        GameObject[] pool = eliteLayout && hl3Layouts != null && hl3Layouts.Length > 0
            ? hl3Layouts
            : firstOfScene ? hl1Layouts : mapRow <= 2 ? earlyRows : lateRows;
        GameObject layout = Draw(pool);
        usedInNode.Add(layout);
        return layout;
    }

    private GameObject Draw(GameObject[] pool)
    {
        if (!bags.TryGetValue(pool, out List<GameObject> bag))
        {
            bag = new List<GameObject>();
            bags[pool] = bag;
        }

        List<GameObject> candidates = bag.FindAll(l => !usedInNode.Contains(l));
        if (candidates.Count == 0)
        {
            bag.Clear();
            bag.AddRange(pool);
            candidates = bag.FindAll(l => !usedInNode.Contains(l));
        }

        if (candidates.Count == 0) candidates = bag;

        GameObject pick = candidates[Random.Range(0, candidates.Count)];
        bag.Remove(pick);
        return pick;
    }

    /// <summary>Every combat layout, to load one by hand (LoadLevel's layout).</summary>
    public IEnumerable<GameObject> Layouts => hl1Layouts.Concat(hl2Layouts).Concat(hl3Layouts).Where(l => l != null).Distinct();

    public Canvas GetMapCanvas()
    {
        return mapCanvas;
    }
}
