using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Puts any enemy in front of the player, holds it still or lets it fight, starts its attacks on
/// demand, measures the damage it takes and tunes its numbers.
/// </summary>
public class EnemiesWindow : DebugWindow
{
    private const string PrefabFolder = "Assets/_Game/Prefabs/Enemies";
    private const float Spacing = 2f;

    private readonly List<(GameObject prefab, Button card, Image picture)> _cards = new List<(GameObject, Button, Image)>();
    private readonly List<EnemyRow> _rows = new List<EnemyRow>();

    // Kept through a recompile.
    [SerializeField] private GameObject _prefab;
    [SerializeField] private int _count = 1;
    [SerializeField] private float _distance = 5f;
    [SerializeField] private EnemyDebugMode _mode = EnemyDebugMode.Statue;
    [SerializeField] private bool _wholeRoom;
    [SerializeField] private bool _immortal;
    [SerializeField] private bool _ranges;

    private Enemy _focused;
    private string _problem;
    private VisualElement _spawn;
    private ChoiceBar<EnemyDebugMode> _modes;
    private ChoiceBar<bool> _scopes;
    private ScrollView _list;
    private Label _empty;
    private VisualElement _actions;
    private VisualElement _attacks;
    private Enemy _attacksOf;
    private EnemyTuningPanel _tuning;

    protected override string Heading => "Enemies";

    [MenuItem("Tools/Debug/Enemies")]
    private static void Open() => OpenWindow<EnemiesWindow>("Enemies");

    protected override void Build(VisualElement body)
    {
        BuildSpawn(DebugUi.Card(body, "Spawn"));
        BuildBehaviour(DebugUi.Card(body, "Behaviour"));
        BuildList(DebugUi.Card(body, "Enemies in room"));
        _tuning = new EnemyTuningPanel(Respawn);
        DebugUi.Card(body, "Tuning").Add(_tuning);
    }

    protected override string Refresh()
    {
        foreach ((GameObject prefab, Button card, Image picture) in _cards)
        {
            card.EnableInClassList("on", prefab == _prefab);
            // The previews render in the background.
            if (picture.image == null) picture.image = AssetPreview.GetAssetPreview(prefab);
        }
        _modes.Show(_mode);
        _scopes.Show(_wholeRoom);

        Player player = PlayerTuning.CurrentPlayer;
        _spawn.SetEnabled(player != null);
        ShowEnemies();
        ShowAttacks();
        _tuning.Show(_focused, PrefabOf(_focused));
        _tuning.Refresh();

        if (!IsPlaying) return "Enter Play Mode and load a room. The easiest is the empty test room in Tools/Debug/Rooms.";
        if (player == null) return "No player found: enter a room.";
        return _problem;
    }

    // ---- spawn ------------------------------------------------------------------------------

    private void BuildSpawn(VisualElement card)
    {
        _cards.Clear();
        VisualElement cards = DebugUi.Row();
        foreach (GameObject prefab in Prefabs())
        {
            var picture = new Image { scaleMode = ScaleMode.ScaleToFit };
            picture.AddToClassList("enemy-picture");
            Button button = DebugUi.Button(string.Empty, () => _prefab = prefab, prefab.name, "enemy-card");
            button.Add(picture);
            button.Add(DebugUi.Text(NiceName(prefab.name)));
            cards.Add(button);
            _cards.Add((prefab, button, picture));
        }
        if (_prefab == null && _cards.Count > 0) _prefab = _cards[0].prefab;
        card.Add(cards);

        var count = new SliderInt("Count", 1, 10) { value = _count, showInputField = true };
        count.RegisterValueChangedCallback(change => _count = change.newValue);
        var distance = new Slider("Distance (m)", 2f, 15f) { value = _distance, showInputField = true };
        distance.RegisterValueChangedCallback(change => _distance = change.newValue);
        card.Add(count);
        card.Add(distance);

        _spawn = DebugUi.Row(
            DebugUi.Button("Spawn in front", SpawnPicked, "Does not count for room clear and drops no loot", "primary"),
            DebugUi.Button("Clear test enemies", () =>
            {
                if (EnemyDebugGroup.Current != null) EnemyDebugGroup.Current.Clear();
            }));
        card.Add(_spawn);
    }

