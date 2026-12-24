using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Opens any room in one click, and an empty one to test enemies in peace.</summary>
public class RoomsWindow : DebugWindow
{
    private const string AnyLayout = "Random (same as map)";

    private readonly List<GameObject> _layouts = new List<GameObject>();
    private Button _play;
    private Button _applyLayout;
    private VisualElement _rooms;
    private VisualElement _tools;
    private DropdownField _layout;
    private SliderInt _row;
    private SliderInt _scene;

    protected override string Heading => "Rooms";

    [MenuItem("Tools/Debug/Rooms")]
    private static void Open() => OpenWindow<RoomsWindow>("Rooms");

    protected override void Build(VisualElement body)
    {
        _play = DebugUi.Button("Play from map", RoomJumper.PlayFromMap,
            "Enters Play Mode on the map regardless of open scene. Does not touch any save slot", "primary");
        body.Add(_play);

        VisualElement settings = DebugUi.Card(body, "Room setup");
        _row = new SliderInt("Map row", 1, MapGrid.Rows) { value = 1, showInputField = true, tooltip = "Higher row = higher difficulty" };
        _scene = new SliderInt("Act scene", 1, ProgressRules.ScenesPerAct) { value = 1, showInputField = true };
        _layouts.Clear();
        _layout = new DropdownField("Layout", new List<string> { AnyLayout }, 0) { tooltip = "Used for Combat, Elite, and Empty test rooms" };
        _layout.AddToClassList("field-grow");
        _applyLayout = DebugUi.Button("Apply layout", () => RoomJumper.ApplyLayout(_row.value - 1, _scene.value - 1, PickedLayout()),
            "Reloads the room with the chosen layout (keeps Empty, Combat, or Elite)", "primary");
        _applyLayout.AddToClassList("no-shrink");
        settings.Add(_row);
        settings.Add(_scene);
        settings.Add(DebugUi.Row(_layout, _applyLayout));

        _rooms = DebugUi.Card(body, "Jump to room");
        _rooms.Add(DebugUi.Row(JumpButton("Empty test room", RoomChoice.Empty, "No waves: ideal for testing enemies and items", "primary")));
        _rooms.Add(DebugUi.Row(
            JumpButton("Combat", RoomChoice.Combat),
            JumpButton("Elite", RoomChoice.Elite),
            JumpButton("Boss", RoomChoice.Boss, "On the last scene of an act, loads the final boss"),
            JumpButton("Shop", RoomChoice.Shop),
            JumpButton("Health", RoomChoice.Health),
            JumpButton("Treasure", RoomChoice.Treasure)));
        _rooms.Add(DebugUi.Row(
            JumpButton("Mystery", RoomChoice.Mystery, "Picks randomly, just like the map"),
            JumpButton("Rest", RoomChoice.Rest),
            JumpButton("Deal", RoomChoice.Deal),
            JumpButton("Narrative", RoomChoice.Narrative)));

        _tools = DebugUi.Card(body, "Current room");
        _tools.Add(DebugUi.Row(
            DebugUi.Button("Kill wave", () => RoomJumper.KillWave(), "Test enemies remain"),
            DebugUi.Button("Back to map", RoomJumper.BackToMap)));
    }

    protected override string Refresh()
    {
        _play.SetEnabled(!IsPlaying);
        _applyLayout.SetEnabled(RoomJumper.CanJump);
        _rooms.SetEnabled(RoomJumper.CanJump);
        _tools.SetEnabled(RoomJumper.CanJump);
        ListLayouts();

        if (!IsPlaying) return "Click \"Play from map\" to jump between rooms.";
        if (SceneController.Instance == null) return "This scene has no map. Stop Play Mode and click \"Play from map\".";
        return Player.IsPaused ? "Close the shop or pause menu to switch rooms." : null;
    }

    private Button JumpButton(string text, RoomChoice choice, string hint = null, string style = null) =>
        DebugUi.Button(text, () => RoomJumper.Jump(choice, _row.value - 1, _scene.value - 1, PickedLayout()), hint, style);

    private GameObject PickedLayout() => _layout.index > 0 && _layout.index <= _layouts.Count ? _layouts[_layout.index - 1] : null;

    // The layouts are listed in the map scene, so they are only known in Play Mode.
    private void ListLayouts()
    {
        if (_layouts.Count > 0 || !IsPlaying || SceneController.Instance == null) return;
        _layouts.AddRange(SceneController.Instance.Layouts);
        _layout.choices = new[] { AnyLayout }.Concat(_layouts.Select(layout => layout.name)).ToList();
    }
}
