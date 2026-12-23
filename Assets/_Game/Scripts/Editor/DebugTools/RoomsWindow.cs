using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Opens any room in one click, and an empty one to test enemies in peace.</summary>
public class RoomsWindow : DebugWindow
{
    private const string AnyLayout = "Al azar, como en el mapa";

    private readonly List<GameObject> _layouts = new List<GameObject>();
    private Button _play;
    private VisualElement _rooms;
    private VisualElement _tools;
    private DropdownField _layout;
    private SliderInt _row;
    private SliderInt _scene;

    protected override string Heading => "Salas";

    [MenuItem("Tools/Debug/Salas")]
    private static void Open() => OpenWindow<RoomsWindow>("Salas");

    protected override void Build(VisualElement body)
    {
        var scroll = new ScrollView();
        scroll.AddToClassList("grow");
        body.Add(scroll);

        _play = DebugUi.Button("Jugar desde el mapa", RoomJumper.PlayFromMap,
            "Entra en Play en el mapa, sea cual sea la escena abierta. No toca ninguna partida guardada", "primary");
        scroll.Add(_play);

        VisualElement settings = DebugUi.Card(scroll, "Cómo es la sala");
        _row = new SliderInt("Fila del mapa", 1, MapGrid.Rows) { value = 1, showInputField = true, tooltip = "Más arriba, más difícil" };
        _scene = new SliderInt("Escena del acto", 1, ProgressRules.ScenesPerAct) { value = 1, showInputField = true };
        _layouts.Clear();
        _layout = new DropdownField("Layout", new List<string> { AnyLayout }, 0) { tooltip = "Para Combate, Élite y la sala vacía" };
        settings.Add(_row);
        settings.Add(_scene);
        settings.Add(_layout);

        _rooms = DebugUi.Card(scroll, "Ir a una sala");
        _rooms.Add(DebugUi.Row(JumpButton("Sala vacía de pruebas", RoomChoice.Vacia, "Sin oleadas: para probar enemigos e items", "primary")));
        _rooms.Add(DebugUi.Row(
            JumpButton("Combate", RoomChoice.Combate),
            JumpButton("Élite", RoomChoice.Elite),
            JumpButton("Jefe", RoomChoice.Jefe, "En la última escena del acto es el jefe final"),
            JumpButton("Tienda", RoomChoice.Tienda),
            JumpButton("Vida", RoomChoice.Vida),
            JumpButton("Tesoro", RoomChoice.Tesoro)));
        _rooms.Add(DebugUi.Row(
            JumpButton("Misterio", RoomChoice.Misterio, "Sale al azar, como en el mapa"),
            JumpButton("Descanso", RoomChoice.Descanso),
            JumpButton("Trato", RoomChoice.Trato),
            JumpButton("Historia", RoomChoice.Historia)));

        _tools = DebugUi.Card(scroll, "Sala actual");
        _tools.Add(DebugUi.Row(
            DebugUi.Button("Matar la oleada", () => RoomJumper.KillWave(), "Los enemigos de prueba se quedan"),
            DebugUi.Button("Volver al mapa", RoomJumper.BackToMap)));
    }

    protected override string Refresh()
    {
        _play.SetEnabled(!IsPlaying);
        _rooms.SetEnabled(RoomJumper.CanJump);
        _tools.SetEnabled(RoomJumper.CanJump);
        ListLayouts();

        if (!IsPlaying) return "Dale a \"Jugar desde el mapa\" para poder saltar de sala.";
        if (SceneController.Instance == null) return "Esta escena no tiene mapa. Para el juego y dale a \"Jugar desde el mapa\".";
        return Player.IsPaused ? "Cierra la tienda o el menú de pausa para cambiar de sala." : null;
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