    public static List<GameObject> Prefabs()
    {
        return AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder })
            .Select(guid => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(prefab => prefab != null && prefab.GetComponent<Enemy>() != null)
            .OrderBy(prefab => prefab.name)
            .ToList();
    }

    private static string NiceName(string name) => name.Replace("(Clone)", string.Empty).Replace('_', ' ').Trim();

    private void SpawnPicked()
    {
        Player player = PlayerTuning.CurrentPlayer;
        if (player == null || _prefab == null) return;

        Transform body = player.transform;
        int made = 0;
        for (int i = 0; i < _count; i++)
        {
            // Side by side, centred in front of the player.
            float side = (i - (_count - 1) * 0.5f) * Spacing;
            Vector3 spot = body.position + body.forward * _distance + body.right * side;
            EnemyDebugControl control = EnemyDebugGroup.Spawn(_prefab, spot, Quaternion.LookRotation(-body.forward), player.gameObject.scene);
            if (control == null) continue;
            made++;
            ApplyBehaviour(control);
            _focused = control.Enemy;
        }

        _problem = made == _count ? null : $"Only {made} of {_count} fit: no floor ahead. Turn around or move them closer.";
    }

    private void Respawn(Enemy enemy)
    {
        GameObject prefab = PrefabOf(enemy);
        if (prefab == null) return;

        EnemyDebugControl copy = EnemyDebugGroup.Spawn(prefab, enemy.transform.position, enemy.transform.rotation, enemy.gameObject.scene);
        if (copy == null) return;
        if (EnemyPrefabSaver.CopyChanges(enemy, copy.Enemy) > 0) copy.Enemy.Retune();
        ApplyBehaviour(copy);
        _focused = copy.Enemy;
        Destroy(enemy.gameObject);
    }

    private GameObject PrefabOf(Enemy enemy)
    {
        if (enemy == null) return null;
        if (enemy.TryGetComponent(out EnemyDebugControl control) && control.SourcePrefab != null) return control.SourcePrefab;
        string name = enemy.name.Replace("(Clone)", string.Empty).Trim();
        return _cards.Find(card => card.prefab.name == name).prefab;
    }

    // ---- behaviour --------------------------------------------------------------------------

    private void BuildBehaviour(VisualElement card)
    {
        _modes = new ChoiceBar<EnemyDebugMode>(mode => _mode = mode,
            (EnemyDebugMode.Statue, "Statue", "Neither moves nor attacks. Still takes hits and knockback"),
            (EnemyDebugMode.Anchored, "Anchored", "Attacks from its spot and returns to it"),
            (EnemyDebugMode.Normal, "Normal", "Default game behaviour"));
        _scopes = new ChoiceBar<bool>(whole => _wholeRoom = whole,
            (false, "Test enemies only", null),
            (true, "All in room", null));

        card.Add(_modes);
        card.Add(_scopes);
        card.Add(DebugUi.Row(
            DebugUi.Toggle("Immortal", _immortal, on => _immortal = on, "Refills full HP upon reaching zero"),
            DebugUi.Toggle("Show ranges", _ranges, on => _ranges = on, "Gold: detection. Red: attack. Cream: chase leash")));
    }

    private void ApplyBehaviour(EnemyDebugControl control)
    {
        // Out of the scope, an enemy goes back to how the game made it.
        bool inScope = _wholeRoom || EnemyDebugGroup.IsTestEnemy(control.Enemy);
        control.Mode = inScope ? _mode : EnemyDebugMode.Normal;
        control.Immortal = inScope && _immortal;
        if (control.ShowRanges != (inScope && _ranges)) control.ShowRanges = inScope && _ranges;
    }

    // ---- list -------------------------------------------------------------------------------

    private void BuildList(VisualElement card)
    {
        _empty = DebugUi.Text("No enemies yet.", "muted");
        card.Add(_empty);
        _list = new ScrollView(ScrollViewMode.Vertical)
        {
            horizontalScrollerVisibility = ScrollerVisibility.Hidden
        };
        _list.AddToClassList("enemy-list");
        card.Add(_list);
        _rows.Clear();

        _actions = DebugUi.Row(
            DebugUi.Button("Heal", () => _focused.Health.ResetHealth()),
            DebugUi.Button("Kill", () => _focused.Health.Kill()),
            DebugUi.Button("Reset meter", () => EnemyDebugControl.For(_focused).Meter.Reset()),
            DebugUi.Button("Select in scene", () => Selection.activeGameObject = _focused.gameObject));
        card.Add(_actions);
        _attacks = DebugUi.Row();
        card.Add(_attacks);
    }

    private void ShowAttacks()
    {
        if (_attacksOf == _focused && _attacks.childCount > 0) return;
        _attacksOf = _focused;
        _attacks.Clear();
        if (_focused == null)
        {
            _attacks.Add(DebugUi.Text("Select an enemy to trigger its attacks.", "muted"));
            return;
        }

        EnemyDebugControl control = EnemyDebugControl.For(_focused);
        _attacks.Add(DebugUi.Text("Trigger attack:"));
        for (int i = 0; i < control.AttackNames.Length; i++)
        {
            int index = i;
            _attacks.Add(DebugUi.Button(control.AttackNames[i], () =>
            {
                if (control != null) control.StartAttack(index);
            }, "Uses its normal telegraph. A statue performs it once and freezes again"));
        }
    }

    private void ShowEnemies()
    {
        // A dying enemy stays for a moment: nothing to do with it.
        Enemy[] alive = !IsPlaying
            ? System.Array.Empty<Enemy>()
            : FindObjectsByType<Enemy>(FindObjectsSortMode.InstanceID).Where(enemy => enemy.Health != null && enemy.Health.currentHealth > 0f).ToArray();

        if (!alive.SequenceEqual(_rows.Select(row => row.Enemy)))
        {
            _rows.Clear();
            _list.Clear();
            foreach (Enemy enemy in alive)
            {
                var row = new EnemyRow(enemy, EnemyDebugControl.For(enemy), NiceName(enemy.name), () => _focused = enemy);
                _rows.Add(row);
                _list.Add(row);
            }
        }

        if (!alive.Contains(_focused)) _focused = null;
        _empty.EnableInClassList("hidden", alive.Length > 0);
        _actions.SetEnabled(_focused != null);

        foreach (EnemyRow row in _rows)
        {
            ApplyBehaviour(row.Control);
            row.Refresh(row.Enemy == _focused);
        }
    }

    private class EnemyRow : VisualElement
    {
        public readonly Enemy Enemy;
        public readonly EnemyDebugControl Control;
        private readonly ProgressBar _health = new ProgressBar();
        private readonly Label _state = DebugUi.Text(string.Empty, "enemy-state");
        private readonly Label _damage = DebugUi.Text(string.Empty, "grow", "enemy-damage");

        public EnemyRow(Enemy enemy, EnemyDebugControl control, string name, System.Action onPick)
        {
            Enemy = enemy;
            Control = control;
            AddToClassList("enemy-row");
            Add(DebugUi.Text(name, "enemy-name"));
            _health.AddToClassList("enemy-hp");
            Add(_health);
            Add(_state);
            _damage.tooltip = "Last hit, total damage, and DPS of the latest burst";
            Add(_damage);
            RegisterCallback<ClickEvent>(_ => onPick());
        }

        public void Refresh(bool focused)
        {
            EnableInClassList("on", focused);
            _health.highValue = Enemy.Health.maxHealth;
            _health.value = Enemy.Health.currentHealth;
            _health.title = $"{Enemy.Health.currentHealth:0} / {Enemy.Health.maxHealth:0}";
            _state.Set(StateOf(Enemy, Control));

            EnemyDamageMeter meter = Control.Meter;
            _damage.Set(meter.Hits == 0 ? "no hits" : $"{meter.LastHit:0.#} · total {meter.Total:0.#} · {meter.DamagePerSecond:0.#}/s");
        }

        private static string StateOf(Enemy enemy, EnemyDebugControl control)
        {
            if (control.IsAttacking) return "Attacking";
            if (!enemy.enabled) return "Frozen";
            switch (enemy.currentState)
            {
                case Enemy.EnemyState.Patrol: return "Patrol";
                case Enemy.EnemyState.Alert: return "Alert";
                case Enemy.EnemyState.Attack: return "Chasing";
                default: return "Idle";
            }
        }
    }
}
