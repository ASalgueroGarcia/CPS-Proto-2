using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>What the rooms window can open: the map's node types, the rooms they hide, and an empty one.</summary>
public enum RoomChoice { Combat, Elite, Boss, Shop, Health, Treasure, Mystery, Rest, Deal, Narrative, Empty }

/// <summary>Opens any room without playing up to it, planned the same way as the map does.</summary>
[InitializeOnLoad]
public static class RoomJumper
{
    private const string MapScenePath = "Assets/_Game/Scenes/_MapScene.unity";
    private const string MapConfigPath = "Assets/_Game/Data/Map/MapConfig.asset";
    private const string StartedKey = "Spectracle.RoomJumper.Started";
    private const string LastChoiceKey = "Spectracle.RoomJumper.LastChoice";

    static RoomJumper()
    {
        EditorApplication.playModeStateChanged += change =>
        {
            if (change == PlayModeStateChange.EnteredEditMode) SessionState.EraseInt(LastChoiceKey);
            // Only our own start scene: the normal Play button must open the scene being edited again.
            if (change != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(StartedKey, false)) return;
            SessionState.EraseBool(StartedKey);
            EditorSceneManager.playModeStartScene = null;
        };
    }

    public static bool CanJump => EditorApplication.isPlaying && SceneController.Instance != null && !Player.IsPaused;

    /// <summary>True for the rooms that are fought in one of the combat layouts.</summary>
    public static bool UsesLayout(RoomChoice choice) =>
        choice == RoomChoice.Combat || choice == RoomChoice.Elite || choice == RoomChoice.Empty;

    /// <summary>Starts Play Mode on the map, whatever scene is open. No run begins, so no save slot is touched.</summary>
    public static void PlayFromMap()
    {
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(MapScenePath);
        SessionState.SetBool(StartedKey, true);
        EditorApplication.EnterPlaymode();
    }

    /// <param name="row">Map row, from 0: decides the difficulty and which layouts come up.</param>
    /// <param name="scene">Scene of the act, from 0.</param>
    /// <param name="layout">A combat layout, or null to draw one like the map does.</param>
    public static void Jump(RoomChoice choice, int row, int scene, GameObject layout = null)
    {
        if (!CanJump) return;

        SessionState.SetInt(LastChoiceKey, (int)choice);
        PlannedRoom room = Plan(choice, row, scene);
        Action<WaveManager> setup = room.HasSetup ? room.Apply : null;
        // With no wave manager nothing spawns, and the door opens as it does in the shop.
        if (choice == RoomChoice.Empty) setup = waves => Object.DestroyImmediate(waves);

        LeaveMapNode();
        SceneController.Instance.LoadLevel(room.Room, setup, row, true, room.IsElite, room.SpecialRoom, room.Rewards,
            UsesLayout(choice) ? layout : null);
    }

    /// <summary>Reloads the current room with the chosen layout, preserving Empty/Combat/Elite when active.</summary>
    public static void ApplyLayout(int row, int scene, GameObject layout)
    {
        if (!CanJump) return;

        int saved = SessionState.GetInt(LastChoiceKey, -1);
        RoomChoice choice;
        if (saved >= 0 && UsesLayout((RoomChoice)saved)) choice = (RoomChoice)saved;
        else choice = Object.FindFirstObjectByType<WaveManager>() != null ? RoomChoice.Combat : RoomChoice.Empty;

        Jump(choice, row, scene, layout);
    }

    public static void BackToMap()
    {
        if (!CanJump) return;
        SessionState.EraseInt(LastChoiceKey);
        LeaveMapNode();
        SceneController.Instance.UnloadLevel();
    }

    /// <summary>Kills the enemies of the room, not the test ones. The next wave still comes.</summary>
    public static int KillWave()
    {
        int killed = 0;
        foreach (Enemy enemy in Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None))
        {
            if (EnemyDebugGroup.IsTestEnemy(enemy)) continue;
            enemy.Health.Kill();
            killed++;
        }
        return killed;
    }

    public static PlannedRoom Plan(RoomChoice choice, int row, int scene)
    {
        switch (choice)
        {
            case RoomChoice.Combat: return FirstRoom(NodeTypeEnum.Combat, row, scene);
            case RoomChoice.Elite: return FirstRoom(NodeTypeEnum.Elite, row, scene);
            case RoomChoice.Boss: return FirstRoom(NodeTypeEnum.FinalFight, row, scene);
            case RoomChoice.Shop: return FirstRoom(NodeTypeEnum.Shop, row, scene);
            case RoomChoice.Health: return FirstRoom(NodeTypeEnum.Health, row, scene);
            case RoomChoice.Treasure: return FirstRoom(NodeTypeEnum.Treasure, row, scene);
            case RoomChoice.Mystery: return FirstRoom(NodeTypeEnum.Mystery, row, scene);

            // These only come up by chance inside other nodes, so they are built as the planner does.
            case RoomChoice.Rest:
                return new PlannedRoom(RoomType.Treasure,
                    new RoomRewards(currency: 0, healthDropChance: 1f, healAmount: LoadConfig().rooms.restRoomHeal),
                    specialRoom: SpecialRoomKind.Rest);
            case RoomChoice.Deal:
                return new PlannedRoom(RoomType.Treasure, FirstRoom(NodeTypeEnum.Treasure, row, scene).Rewards,
                    specialRoom: SpecialRoomKind.Deal);
            case RoomChoice.Narrative:
                return new PlannedRoom(RoomType.Treasure, new RoomRewards(currency: 0, healthDropChance: 0f),
                    specialRoom: SpecialRoomKind.Narrative);
            default:
                return new PlannedRoom(RoomType.Medium);
        }
    }

    private static MapConfig LoadConfig()
    {
        var config = AssetDatabase.LoadAssetAtPath<MapConfig>(MapConfigPath);
        return config != null ? config : ScriptableObject.CreateInstance<MapConfig>();
    }

    private static PlannedRoom FirstRoom(NodeTypeEnum type, int row, int scene)
    {
        PlayerStatsManager stats = PlayerStatsManager.Instance;
        float hp = stats != null && stats.MaxHealth > 0f ? stats.CurrentHealth / stats.MaxHealth : 1f;
        MapConfig config = LoadConfig();
        var planner = new MapRoomPlanner(config.rooms, new System.Random(), config.generation.eliteFirstRow);
        return planner.Plan(type, row, scene, scene >= ProgressRules.ScenesPerAct - 1, hp)[0];
    }

    private static void LeaveMapNode()
    {
        var map = Object.FindFirstObjectByType<MapBehaviour>(FindObjectsInactive.Include);
        if (map != null) map.DropEnteredNode();
    }
}
