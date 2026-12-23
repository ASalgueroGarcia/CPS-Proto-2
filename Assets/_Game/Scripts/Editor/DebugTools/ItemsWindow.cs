using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Switches items (PowerUpData) on and off in Play Mode, without buying them, and shows what they
/// do to the stats. On applies the item as a purchase would (no coins spent). Off takes it out of
/// the inventory and undoes its effect. The items stay off the shop while on.
/// </summary>
public class ItemsWindow : DebugWindow
{
    private const int AllFamilies = -1;

    private readonly List<ItemRow> _rows = new List<ItemRow>();
    private readonly List<StatRow> _stats = new List<StatRow>();
    private ScrollView _list;
    private Label _count;
    private VisualElement _bulk;
    private VisualElement _builds;
    private Button _saveBuild;
    private ChoiceBar<int> _families;
    private string _search = string.Empty;
    private int _family = AllFamilies;

    protected override string Heading => "Items";

    private static PlayerStatsManager Stats => IsPlaying ? PlayerStatsManager.Instance : null;
    private static bool CanChange => Stats != null && Stats.CanChangePowerUps;

    [MenuItem("Tools/Debug/Items")]
    private static void Open() => OpenWindow<ItemsWindow>("Items");

    private void OnProjectChange()
    {
        if (_list != null) FillList();
    }

    protected override void Build(VisualElement body)
    {
        var search = new TextField { value = _search, tooltip = "Busca por nombre o por efecto" };
        search.textEdition.placeholder = "Buscar...";
        search.AddToClassList("grow");
        search.RegisterValueChangedCallback(change =>
        {
            _search = change.newValue;
            Filter();
        });
        _count = DebugUi.Text(string.Empty);
        body.Add(DebugUi.Row(search, _count));

        var options = new List<(int, string, string)> { (AllFamilies, "Todos", null) };
        foreach (ItemFamily family in Enum.GetValues(typeof(ItemFamily))) options.Add(((int)family, family.ToString(), null));
        _families = new ChoiceBar<int>(family =>
        {
            _family = family;
            Filter();
        }, options.ToArray());
        body.Add(_families);

        _bulk = DebugUi.Row(
            DebugUi.Button("Activar los que se ven", () => SetVisible(true)),
            DebugUi.Button("Quitar los que se ven", () => SetVisible(false)));
        body.Add(_bulk);

        _list = new ScrollView();
        _list.AddToClassList("card");
        _list.style.flexShrink = 1;
        _list.style.flexGrow = 1;
        _list.style.minHeight = 120;
        body.Add(_list);

        BuildStats(DebugUi.Card(body, "Stats: base y ahora"));
        BuildBuilds(DebugUi.Card(body, "Builds"));
        FillList();
    }

    protected override string Refresh()
    {
        PlayerStatsManager stats = Stats;
        int owned = 0;
        foreach (ItemRow row in _rows)
        {
            bool on = stats != null && stats.HasPowerUp(row.Item);
            if (on) owned++;
            row.Show(on, CanChange);
        }

        _count.Set($"{owned}/{_rows.Count} activos");
        _bulk.SetEnabled(CanChange);
        _saveBuild.SetEnabled(owned > 0);
        _builds.SetEnabled(CanChange);
        foreach (StatRow row in _stats) row.Refresh();

        if (!IsPlaying) return "Dale a Play y entra en una sala para activar items.";
        if (stats == null) return "Todavía no hay jugador en la partida.";
        return CanChange ? null : "Los items solo se pueden cambiar dentro de una sala.";
    }

    // ---- list -------------------------------------------------------------------------------

