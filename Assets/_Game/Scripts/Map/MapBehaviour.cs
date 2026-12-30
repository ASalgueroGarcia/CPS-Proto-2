using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public partial class MapBehaviour : MonoBehaviour
{
    [Header("Layout")]
    [SerializeField] private RectTransform nodeArea;
    [SerializeField] private RectTransform lineHolder;
    [SerializeField] private GameObject nodePrefab;
    [SerializeField] private LineBetweenObjects linePrefab;
    [SerializeField] private float nodeSize = 64f;
    [SerializeField] private Vector2 areaPadding = new Vector2(0.15f, 0.18f);

    [Header("Tuning")]
    [Tooltip("Generation and room numbers. Edit the asset in Data/Map.")]
    [SerializeField] private MapConfig config;

    [Header("HUD")]
    [SerializeField] private MapHudView hudView;

    [Header("Colors")]
    [SerializeField] private Color gold = new Color(1f, 0.78f, 0.22f);
    [SerializeField] private Color grey = new Color(0.55f, 0.55f, 0.55f);
    [SerializeField] private Color dimmed = new Color(0.3f, 0.3f, 0.3f, 0.35f);

    private MapGrid map;
    private readonly Node[,] nodes = new Node[MapGrid.Rows, MapGrid.Columns];
    private readonly List<(Image image, int row, int from, int to)> lines = new List<(Image, int, int, int)>();
    private MapProgress progress;

    private Node entered;
    private Node focusTarget;
    private readonly System.Random rng = new System.Random();
    private MapRoomPlanner planner;
    private List<PlannedRoom> rooms = new List<PlannedRoom>();
    private int roomIndex;
    private bool roomCompleted;

    public bool HasNextRoom => entered != null && entered.Type != NodeTypeEnum.FinalFight
                               && roomCompleted && roomIndex + 1 < rooms.Count;

    /// <summary>Index of the room being played inside the current node (0-based).</summary>
    public int CurrentRoomIndex => roomIndex;

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        WaveManager.OnEnemiesCleared += OnEnemiesCleared;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        WaveManager.OnEnemiesCleared -= OnEnemiesCleared;
    }

    private void Start()
    {
        if (map == null) CreateMap();
    }

    private void Update()
    {
        KeepFocus();
    }

    // A gamepad can only move from a selected node, and the selection gets lost: Refresh runs while the
    // room's EventSystem is still unloading, the pause menu's Resume button is gone once it closes, and
    // a mouse click on the background clears it.
    private void KeepFocus()
    {
        EventSystem events = EventSystem.current;
        if (events == null || focusTarget == null || Player.IsPaused) return;
        if (!nodeArea.gameObject.activeInHierarchy) return;

        GameObject selected = events.currentSelectedGameObject;
        bool focusIsUsable = selected != null && selected.activeInHierarchy
                             && selected.TryGetComponent(out Selectable selectable) && selectable.interactable;
        if (!focusIsUsable) events.SetSelectedGameObject(focusTarget.gameObject);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "_MapScene") return;
        CreateMap();
    }

    private void OnEnemiesCleared()
    {
        roomCompleted = true;
        if (entered != null && entered.Type == NodeTypeEnum.FinalFight)
        {
            Services.Run?.EndRun(RunOutcome.Victory);
        }
    }

    private void CreateMap()
    {
        Time.timeScale = 1f;
        if (ScreenFader.Instance != null) ScreenFader.Instance.Set(0f);
        Clear();

        if (config == null) config = ScriptableObject.CreateInstance<MapConfig>();
        map = MapGenerator.Generate(rng, config.generation);
        planner = new MapRoomPlanner(config.rooms, rng, config.generation.eliteFirstRow);
        progress = new MapProgress(map);
        BuildHud();
        PlaceLineHolder();

        for (int row = 0; row < MapGrid.Rows; row++)
        {
            for (int column = 0; column < MapGrid.Columns; column++)
            {
                if (map.IsNode(row, column))
                {
                    SpawnNode(row, column);
                }
            }
        }

        for (int row = 0; row < MapGrid.LastRow; row++)
        {
            foreach (var (from, to) in map.EdgesFrom(row))
            {
                SpawnLine(row, from, to);
            }
        }

        Refresh();
    }

    private void Clear()
    {
        foreach (Node node in nodes)
        {
            if (node != null) Destroy(node.gameObject);
        }
        Array.Clear(nodes, 0, nodes.Length);

        foreach (var line in lines)
        {
            if (line.image != null) Destroy(line.image.gameObject);
        }
        lines.Clear();

        entered = null;
        focusTarget = null;
    }

    private void PlaceLineHolder()
    {
        lineHolder.SetParent(nodeArea, false);
        lineHolder.SetAsFirstSibling();
        lineHolder.anchorMin = Vector2.zero;
        lineHolder.anchorMax = Vector2.one;
        lineHolder.offsetMin = Vector2.zero;
        lineHolder.offsetMax = Vector2.zero;
        lineHolder.pivot = nodeArea.pivot;
    }

    private void SpawnNode(int row, int column)
    {
        RectTransform rect = Instantiate(nodePrefab, nodeArea, false).GetComponent<RectTransform>();
        bool singleNodeRow = row == 0 || row == MapGrid.LastRow;
        float u = singleNodeRow ? 0.5f : (column + 0.5f) / MapGrid.Columns;
        float v = (float)row / MapGrid.LastRow;
        Vector2 anchor = new Vector2(Mathf.Lerp(areaPadding.x, 1f - areaPadding.x, u), Mathf.Lerp(areaPadding.y, 1f - areaPadding.y, v));

        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.one * nodeSize;
        rect.name = $"Node_{row}_{column}";

        Node node = rect.GetComponent<Node>();
        node.Init(row, column, map.TypeAt(row, column), Enter, Inspect);
        nodes[row, column] = node;
    }

    private void SpawnLine(int row, int from, int to)
    {
        LineBetweenObjects line = Instantiate(linePrefab, lineHolder, false);
        line.SetObjects(nodes[row, from].gameObject, nodes[row + 1, to].gameObject);
        lines.Add((line.GetComponent<Image>(), row, from, to));
    }

    private void Refresh()
    {
        bool holdingCurrent = entered != null;
        Node firstAvailable = null;
        for (int row = 0; row < MapGrid.Rows; row++)
        {
            for (int column = 0; column < MapGrid.Columns; column++)
            {
                Node node = nodes[row, column];
                if (node == null) continue;

                MapNodeState state = progress.StateOf(row, column, holdingCurrent);
                ApplyState(node, state);
                if (state == MapNodeState.Available && firstAvailable == null)
                {
                    firstAvailable = node;
                }
            }
        }

        foreach (var (image, row, from, to) in lines)
        {
            image.color = progress.IsTraversed(row, from, to) ? gold : progress.IsAhead(row, from, to) ? grey : dimmed;
        }

        RefreshHud();

        focusTarget = entered != null ? entered : firstAvailable;
        if (focusTarget != null && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(focusTarget.gameObject);
        }
    }

    private void ApplyState(Node node, MapNodeState state)
    {
        Color roomColor = Node.GetRoomColor(node.Type);

        // The path's last node is only "Current" while a node is actually in progress; once its
        // last room is cleared (entered = null) it is behind us and must stop saying YOU ARE HERE.
        if (state == MapNodeState.Current && entered == null) state = MapNodeState.Closed;

        switch (state)
        {
            case MapNodeState.Current:
                // Clickable only while it's a node left unfinished, to resume it.
                node.SetLook(roomColor, Color.white, gold, showRing: true, interactable: true, current: true);
                break;
            case MapNodeState.Available:
                node.SetLook(roomColor, Color.white, Color.white, showRing: true, interactable: true, current: false);
                break;
            case MapNodeState.Later:
                Color laterFill = new Color(roomColor.r * 0.45f, roomColor.g * 0.45f, roomColor.b * 0.45f, 0.95f);
                node.SetLook(laterFill, roomColor, roomColor, showRing: true, interactable: false, current: false);
                break;
            default:
                Color closedFill = new Color(roomColor.r * 0.2f, roomColor.g * 0.2f, roomColor.b * 0.2f, 0.3f);
                Color closedIcon = new Color(roomColor.r * 0.5f, roomColor.g * 0.5f, roomColor.b * 0.5f, 0.3f);
                node.SetLook(closedFill, closedIcon, Color.clear, showRing: false, interactable: false, current: false);
                break;
        }
    }

    private void Enter(Node node)
    {
        if (entered != null)
        {
            // The node left unfinished: pick up at the room that wasn't cleared, same plan.
            if (node == entered) LoadRoom();
            return;
        }

        entered = node;
        progress.Enter(node.Column);
        rooms = planner.Plan(node.Type, node.Row, SceneIndex(), SceneIndex() >= ProgressRules.ScenesPerAct - 1, PlayerHealthRatio());
        roomIndex = 0;
        LoadRoom();
    }

    private void LoadRoom()
    {
        PlannedRoom room = rooms[roomIndex];
        roomCompleted = room.IsCalmSpecialRoom;
        Action<WaveManager> setup = room.HasSetup ? room.Apply : null;
        SceneController.Instance.LoadLevel(room.Room, setup, entered.Row, roomIndex == 0, room.IsElite, room.SpecialRoom, room.Rewards);
    }

    /// <summary>Door exit: a cleared room moves straight on to the node's next room; the last one returns to the map.</summary>
    public void LeaveRoom()
    {
        if (entered == null)
        {
            SceneController.Instance.UnloadLevel();
            return;
        }

        if (entered.Type == NodeTypeEnum.FinalFight)
        {
            bool won = roomCompleted;
            entered = null;
            if (won)
            {
                Services.Flow?.EnterHub();
                return;
            }

            progress.StepBack();
            SceneController.Instance.UnloadLevel();
            Refresh();
            return;
        }

        if (roomCompleted && ++roomIndex < rooms.Count)
        {
            LoadRoom();
            return;
        }

        // Leaving before the node's last room is cleared (pause > Return to map) neither passes the
        // node nor restarts it: it stays current on the map, and clicking it resumes the same room.
        if (!roomCompleted)
        {
            SceneController.Instance.UnloadLevel();
            Refresh();
            return;
        }

        entered = null;
        SceneController.Instance.UnloadLevel();
        Refresh();
    }

    /// <summary>
    /// "Return to map" from a room: goes to the map instead of loading the node's next room, keeps
    /// the node current (so clicking it resumes at the next room if one was cleared), and banks any
    /// Buttons still on the floor before the room — and its pickups — are destroyed.
    /// </summary>
    public void ReturnToMap()
    {
        if (entered == null)
        {
            SceneController.Instance.UnloadLevel();
            return;
        }

        CollectFloorButtons();

        if (entered.Type == NodeTypeEnum.FinalFight)
        {
            LeaveRoom();
            return;
        }

        if (roomCompleted)
        {
            roomIndex++;
            if (roomIndex >= rooms.Count) entered = null;
        }

        roomCompleted = false;
        SceneController.Instance.UnloadLevel();
        Refresh();
    }

    private static void CollectFloorButtons()
    {
        WaveManager waves = FindFirstObjectByType<WaveManager>();
        if (waves != null) waves.CollectFloorButtons();
    }

    private static int SceneIndex()
    {
        return Services.Run != null && Services.Run.IsActive ? Services.Run.Scene : 0;
    }

    private static float PlayerHealthRatio()
    {
        var stats = PlayerStatsManager.Instance;
        return stats != null && stats.MaxHealth > 0f ? stats.CurrentHealth / stats.MaxHealth : 1f;
    }

    private void BuildHud()
    {
        if (hudView == null)
        {
            hudView = GetComponent<MapHudView>();
            if (hudView == null) hudView = gameObject.AddComponent<MapHudView>();
        }

        Canvas parentCanvas = nodeArea != null ? nodeArea.GetComponentInParent<Canvas>() : null;
        hudView.EnsureBuilt(parentCanvas != null ? parentCanvas.transform : null);
    }

    private void RefreshHud()
    {
        if (hudView == null) return;

        var run = Services.Run;
        bool active = run != null && run.IsActive;
        var stats = PlayerStatsManager.Instance;
        hudView.Refresh(
            active ? run.Act + 1 : 1,
            active ? run.Scene + 1 : 1,
            active ? run.CurrentTake : 1,
            stats != null ? stats.CurrentHealth : 0f,
            stats != null ? stats.MaxHealth : 0f,
            stats != null ? stats.CurrentCoins : 0);
    }

    private void Inspect(Node node)
    {
        hudView?.ShowInspect(node.Row, node.Type, config != null ? config.rooms : null);
    }
}
