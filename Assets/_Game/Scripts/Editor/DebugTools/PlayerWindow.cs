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

    protected override string Heading => "Player";

    [MenuItem("Tools/Debug/Player")]
    private static void Open() => OpenWindow<PlayerWindow>("Player");

    protected override void Build(VisualElement body)
    {
        var scroll = new ScrollView();
        scroll.AddToClassList("grow");
        body.Add(scroll);

        BuildCheats(DebugUi.Card(scroll, "Cheats"));

        VisualElement live = DebugUi.Card(scroll, "Player tuning");
        live.Add(DebugUi.Toggle("Apply live in Play Mode", PlayerTuningSync.Enabled, on => PlayerTuningSync.Enabled = on,
            "Also applies edits made in the standard Inspector"));
        live.Add(DebugUi.Text("Active items stay applied on top of your edits. These are the real assets: saving keeps changes for everyone.", "muted"));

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
            : $"{stats.CurrentCoins} buttons" + (run ? string.Empty : ". Tickets require an active run started from the menu."));

        foreach ((ScriptableObject asset, Button undo, Button save) in _assets)
        {
            undo.SetEnabled(asset != null && PlayerTuningSync.ChangedSinceSnapshot(asset));
            save.SetEnabled(asset != null && EditorUtility.IsDirty(asset));
        }

        if (!IsPlaying) return "Enter Play Mode to use cheats. Tuning assets can already be edited.";
        return player == null ? "No player right now. Tuning changes will apply in the next room." : null;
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
        _invincible = DebugUi.Toggle("Invincible", false, on => PlayerCheats.Invincible = on);
        _noWaits = DebugUi.Toggle("No dash / special cooldown", false, on => PlayerCheats.NoWaits = on);

        _cheats = new VisualElement();
        _cheats.Add(DebugUi.Row(DebugUi.Text("Health"), _health, _healthText,
            DebugUi.Button("Heal", () => PlayerTuning.CurrentPlayer.playerHealth.ResetHealth())));
        _cheats.Add(DebugUi.Row(_invincible, _noWaits));
        card.Add(_cheats);

        _coins = DebugUi.Button($"+{CoinsPerClick} buttons", () => PlayerStatsManager.Instance.AddCoins(CoinsPerClick));
        _tickets = DebugUi.Button($"+{TicketsPerClick} tickets", () => Services.Run.AddTickets(TicketsPerClick),
            "Saved to the slot at run end, just like normal tickets");
        card.Add(DebugUi.Row(_coins, _tickets));
        _money = DebugUi.Text(string.Empty, "muted");
        card.Add(_money);
    }

    private void BuildAsset(VisualElement parent, ScriptableObject asset)
    {
        VisualElement card = DebugUi.Card(parent, asset.name);
        Button undo = DebugUi.Button("Undo changes", () => PlayerTuningSync.Restore(asset), "Reverts to the values when Play Mode last started");
        Button save = DebugUi.Button("Save", () => AssetDatabase.SaveAssetIfDirty(asset), "Writes the asset to disk", "primary");
        card.Add(DebugUi.Row(undo, save));
        card.Add(DebugUi.Fields(new SerializedObject(asset)));
        _assets.Add((asset, undo, save));
    }
}
