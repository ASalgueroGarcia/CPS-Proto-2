using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Cheats for the running player, and the assets with the player's numbers, applied live.</summary>
public class PlayerWindow : DebugWindow
{
    private const int CoinsPerClick = 100;
    private const int TicketsPerClick = 10;

    private readonly List<(ScriptableObject asset, Button undo, Button save)> _assets =
        new List<(ScriptableObject, Button, Button)>();

    private VisualElement _cheats;
    private Slider _health;
    private Label _healthText;
    private Label _money;
    private Toggle _invincible;
    private Toggle _noWaits;
    private Button _coins;
    private Button _tickets;

    protected override string Heading => "Jugador";

    [MenuItem("Tools/Debug/Jugador")]
    private static void Open() => OpenWindow<PlayerWindow>("Jugador");

    protected override void Build(VisualElement body)
    {
        var scroll = new ScrollView();
        scroll.AddToClassList("grow");
        body.Add(scroll);

        BuildCheats(DebugUi.Card(scroll, "Trucos"));

        VisualElement live = DebugUi.Card(scroll, "Números del jugador");
        live.Add(DebugUi.Toggle("Aplicar al instante en Play", PlayerTuningSync.Enabled, on => PlayerTuningSync.Enabled = on,
            "También vale para lo que cambies en el Inspector normal"));
        live.Add(DebugUi.Text("Los items activos se mantienen encima de lo que cambies. Son los assets de verdad: lo que guardes queda para todos.", "muted"));

        _assets.Clear();
        foreach (ScriptableObject asset in PlayerTuning.Assets) BuildAsset(scroll, asset);
    }

    protected override string Refresh()
    {
        Player player = PlayerTuning.CurrentPlayer;
        Health health = player != null ? player.playerHealth : null;
        _cheats.SetEnabled(health != null);
        if (health != null)
        {
            _health.highValue = health.maxHealth;
            _health.SetValueWithoutNotify(health.currentHealth);
        }
        _healthText.Set(health != null ? $"{health.currentHealth:0} / {health.maxHealth:0}" : "-");
        _invincible.SetValueWithoutNotify(PlayerCheats.Invincible);
        _noWaits.SetValueWithoutNotify(PlayerCheats.NoWaits);

        PlayerStatsManager stats = IsPlaying ? PlayerStatsManager.Instance : null;
        bool run = IsPlaying && Services.Run != null && Services.Run.IsActive;
        _coins.SetEnabled(stats != null);
        _tickets.SetEnabled(run);
        _money.Set(stats == null ? string.Empty
            : $"{stats.CurrentCoins} botones" + (run ? string.Empty : ". Los tickets necesitan una partida empezada desde el menú."));

        foreach ((ScriptableObject asset, Button undo, Button save) in _assets)
        {
            undo.SetEnabled(asset != null && PlayerTuningSync.ChangedSinceSnapshot(asset));
            save.SetEnabled(asset != null && EditorUtility.IsDirty(asset));
        }

        if (!IsPlaying) return "Dale a Play para usar los trucos. Los números se pueden editar ya.";
        return player == null ? "No hay jugador ahora mismo. Los cambios de números llegarán en la próxima sala." : null;
    }

    private void BuildCheats(VisualElement card)
    {
        _health = new Slider(0f, 1f);
        _health.AddToClassList("grow");
        _health.RegisterValueChangedCallback(change =>
        {
            Player player = PlayerTuning.CurrentPlayer;
            // Never 0: that is a player with no HP who has not died.
            if (player != null) player.playerHealth.currentHealth = Mathf.Max(1f, change.newValue);
        });
        _healthText = DebugUi.Text("-", "stat-now");
        _invincible = DebugUi.Toggle("Invencible", false, on => PlayerCheats.Invincible = on);
        _noWaits = DebugUi.Toggle("Dash y especial sin espera", false, on => PlayerCheats.NoWaits = on);

        _cheats = new VisualElement();
        _cheats.Add(DebugUi.Row(DebugUi.Text("Vida"), _health, _healthText,
            DebugUi.Button("Curar", () => PlayerTuning.CurrentPlayer.playerHealth.ResetHealth())));
        _cheats.Add(DebugUi.Row(_invincible, _noWaits));
        card.Add(_cheats);

        _coins = DebugUi.Button($"+{CoinsPerClick} botones", () => PlayerStatsManager.Instance.AddCoins(CoinsPerClick));
        _tickets = DebugUi.Button($"+{TicketsPerClick} tickets", () => Services.Run.AddTickets(TicketsPerClick),
            "Se guardan en la ranura al terminar la partida, como los normales");
        card.Add(DebugUi.Row(_coins, _tickets));
        _money = DebugUi.Text(string.Empty, "muted");
        card.Add(_money);
    }

    private void BuildAsset(VisualElement parent, ScriptableObject asset)
    {
        VisualElement card = DebugUi.Card(parent, asset.name);
        Button undo = DebugUi.Button("Deshacer cambios", () => PlayerTuningSync.Restore(asset), "Vuelve a como estaba al darle a Play por última vez");
        Button save = DebugUi.Button("Guardar", () => AssetDatabase.SaveAssetIfDirty(asset), "Escribe el asset en disco", "primary");
        card.Add(DebugUi.Row(undo, save));
        card.Add(DebugUi.Fields(new SerializedObject(asset)));
        _assets.Add((asset, undo, save));
    }
}