    private void FillList()
    {
        _rows.Clear();
        _list.Clear();

        var items = new List<PowerUpData>();
        foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(PowerUpData)))
        {
            var item = AssetDatabase.LoadAssetAtPath<PowerUpData>(AssetDatabase.GUIDToAssetPath(guid));
            if (item != null) items.Add(item);
        }
        items.Sort((a, b) => string.Compare(ItemFamilies.NameOf(a), ItemFamilies.NameOf(b), StringComparison.OrdinalIgnoreCase));

        foreach (PowerUpData item in items)
        {
            var row = new ItemRow(item);
            _rows.Add(row);
            _list.Add(row);
        }
        Filter();
    }

    private void Filter()
    {
        _families.Show(_family);
        foreach (ItemRow row in _rows) row.EnableInClassList("hidden", !Matches(row.Item));
    }

    private bool Matches(PowerUpData item)
    {
        if (_family != AllFamilies && !ItemFamilies.Has(item, (ItemFamily)_family)) return false;
        return ItemFamilies.NameOf(item).IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0
            || ItemFamilies.EffectsOf(item).IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    // Only the items on show, so a group of them can be switched in one click.
    private void SetVisible(bool on)
    {
        foreach (ItemRow row in _rows)
        {
            if (Matches(row.Item)) SetOwned(row.Item, on);
        }
    }

    private static void SetOwned(PowerUpData item, bool on)
    {
        if (!CanChange || Stats.HasPowerUp(item) == on) return;
        if (on) Stats.ApplyPowerUpEffect(item);
        else Stats.RemovePowerUp(item);
    }

    private class ItemRow : VisualElement
    {
        public readonly PowerUpData Item;
        private readonly Button _switch;

        public ItemRow(PowerUpData item)
        {
            Item = item;
            AddToClassList("item-row");
            tooltip = item.powerUpDescription;

            var icon = new Image { sprite = item.powerUpIcon, scaleMode = ScaleMode.ScaleToFit };
            icon.AddToClassList("item-icon");
            Add(icon);

            var text = new VisualElement();
            text.AddToClassList("grow");
            text.Add(DebugUi.Text(ItemFamilies.NameOf(item), "item-name"));
            text.Add(DebugUi.Text(ItemFamilies.EffectsOf(item), "muted"));
            // Clicking the name shows the asset, to tune its values in the Inspector.
            text.RegisterCallback<ClickEvent>(_ =>
            {
                Selection.activeObject = item;
                EditorGUIUtility.PingObject(item);
            });
            Add(text);

            Add(DebugUi.Text(item.price.ToString(), "item-price"));
            _switch = DebugUi.Button("OFF", () => SetOwned(item, !ClassListContains("on")), null, "switch");
            Add(_switch);
        }

        public void Show(bool on, bool canChange)
        {
            EnableInClassList("on", on);
            _switch.EnableInClassList("on", on);
            _switch.text = on ? "ON" : "OFF";
            _switch.SetEnabled(canChange);
        }
    }

    // ---- stats ------------------------------------------------------------------------------

    private delegate (float before, float now) ReadStat(PlayerStatsManager stats, Player player, ScissorsWeapon weapon);

    private void BuildStats(VisualElement card)
    {
        _stats.Clear();
        void Add(string name, string format, ReadStat read)
        {
            var row = new StatRow(name, format, read);
            _stats.Add(row);
            card.Add(row);
        }

        Add("Velocidad", "0.##", (s, p, w) => (s.GetBaseStat(PlayerBaseStat.Speed), p.speed));
        Add("Daño del combo", "0.#", (s, p, w) => (s.GetBaseStat(PlayerBaseStat.NormalDamage), p.WeaponBaseDamage * w.NormalDamageMultiplier));
        Add("Prob. de crítico", "0.#%", (s, p, w) => (s.GetBaseStat(PlayerBaseStat.CritChance), p.BaseCritChance * w.CritChanceMultiplier));
        Add("Espera entre golpes", "0.## s", (s, p, w) => (w.Data.attackCooldown, w.Data.attackCooldown * w.NormalCooldownMultiplier));
        Add("Daño del especial", "0.#", (s, p, w) => (s.GetBaseStat(PlayerBaseStat.NormalDamage) * 2f, p.WeaponBaseDamage * 2f * w.SpecialDamageMultiplier));
        Add("Alcance del especial", "0.## m", (s, p, w) => (w.Data.specialRange, w.Data.specialRange * w.SpecialRangeMultiplier));
        Add("Espera del especial", "0.# s", (s, p, w) => (w.Data.specialCooldown, w.Data.specialCooldown * w.SpecialCooldownMultiplier));
        Add("Distancia del dash", "0.## m", (s, p, w) => (s.GetBaseStat(PlayerBaseStat.DashSpeed) * p.dashDuration, p.dashSpeed * p.dashDuration * p.Dash.DistanceMultiplier));
        Add("Espera del dash", "0.## s", (s, p, w) => (0f, p.Dash.Cooldown));
        Add("Daño del dash", "0.#", (s, p, w) => (0f, p.Dash.Damage));
        Add("Vida máxima", "0", (s, p, w) => (p.Data.maxHealth, p.playerHealth.maxHealth));
        Add("Vida de enemigos", "0%", (s, p, w) => (1f, EnemyHealthModifier.m));
        Add("Daño de enemigos", "0%", (s, p, w) => (1f, EnemyDamageModifier.m));
    }

    private class StatRow : VisualElement
    {
        private readonly string _format;
        private readonly ReadStat _read;
        private readonly Label _base = DebugUi.Text("-", "stat-base");
        private readonly Label _now = DebugUi.Text("-", "stat-now");

        public StatRow(string name, string format, ReadStat read)
        {
            _format = format;
            _read = read;
            AddToClassList("stat-row");
            Add(DebugUi.Text(name, "stat-name"));
            Add(_base);
            Add(_now);
        }

        public void Refresh()
        {
            Player player = PlayerTuning.CurrentPlayer;
            ScissorsWeapon weapon = PlayerTuning.WeaponOf(player);
            bool ready = Stats != null && player != null && weapon != null && player.Dash != null && player.playerHealth != null;
            (float before, float now) = ready ? _read(Stats, player, weapon) : (0f, 0f);

            _base.Set(ready ? before.ToString(_format) : "-");
            _now.Set(ready ? now.ToString(_format) : "-");
            _now.EnableInClassList("changed", Mathf.Abs(before - now) > 0.0001f);
        }
    }

    // ---- builds -----------------------------------------------------------------------------

    private void BuildBuilds(VisualElement card)
    {
        var buildName = new TextField { tooltip = "Nombre de la build" };
        buildName.textEdition.placeholder = "Nombre...";
        buildName.AddToClassList("grow");

        _saveBuild = DebugUi.Button("Guardar lo activo", () =>
        {
            if (string.IsNullOrWhiteSpace(buildName.value) || Stats == null) return;
            ItemBuildStore.instance.Put(buildName.value.Trim(), Stats.InventoryItems);
            FillBuilds();
        }, "Guarda los items activos con ese nombre, solo en tu ordenador");

        _builds = DebugUi.Row();
        card.Add(DebugUi.Row(buildName, _saveBuild));
        card.Add(_builds);
        FillBuilds();
    }

    private void FillBuilds()
    {
        _builds.Clear();
        foreach (ItemBuildStore.ItemBuild build in ItemBuildStore.instance.builds)
        {
            _builds.Add(DebugUi.Button($"{build.name} ({build.itemGuids.Count})", () => LoadBuild(build), "Deja activos solo estos items"));
            _builds.Add(DebugUi.Button("Borrar", () =>
            {
                ItemBuildStore.instance.Delete(build);
                FillBuilds();
            }, $"Borra la build {build.name}"));
        }

        if (_builds.childCount == 0)
            _builds.Add(DebugUi.Text("Activa items, ponles nombre y guárdalos para repetir la prueba.", "muted"));
    }

    private void LoadBuild(ItemBuildStore.ItemBuild build)
    {
        List<PowerUpData> wanted = ItemBuildStore.ItemsOf(build);
        foreach (ItemRow row in _rows) SetOwned(row.Item, wanted.Contains(row.Item));
    }
}
