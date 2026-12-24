using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Base of every debug window (Tools/Debug): the game's colours, a title, the time bar and a line
/// that says what is missing when the tool can't work yet.
/// </summary>
public abstract class DebugWindow : EditorWindow
{
    public const string StylePath = "Assets/_Game/Scripts/Editor/DebugTools/DebugTools.uss";
    private const long RefreshMs = 100;

    private Label _notice;

    protected abstract string Heading { get; }

    /// <summary>Fills the window. Runs again after every recompile.</summary>
    protected abstract void Build(VisualElement body);

    /// <summary>Runs ten times a second while the window is open. Returns what is missing, or null.</summary>
    protected abstract string Refresh();

    protected static bool IsPlaying => EditorApplication.isPlaying;

    protected static T OpenWindow<T>(string title) where T : DebugWindow
    {
        T window = GetWindow<T>(title);
        window.minSize = new Vector2(280f, 220f);
        return window;
    }

    private void CreateGUI()
    {
        VisualElement root = rootVisualElement;
        root.Clear();
        root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath));
        root.AddToClassList("debug");

        var header = new VisualElement();
        header.AddToClassList("debug-header");
        header.Add(DebugUi.Text(Heading, "debug-title"));
        header.Add(new TimeBar());
        root.Add(header);

        _notice = DebugUi.Text(string.Empty, "notice", "hidden");
        root.Add(_notice);

        var scroll = new ScrollView(ScrollViewMode.Vertical)
        {
            horizontalScrollerVisibility = ScrollerVisibility.Hidden
        };
        scroll.AddToClassList("debug-scroll");
        scroll.contentContainer.AddToClassList("debug-body");
        root.Add(scroll);
        Build(scroll);

        Tick();
        root.schedule.Execute(Tick).Every(RefreshMs);
    }

    private void Tick()
    {
        string missing = Refresh();
        _notice.EnableInClassList("hidden", string.IsNullOrEmpty(missing));
        _notice.Set(missing ?? string.Empty);
    }
}
