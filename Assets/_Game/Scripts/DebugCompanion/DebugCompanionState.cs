#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Executes debug companion actions on Unity's main thread and builds the JSON state snapshots
/// consumed by the external browser panel. Mirrors Tools/Debug (Items, Enemies, Player, Rooms).
/// </summary>
public sealed class DebugCompanionState
{
    private const float EnemySpacing = 2f;
    private const int CoinsPerClick = 100;
    private const int TicketsPerClick = 10;

    private static readonly HashSet<string> NotEnemyTuning = new HashSet<string>
    {
        "totalSoldiersSpawned", "showG", "radiusV", "lastPointGizCol"
    };

    private readonly DebugCompanionTime _time;
    private DebugCompanionCatalog _catalog;

    // Enemy behaviour settings (applied continuously like EnemiesWindow).
    private EnemyDebugMode _enemyMode = EnemyDebugMode.Statue;
    private bool _wholeRoom;
    private bool _immortal;
    private bool _showRanges;
    private int _focusedEnemyId;
    private string _enemyNotice = string.Empty;

    // Player cheats & live tuning overrides that survive room reloads.
    private bool _invincible;
    private bool _noCooldowns;
    private string _lastRoomChoice;
    private Player _lastPlayer;
    private readonly Dictionary<string, string> _playerBaseline = new Dictionary<string, string>();
    private readonly Dictionary<string, string> _playerOverrides = new Dictionary<string, string>();
    private readonly Dictionary<string, byte[]> _iconCache = new Dictionary<string, byte[]>();

    private string _lanUrl = string.Empty;
    private string _pin = string.Empty;

    public DebugCompanionState(DebugCompanionTime time)
    {
        _time = time;
    }

    public void SetConnectionInfo(string lanUrl, string pin)
    {
        _lanUrl = lanUrl ?? string.Empty;
        _pin = pin ?? string.Empty;
    }

    public DebugCompanionCatalog Catalog
    {
        get
        {
            if (_catalog == null) _catalog = DebugCompanionCatalog.Load();
            return _catalog;
        }
    }

    public void Tick()
    {
        _time.Tick();

        Player player = FindPlayer();
        if (player != null)
        {
            if (player != _lastPlayer)
            {
                _lastPlayer = player;
                CapturePlayerBaselineIfNeeded(player);
                ReapplyPlayerOverrides(player);
            }

            if (_invincible && player.playerHealth != null) player.playerHealth.AlwaysInvulnerable = true;
            if (_noCooldowns)
            {
                if (player.Dash != null) player.Dash.ClearCooldown();
                ScissorsWeapon weapon = WeaponOf(player);
                if (weapon != null) weapon.ClearCooldowns();
            }
        }
        else
        {
            _lastPlayer = null;
        }

        // Keep enemy debug behaviour synced on all alive enemies.
        foreach (Enemy enemy in AliveEnemies())
        {
            ApplyBehaviour(EnemyDebugControl.For(enemy));
        }
    }

    public void ResetSession()
    {
        _time.Reset();
        _invincible = false;
        _noCooldowns = false;
        _lastRoomChoice = null;
        Player player = FindPlayer();
        if (player != null && player.playerHealth != null) player.playerHealth.AlwaysInvulnerable = false;
        _playerOverrides.Clear();
    }

    // ---- state snapshot ---------------------------------------------------------------------

    public string BuildStateJson()
    {
        Player player = FindPlayer();
        ScissorsWeapon weapon = WeaponOf(player);
        PlayerStatsManager stats = PlayerStatsManager.Instance;
        bool hasMap = SceneController.Instance != null;
        bool canJump = hasMap && !Player.IsPaused;
        bool canChangeItems = stats != null && stats.CanChangePowerUps;
        bool hasRun = Services.Run != null && Services.Run.IsActive;

        var snapshot = new StateDto
        {
            sceneName = SceneManager.GetActiveScene().name,
            lanUrl = _lanUrl,
            pin = _pin,
            hasPlayer = player != null,
            hasMap = hasMap,
            isGamePaused = Player.IsPaused,
            canJumpRooms = canJump,
            canChangeItems = canChangeItems,
            hasActiveRun = hasRun,
            paused = _time.Paused,
            speed = _time.Speed,
            timeScale = Time.timeScale,
            enemyMode = _enemyMode.ToString(),
            wholeRoom = _wholeRoom,
            immortal = _immortal,
            showRanges = _showRanges,
            focusedEnemyId = _focusedEnemyId,
            enemyNotice = _enemyNotice,
            invincible = _invincible,
            noCooldowns = _noCooldowns,
            playerHealth = player != null && player.playerHealth != null ? player.playerHealth.currentHealth : 0f,
            playerMaxHealth = player != null && player.playerHealth != null ? player.playerHealth.maxHealth : 0f,
            coins = stats != null ? stats.CurrentCoins : 0,
            mapRows = MapGrid.Rows,
            scenesPerAct = ProgressRules.ScenesPerAct,
            playerChangedCount = _playerOverrides.Count,
            items = BuildItems(stats),
            stats = BuildStats(stats, player, weapon),
            enemyPrefabs = BuildEnemyPrefabs(),
            enemies = BuildEnemies(),
            focusedEnemyFields = BuildFocusedEnemyFields(),
            playerAssets = BuildPlayerAssets(player, weapon),
            layouts = BuildLayouts()
        };

        return JsonUtility.ToJson(snapshot);
    }

    // ---- action dispatcher ------------------------------------------------------------------

    public string HandleActionJson(string requestBody)
    {
        ActionDto req = string.IsNullOrWhiteSpace(requestBody) ? new ActionDto() : JsonUtility.FromJson<ActionDto>(requestBody);
        if (req == null || string.IsNullOrEmpty(req.type)) return Error("Missing action type.");

        try
        {
            switch (req.type)
            {
                // Time
                case "setPaused": _time.SetPaused(req.flag); return Ok();
                case "setSpeed": _time.SetSpeed(req.number); return Ok();
                case "stepFrame": _time.StepFrame(); return Ok();

                // Items
                case "toggleItem": SetItemOwned(req.name, req.flag); return Ok();
                case "setItems": SetItemsOwned(req.names, req.flag); return Ok();
                case "applyBuild": ApplyItemBuild(req.names); return Ok();

                // Enemies
                case "spawnEnemy": SpawnEnemy(req.name, Mathf.Clamp(req.count <= 0 ? 1 : req.count, 1, 10), Mathf.Clamp(req.number <= 0f ? 5f : req.number, 2f, 15f)); return Ok();
                case "clearTestEnemies": if (EnemyDebugGroup.Current != null) EnemyDebugGroup.Current.Clear(); _enemyNotice = string.Empty; return Ok();
                case "setEnemyBehaviour": SetEnemyBehaviour(req.mode, req.wholeRoom, req.immortal, req.showRanges); return Ok();
                case "focusEnemy": _focusedEnemyId = req.id; return Ok();
                case "healEnemy": WithEnemy(req.id, e => e.Health.ResetHealth()); return Ok();
                case "killEnemy": WithEnemy(req.id, e => e.Health.Kill()); return Ok();
                case "resetEnemyMeter": WithEnemy(req.id, e => EnemyDebugControl.For(e).Meter.Reset()); return Ok();
                case "triggerEnemyAttack": WithEnemy(req.id, e => EnemyDebugControl.For(e).StartAttack(req.index)); return Ok();
                case "respawnEnemy": RespawnEnemy(req.id); return Ok();
                case "setEnemyField": SetEnemyField(req.id, req.section, req.field, req.value); return Ok();
                case "exportEnemyTuning": return Ok(ExportEnemyTuning(req.id));

                // Player
                case "setPlayerHealth": SetPlayerHealth(req.number); return Ok();
                case "healPlayer":
                    Player p = FindPlayer();
                    if (p != null && p.playerHealth != null) p.playerHealth.ResetHealth();
                    return Ok();
                case "setInvincible":
                    _invincible = req.flag;
                    Player pi = FindPlayer();
                    if (pi != null && pi.playerHealth != null) pi.playerHealth.AlwaysInvulnerable = req.flag;
                    return Ok();
                case "setNoCooldowns": _noCooldowns = req.flag; return Ok();
                case "addButtons":
                    if (PlayerStatsManager.Instance != null) PlayerStatsManager.Instance.AddCoins(req.count > 0 ? req.count : CoinsPerClick);
                    return Ok();
                case "addTickets":
                    if (Services.Run != null && Services.Run.IsActive) Services.Run.AddTickets(req.count > 0 ? req.count : TicketsPerClick);
                    return Ok();
                case "setPlayerField": SetPlayerField(req.asset, req.field, req.value); return Ok();
                case "undoPlayerTuning": UndoPlayerTuning(req.asset); return Ok();
                case "exportPlayerTuning": return Ok(ExportPlayerTuning());

                // Rooms
                case "loadMapScene": LoadMapScene(); return Ok();
                case "jumpRoom": JumpRoom(req.name, req.row, req.scene, req.layout); return Ok();
                case "applyLayout": ApplyLayout(req.row, req.scene, req.layout); return Ok();
                case "killWave": KillWave(); return Ok();
                case "backToMap": BackToMap(); return Ok();

                default: return Error($"Unknown action: {req.type}");
            }
        }
        catch (Exception ex)
        {
            return Error(ex.Message);
        }
    }

    // ---- item icons -------------------------------------------------------------------------

    public byte[] GetItemIconPng(string itemName)
    {
        if (string.IsNullOrEmpty(itemName)) return null;
        if (_iconCache.TryGetValue(itemName, out byte[] cached)) return cached;

        PowerUpData item = FindItem(itemName);
        if (item == null || item.powerUpIcon == null || item.powerUpIcon.texture == null)
        {
            _iconCache[itemName] = null;
            return null;
        }

        try
        {
            Sprite sprite = item.powerUpIcon;
            Texture2D src = sprite.texture;
            Rect r = sprite.textureRect;
            int size = 48;
            RenderTexture rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, Color.clear);

            Vector2 scale = new Vector2(r.width / src.width, r.height / src.height);
            Vector2 offset = new Vector2(r.x / src.width, r.y / src.height);
            Graphics.Blit(src, rt, scale, offset);

            var copy = new Texture2D(size, size, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            copy.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            byte[] png = copy.EncodeToPNG();
            Object.Destroy(copy);
            _iconCache[itemName] = png;
            return png;
        }
        catch
        {
            _iconCache[itemName] = null;
            return null;
        }
    }

    // ---- items ------------------------------------------------------------------------------

    private ItemDto[] BuildItems(PlayerStatsManager stats)
    {
        PowerUpData[] items = Catalog != null && Catalog.items != null ? Catalog.items : Array.Empty<PowerUpData>();
        var list = new List<ItemDto>(items.Length);
        foreach (PowerUpData item in items)
        {
            if (item == null) continue;
            string displayName = string.IsNullOrEmpty(item.powerUpName) ? item.name : item.powerUpName;
            list.Add(new ItemDto
            {
                id = item.name,
                name = displayName,
                description = item.powerUpDescription ?? string.Empty,
                effects = FormatEffects(item),
                families = FamiliesOf(item),
                price = item.price,
                owned = stats != null && stats.HasPowerUp(item),
                hasIcon = item.powerUpIcon != null
            });
        }
        list.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
        return list.ToArray();
    }

    private StatDto[] BuildStats(PlayerStatsManager stats, Player player, ScissorsWeapon weapon)
    {
        bool ready = stats != null && player != null && weapon != null && player.Dash != null && player.playerHealth != null;
        StatDto Row(string label, string format, Func<float> readBase, Func<float> readNow)
        {
            if (!ready) return new StatDto { name = label, baseValue = "-", nowValue = "-", changed = false };
            float b = readBase();
            float n = readNow();
            return new StatDto
            {
                name = label,
                baseValue = b.ToString(format, CultureInfo.InvariantCulture),
                nowValue = n.ToString(format, CultureInfo.InvariantCulture),
                changed = Mathf.Abs(b - n) > 0.0001f
            };
        }

        return new[]
        {
            Row("Speed", "0.##", () => stats.GetBaseStat(PlayerBaseStat.Speed), () => player.speed),
            Row("Combo damage", "0.#", () => stats.GetBaseStat(PlayerBaseStat.NormalDamage), () => player.WeaponBaseDamage * weapon.NormalDamageMultiplier),
            Row("Crit chance", "0.#%", () => stats.GetBaseStat(PlayerBaseStat.CritChance), () => player.BaseCritChance * weapon.CritChanceMultiplier),
            Row("Attack cooldown", "0.## s", () => weapon.Data.attackCooldown, () => weapon.Data.attackCooldown * weapon.NormalCooldownMultiplier),
            Row("Special damage", "0.#", () => stats.GetBaseStat(PlayerBaseStat.NormalDamage) * 2f, () => player.WeaponBaseDamage * 2f * weapon.SpecialDamageMultiplier),
            Row("Special range", "0.## m", () => weapon.Data.specialRange, () => weapon.Data.specialRange * weapon.SpecialRangeMultiplier),
            Row("Special cooldown", "0.# s", () => weapon.Data.specialCooldown, () => weapon.Data.specialCooldown * weapon.SpecialCooldownMultiplier),
            Row("Dash distance", "0.## m", () => stats.GetBaseStat(PlayerBaseStat.DashSpeed) * player.dashDuration, () => player.dashSpeed * player.dashDuration * player.Dash.DistanceMultiplier),
            Row("Dash cooldown", "0.## s", () => 0f, () => player.Dash.Cooldown),
            Row("Dash damage", "0.#", () => 0f, () => player.Dash.Damage),
            Row("Max health", "0", () => player.Data.maxHealth, () => player.playerHealth.maxHealth),
            Row("Enemy health", "0%", () => 1f, () => EnemyHealthModifier.m),
            Row("Enemy damage", "0%", () => 1f, () => EnemyDamageModifier.m)
        };
    }

    private void SetItemOwned(string itemId, bool on)
    {
        PlayerStatsManager stats = PlayerStatsManager.Instance;
        if (stats == null || !stats.CanChangePowerUps) return;
        PowerUpData item = FindItem(itemId);
        if (item == null || stats.HasPowerUp(item) == on) return;
        if (on) stats.ApplyPowerUpEffect(item);
        else stats.RemovePowerUp(item);
    }

    private void SetItemsOwned(string[] ids, bool on)
    {
        if (ids == null) return;
        foreach (string id in ids) SetItemOwned(id, on);
    }

    private void ApplyItemBuild(string[] ids)
    {
        PlayerStatsManager stats = PlayerStatsManager.Instance;
        if (stats == null || !stats.CanChangePowerUps || Catalog == null) return;
        var wanted = new HashSet<string>(ids ?? Array.Empty<string>());
        foreach (PowerUpData item in Catalog.items)
        {
            if (item == null) continue;
            bool shouldOwn = wanted.Contains(item.name);
            if (stats.HasPowerUp(item) != shouldOwn)
            {
                if (shouldOwn) stats.ApplyPowerUpEffect(item);
                else stats.RemovePowerUp(item);
            }
        }
    }

    private PowerUpData FindItem(string id) =>
        Catalog != null && Catalog.items != null ? Catalog.items.FirstOrDefault(i => i != null && i.name == id) : null;

    // ---- enemies ----------------------------------------------------------------------------

    private EnemyPrefabDto[] BuildEnemyPrefabs()
    {
        GameObject[] prefabs = Catalog != null && Catalog.enemyPrefabs != null ? Catalog.enemyPrefabs : Array.Empty<GameObject>();
        return prefabs.Where(p => p != null)
            .OrderBy(p => p.name, StringComparer.OrdinalIgnoreCase)
            .Select(p => new EnemyPrefabDto { id = p.name, name = NiceName(p.name) })
            .ToArray();
    }

    private EnemyDto[] BuildEnemies()
    {
        Enemy[] alive = AliveEnemies();
        if (!alive.Any(e => e.GetInstanceID() == _focusedEnemyId))
            _focusedEnemyId = alive.Length > 0 ? alive[0].GetInstanceID() : 0;

        var rows = new EnemyDto[alive.Length];
        for (int i = 0; i < alive.Length; i++)
        {
            Enemy e = alive[i];
            EnemyDebugControl c = EnemyDebugControl.For(e);
            rows[i] = new EnemyDto
            {
                id = e.GetInstanceID(),
                name = NiceName(e.name),
                isTestEnemy = EnemyDebugGroup.IsTestEnemy(e),
                hp = e.Health.currentHealth,
                maxHp = e.Health.maxHealth,
                state = StateOf(e, c),
                hits = c.Meter.Hits,
                lastHit = c.Meter.LastHit,
                totalDamage = c.Meter.Total,
                dps = c.Meter.DamagePerSecond,
                attacks = c.AttackNames
            };
        }
        return rows;
    }

    private void SpawnEnemy(string prefabName, int count, float distance)
    {
        Player player = FindPlayer();
        GameObject prefab = FindEnemyPrefab(prefabName);
        if (player == null || prefab == null) return;

        Transform body = player.transform;
        int made = 0;
        for (int i = 0; i < count; i++)
        {
            float side = (i - (count - 1) * 0.5f) * EnemySpacing;
            Vector3 spot = body.position + body.forward * distance + body.right * side;
            EnemyDebugControl control = EnemyDebugGroup.Spawn(prefab, spot, Quaternion.LookRotation(-body.forward), player.gameObject.scene);
            if (control == null) continue;
            made++;
            ApplyBehaviour(control);
            _focusedEnemyId = control.Enemy.GetInstanceID();
        }
        _enemyNotice = made == count ? string.Empty : $"Only {made} of {count} fit: no floor ahead. Turn around or move them closer.";
    }

    private void SetEnemyBehaviour(string mode, bool wholeRoom, bool immortal, bool showRanges)
    {
        if (Enum.TryParse(mode, true, out EnemyDebugMode parsed)) _enemyMode = parsed;
        _wholeRoom = wholeRoom;
        _immortal = immortal;
        _showRanges = showRanges;
        foreach (Enemy e in AliveEnemies()) ApplyBehaviour(EnemyDebugControl.For(e));
    }

    private void ApplyBehaviour(EnemyDebugControl control)
    {
        bool inScope = _wholeRoom || EnemyDebugGroup.IsTestEnemy(control.Enemy);
        control.Mode = inScope ? _enemyMode : EnemyDebugMode.Normal;
        control.Immortal = inScope && _immortal;
        if (control.ShowRanges != (inScope && _showRanges)) control.ShowRanges = inScope && _showRanges;
    }

    private void RespawnEnemy(int id)
    {
        Enemy enemy = FindEnemy(id);
        if (enemy == null) return;
        GameObject prefab = enemy.TryGetComponent(out EnemyDebugControl c) && c.SourcePrefab != null
            ? c.SourcePrefab
            : FindEnemyPrefab(enemy.name.Replace("(Clone)", string.Empty).Trim());
        if (prefab == null) return;

        EnemyDebugControl copy = EnemyDebugGroup.Spawn(prefab, enemy.transform.position, enemy.transform.rotation, enemy.gameObject.scene);
        if (copy == null) return;
        CopyEnemySettings(enemy, copy.Enemy);
        copy.Enemy.Retune();
        ApplyBehaviour(copy);
        _focusedEnemyId = copy.Enemy.GetInstanceID();
        Object.Destroy(enemy.gameObject);
    }

    private static void CopyEnemySettings(Enemy from, Enemy to)
    {
        foreach (FieldInfo f in TunableFieldsOf(typeof(EnemySettings)))
            f.SetValue(to.Settings, f.GetValue(from.Settings));

        var srcStrategy = from.AttackStrategy as MonoBehaviour;
        Component dstStrategy = srcStrategy != null ? to.GetComponent(srcStrategy.GetType()) : null;
        if (srcStrategy == null || dstStrategy == null) return;
        foreach (FieldInfo f in TunableFieldsOf(srcStrategy.GetType()))
            f.SetValue(dstStrategy, f.GetValue(srcStrategy));
    }

    private FieldDto[] BuildFocusedEnemyFields()
    {
        Enemy enemy = FindEnemy(_focusedEnemyId);
        if (enemy == null) return Array.Empty<FieldDto>();

        var fields = new List<FieldDto>();
        if (!(enemy.AttackStrategy is CaterpillarAttack))
        {
            foreach (FieldInfo f in TunableFieldsOf(typeof(EnemySettings)))
            {
                if (enemy.AttackStrategy is AliceAttack && f.Name == "maxHealth") continue;
                fields.Add(MakeField("Enemy", f, enemy.Settings));
            }
        }

        if (enemy.AttackStrategy is MonoBehaviour strategy)
        {
            foreach (FieldInfo f in TunableFieldsOf(strategy.GetType()))
                fields.Add(MakeField("Attack", f, strategy));

            ScriptableObject settingsAsset = SettingsAssetOf(strategy);
            if (settingsAsset != null)
            {
                foreach (FieldInfo f in TunableFieldsOf(settingsAsset.GetType()))
                    fields.Add(MakeField(settingsAsset.name, f, settingsAsset));
            }
        }
        return fields.ToArray();
    }

    private void SetEnemyField(int id, string section, string fieldName, string rawValue)
    {
        Enemy enemy = FindEnemy(id);
        if (enemy == null) return;

        object target = null;
        if (section == "Enemy") target = enemy.Settings;
        else if (section == "Attack") target = enemy.AttackStrategy as MonoBehaviour;
        else if (enemy.AttackStrategy is MonoBehaviour strategy)
        {
            ScriptableObject asset = SettingsAssetOf(strategy);
            if (asset != null && asset.name == section) target = asset;
        }
        if (target == null) return;

        FieldInfo field = TunableFieldsOf(target.GetType()).FirstOrDefault(f => f.Name == fieldName);
        if (field == null || !TryParseValue(field.FieldType, rawValue, out object parsed)) return;
        field.SetValue(target, parsed);
        if (section == "Enemy") enemy.Retune();
    }

    private string ExportEnemyTuning(int id)
    {
        Enemy enemy = FindEnemy(id);
        if (enemy == null) return "{}";
        var sb = new StringBuilder();
        sb.Append("{\n  \"enemy\": \"").Append(Escape(NiceName(enemy.name))).Append("\"");
        AppendObjectFields(sb, "Enemy", enemy.Settings);
        if (enemy.AttackStrategy is MonoBehaviour strategy)
        {
            AppendObjectFields(sb, "Attack", strategy);
            ScriptableObject asset = SettingsAssetOf(strategy);
            if (asset != null) AppendObjectFields(sb, asset.name, asset);
        }
        sb.Append("\n}");
        return sb.ToString();
    }

    // ---- player -----------------------------------------------------------------------------

    private PlayerAssetDto[] BuildPlayerAssets(Player player, ScissorsWeapon weapon)
    {
        if (player == null) return Array.Empty<PlayerAssetDto>();

        var assets = new List<PlayerAssetDto>();
        void Add(string assetName, object obj)
        {
            if (obj == null) return;
            var fields = new List<FieldDto>();
            foreach (FieldInfo f in TunableFieldsOf(obj.GetType()))
            {
                FieldDto dto = MakeField(assetName, f, obj);
                dto.changed = _playerOverrides.ContainsKey(Key(assetName, f.Name));
                fields.Add(dto);
            }
            assets.Add(new PlayerAssetDto
            {
                name = assetName,
                hasChanges = fields.Any(f => f.changed),
                fields = fields.ToArray()
            });
        }

        Add("PlayerConfig", player.Config);
        Add("PlayerData", player.Data);
        if (weapon != null) Add("ScissorsWeaponData", weapon.Data);
        return assets.ToArray();
    }

    private void SetPlayerHealth(float hp)
    {
        Player p = FindPlayer();
        if (p != null && p.playerHealth != null)
            p.playerHealth.currentHealth = Mathf.Clamp(hp, 1f, p.playerHealth.maxHealth);
    }

    private void SetPlayerField(string assetName, string fieldName, string rawValue)
    {
        Player player = FindPlayer();
        if (player == null) return;
        CapturePlayerBaselineIfNeeded(player);

        if (!TryApplyPlayerField(player, assetName, fieldName, rawValue)) return;

        string key = Key(assetName, fieldName);
        if (_playerBaseline.TryGetValue(key, out string initial) && initial == rawValue)
            _playerOverrides.Remove(key);
        else
            _playerOverrides[key] = rawValue;
    }

    private void UndoPlayerTuning(string assetName)
    {
        Player player = FindPlayer();
        var keys = _playerOverrides.Keys
            .Where(k => string.IsNullOrEmpty(assetName) || k.StartsWith(assetName + ".", StringComparison.Ordinal))
            .ToList();

        foreach (string key in keys)
        {
            _playerOverrides.Remove(key);
            if (player == null || !_playerBaseline.TryGetValue(key, out string initial)) continue;
            int dot = key.IndexOf('.');
            TryApplyPlayerField(player, key.Substring(0, dot), key.Substring(dot + 1), initial);
        }
    }

    private string ExportPlayerTuning()
    {
        Player player = FindPlayer();
        if (player == null) return "{}";
        var sb = new StringBuilder();
        sb.Append("{");
        bool first = true;
        void Write(string assetName, object obj)
        {
            if (obj == null) return;
            if (!first) sb.Append(",");
            first = false;
            sb.Append("\n  \"").Append(Escape(assetName)).Append("\": {");
            FieldInfo[] fields = TunableFieldsOf(obj.GetType());
            for (int i = 0; i < fields.Length; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append("\n    \"").Append(fields[i].Name).Append("\": ").Append(FormatJsonValue(fields[i].GetValue(obj)));
            }
            sb.Append("\n  }");
        }
        Write("PlayerConfig", player.Config);
        Write("PlayerData", player.Data);
        ScissorsWeapon w = WeaponOf(player);
        if (w != null) Write("ScissorsWeaponData", w.Data);
        sb.Append("\n}");
        return sb.ToString();
    }

    private void CapturePlayerBaselineIfNeeded(Player player)
    {
        if (_playerBaseline.Count > 0 || player == null) return;
        void Capture(string assetName, object obj)
        {
            if (obj == null) return;
            foreach (FieldInfo f in TunableFieldsOf(obj.GetType()))
                _playerBaseline[Key(assetName, f.Name)] = FormatValue(f.GetValue(obj));
        }
        Capture("PlayerConfig", player.Config);
        Capture("PlayerData", player.Data);
        ScissorsWeapon w = WeaponOf(player);
        if (w != null) Capture("ScissorsWeaponData", w.Data);
    }

    private void ReapplyPlayerOverrides(Player player)
    {
        foreach (KeyValuePair<string, string> entry in _playerOverrides)
        {
            int dot = entry.Key.IndexOf('.');
            TryApplyPlayerField(player, entry.Key.Substring(0, dot), entry.Key.Substring(dot + 1), entry.Value);
        }
    }

    private static bool TryApplyPlayerField(Player player, string assetName, string fieldName, string rawValue)
    {
        ScissorsWeapon weapon = WeaponOf(player);
        object target = assetName == "PlayerConfig" ? (object)player.Config
            : assetName == "PlayerData" ? player.Data
            : assetName == "ScissorsWeaponData" && weapon != null ? weapon.Data
            : null;
        if (target == null) return false;

        FieldInfo field = TunableFieldsOf(target.GetType()).FirstOrDefault(f => f.Name == fieldName);
        if (field == null || !TryParseValue(field.FieldType, rawValue, out object now)) return false;

        object before = field.GetValue(target);
        field.SetValue(target, now);

        if (assetName == "PlayerConfig")
        {
            if (fieldName == nameof(PlayerConfig.speed)) PushBase(player, PlayerBaseStat.Speed, (float)now);
            else if (fieldName == nameof(PlayerConfig.dashSpeed)) PushBase(player, PlayerBaseStat.DashSpeed, (float)now);
        }
        else if (assetName == "PlayerData")
        {
            if (fieldName == nameof(PlayerData.maxHealth)) PushMaxHealth(player, (float)now - (float)before);
        }
        else if (assetName == "ScissorsWeaponData" && weapon != null)
        {
            if (fieldName == nameof(ScissorsWeaponData.weaponBaseDamage)) PushBase(player, PlayerBaseStat.NormalDamage, (float)now);
            else if (fieldName == nameof(ScissorsWeaponData.baseCritChance)) PushBase(player, PlayerBaseStat.CritChance, (float)now);
            else if (fieldName == nameof(ScissorsWeaponData.comboResetTime) || fieldName == nameof(ScissorsWeaponData.attackCooldown))
                weapon.RefreshTuning();
        }
        return true;
    }

    private static void PushBase(Player player, PlayerBaseStat stat, float value)
    {
        if (PlayerStatsManager.Instance != null && PlayerStatsManager.Instance.SetBaseStat(stat, value)) return;
        switch (stat)
        {
            case PlayerBaseStat.Speed: player.speed = value; break;
            case PlayerBaseStat.DashSpeed: player.dashSpeed = value; break;
            case PlayerBaseStat.NormalDamage: player.WeaponBaseDamage = value; break;
            case PlayerBaseStat.CritChance: player.BaseCritChance = value; break;
        }
    }

    private static void PushMaxHealth(Player player, float delta)
    {
        if (PlayerStatsManager.Instance != null && PlayerStatsManager.Instance.ShiftMaxHealth(delta)) return;
        if (player.playerHealth == null) return;
        player.playerHealth.maxHealth = Mathf.Max(1f, player.playerHealth.maxHealth + delta);
        if (delta > 0f) player.playerHealth.currentHealth += delta;
    }

    // ---- rooms ------------------------------------------------------------------------------

    private string[] BuildLayouts()
    {
        if (SceneController.Instance == null) return Array.Empty<string>();
        return SceneController.Instance.Layouts.Select(l => l.name).ToArray();
    }

    private static void LoadMapScene()
    {
        Player.IsPaused = false;
        SceneManager.LoadScene("_MapScene", LoadSceneMode.Single);
    }

    private void JumpRoom(string choice, int row, int scene, string layoutName)
    {
        if (SceneController.Instance == null || Player.IsPaused) return;
        _lastRoomChoice = choice;
        row = Mathf.Clamp(row, 0, MapGrid.LastRow);
        scene = Mathf.Clamp(scene, 0, ProgressRules.ScenesPerAct - 1);

        PlannedRoom room = PlanRoom(choice, row, scene);
        Action<WaveManager> setup = room.HasSetup ? room.Apply : null;
        if (string.Equals(choice, "Empty", StringComparison.OrdinalIgnoreCase))
            setup = waves => Object.DestroyImmediate(waves);

        bool usesLayout = IsLayoutChoice(choice);

        GameObject layout = usesLayout && !string.IsNullOrEmpty(layoutName)
            ? SceneController.Instance.Layouts.FirstOrDefault(l => l.name == layoutName)
            : null;

        LeaveMapNode();
        SceneController.Instance.LoadLevel(room.Room, setup, row, true, room.IsElite, room.SpecialRoom, room.Rewards, layout);
    }

    private void ApplyLayout(int row, int scene, string layoutName)
    {
        if (SceneController.Instance == null || Player.IsPaused) return;
        string choice = IsLayoutChoice(_lastRoomChoice)
            ? _lastRoomChoice
            : Object.FindFirstObjectByType<WaveManager>() != null ? "Combat" : "Empty";
        JumpRoom(choice, row, scene, layoutName);
    }

    private static bool IsLayoutChoice(string choice) =>
        string.Equals(choice, "Combat", StringComparison.OrdinalIgnoreCase)
        || string.Equals(choice, "Elite", StringComparison.OrdinalIgnoreCase)
        || string.Equals(choice, "Empty", StringComparison.OrdinalIgnoreCase);

    private PlannedRoom PlanRoom(string choice, int row, int scene)
    {
        switch (choice)
        {
            case "Combat": return FirstRoom(NodeTypeEnum.Combat, row, scene);
            case "Elite": return FirstRoom(NodeTypeEnum.Elite, row, scene);
            case "Boss": return FirstRoom(NodeTypeEnum.FinalFight, row, scene);
            case "Shop": return FirstRoom(NodeTypeEnum.Shop, row, scene);
            case "Health": return FirstRoom(NodeTypeEnum.Health, row, scene);
            case "Treasure": return FirstRoom(NodeTypeEnum.Treasure, row, scene);
            case "Mystery": return FirstRoom(NodeTypeEnum.Mystery, row, scene);
            case "Rest":
                return new PlannedRoom(RoomType.Treasure,
                    new RoomRewards(currency: 0, healthDropChance: 1f, healAmount: GetMapConfig().rooms.restRoomHeal),
                    specialRoom: SpecialRoomKind.Rest);
            case "Deal":
                return new PlannedRoom(RoomType.Treasure, FirstRoom(NodeTypeEnum.Treasure, row, scene).Rewards,
                    specialRoom: SpecialRoomKind.Deal);
            case "Narrative":
                return new PlannedRoom(RoomType.Treasure, new RoomRewards(currency: 0, healthDropChance: 0f),
                    specialRoom: SpecialRoomKind.Narrative);
            default:
                return new PlannedRoom(RoomType.Medium);
        }
    }

    private PlannedRoom FirstRoom(NodeTypeEnum type, int row, int scene)
    {
        PlayerStatsManager stats = PlayerStatsManager.Instance;
        float hp = stats != null && stats.MaxHealth > 0f ? stats.CurrentHealth / stats.MaxHealth : 1f;
        MapConfig config = GetMapConfig();
        var planner = new MapRoomPlanner(config.rooms, new System.Random(), config.generation.eliteFirstRow);
        return planner.Plan(type, row, scene, scene >= ProgressRules.ScenesPerAct - 1, hp)[0];
    }

    private MapConfig GetMapConfig()
    {
        if (Catalog != null && Catalog.mapConfig != null) return Catalog.mapConfig;
        return ScriptableObject.CreateInstance<MapConfig>();
    }

    private static void KillWave()
    {
        foreach (Enemy enemy in Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None))
        {
            if (EnemyDebugGroup.IsTestEnemy(enemy)) continue;
            enemy.Health.Kill();
        }
    }

    private void BackToMap()
    {
        if (SceneController.Instance == null || Player.IsPaused) return;
        _lastRoomChoice = null;
        LeaveMapNode();
        SceneController.Instance.UnloadLevel();
    }

    private static void LeaveMapNode()
    {
        var map = Object.FindFirstObjectByType<MapBehaviour>(FindObjectsInactive.Include);
        if (map != null) map.DropEnteredNode();
    }

    // ---- helpers ----------------------------------------------------------------------------

    private static Player FindPlayer() => Object.FindFirstObjectByType<Player>();

    private static ScissorsWeapon WeaponOf(Player player) =>
        player != null && player.Weapon != null ? player.Weapon.CurrentWeapon as ScissorsWeapon : null;

    private static Enemy[] AliveEnemies() =>
        Object.FindObjectsByType<Enemy>(FindObjectsSortMode.InstanceID)
            .Where(e => e.Health != null && e.Health.currentHealth > 0f)
            .ToArray();

    private static Enemy FindEnemy(int instanceId) =>
        AliveEnemies().FirstOrDefault(e => e.GetInstanceID() == instanceId);

    private static void WithEnemy(int id, Action<Enemy> action)
    {
        Enemy enemy = FindEnemy(id);
        if (enemy != null) action(enemy);
    }

    private GameObject FindEnemyPrefab(string name) =>
        Catalog != null && Catalog.enemyPrefabs != null
            ? Catalog.enemyPrefabs.FirstOrDefault(p => p != null && p.name == name)
            : null;

    private static string NiceName(string name) => name.Replace("(Clone)", string.Empty).Replace('_', ' ').Trim();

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

    private static ScriptableObject SettingsAssetOf(MonoBehaviour strategy)
    {
        FieldInfo field = strategy.GetType().GetField("settings", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        return field != null ? field.GetValue(strategy) as ScriptableObject : null;
    }

    private static FieldInfo[] TunableFieldsOf(Type type)
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var found = new List<FieldInfo>();
        for (Type current = type; current != null && current != typeof(MonoBehaviour) && current != typeof(ScriptableObject) && current != typeof(object); current = current.BaseType)
        {
            foreach (FieldInfo f in current.GetFields(Flags | BindingFlags.DeclaredOnly))
            {
                if (f.IsStatic || f.IsInitOnly || NotEnemyTuning.Contains(f.Name)) continue;
                bool serialized = f.IsPublic || f.GetCustomAttribute<SerializeField>() != null;
                if (!serialized) continue;
                if (f.FieldType == typeof(float) || f.FieldType == typeof(int) || f.FieldType == typeof(bool))
                    found.Add(f);
            }
        }
        return found.ToArray();
    }

    private static FieldDto MakeField(string section, FieldInfo field, object target)
    {
        string kind = field.FieldType == typeof(bool) ? "bool" : field.FieldType == typeof(int) ? "int" : "float";
        return new FieldDto
        {
            section = section,
            name = field.Name,
            label = SplitWords(field.Name),
            kind = kind,
            value = FormatValue(field.GetValue(target))
        };
    }

    private static string FormatValue(object value)
    {
        if (value is bool b) return b ? "true" : "false";
        if (value is float f) return f.ToString("0.####", CultureInfo.InvariantCulture);
        if (value is int i) return i.ToString(CultureInfo.InvariantCulture);
        return value != null ? value.ToString() : string.Empty;
    }

    private static string FormatJsonValue(object value)
    {
        if (value is bool b) return b ? "true" : "false";
        if (value is float f) return f.ToString("0.####", CultureInfo.InvariantCulture);
        if (value is int i) return i.ToString(CultureInfo.InvariantCulture);
        return "\"" + Escape(value != null ? value.ToString() : string.Empty) + "\"";
    }

    private static bool TryParseValue(Type type, string raw, out object parsed)
    {
        parsed = null;
        if (type == typeof(bool) && bool.TryParse(raw, out bool b)) { parsed = b; return true; }
        if (type == typeof(int) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i)) { parsed = i; return true; }
        if (type == typeof(float) && float.TryParse(raw.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && !float.IsNaN(f) && !float.IsInfinity(f))
        {
            parsed = f;
            return true;
        }
        return false;
    }

    private static void AppendObjectFields(StringBuilder sb, string label, object obj)
    {
        FieldInfo[] fields = TunableFieldsOf(obj.GetType());
        if (fields.Length == 0) return;
        sb.Append(",\n  \"").Append(Escape(label)).Append("\": {");
        for (int i = 0; i < fields.Length; i++)
        {
            if (i > 0) sb.Append(",");
            sb.Append("\n    \"").Append(fields[i].Name).Append("\": ").Append(FormatJsonValue(fields[i].GetValue(obj)));
        }
        sb.Append("\n  }");
    }

    private static string Key(string asset, string field) => asset + "." + field;

    private static string FormatEffects(PowerUpData item)
    {
        if (item.effects == null || item.effects.Length == 0) return "(no effects)";
        var parts = new List<string>(item.effects.Length);
        foreach (PowerUpData.PowerUpEffect effect in item.effects)
        {
            if (effect != null)
                parts.Add($"{SplitWords(effect.type.ToString())} {effect.value.ToString("0.##", CultureInfo.InvariantCulture)}");
        }
        return string.Join(", ", parts);
    }

    private static string[] FamiliesOf(PowerUpData item)
    {
        if (item.effects == null || item.effects.Length == 0) return new[] { "Other" };
        var found = new HashSet<string>();
        foreach (PowerUpData.PowerUpEffect effect in item.effects)
        {
            if (effect != null) found.Add(FamilyOf(effect.type));
        }
        if (found.Count == 0) found.Add("Other");
        return found.ToArray();
    }

    private static string FamilyOf(PowerUpData.PowerUpType type)
    {
        switch (type)
        {
            case PowerUpData.PowerUpType.NormalDamage:
            case PowerUpData.PowerUpType.CriticalDamage:
            case PowerUpData.PowerUpType.NormalAttackVelocityAndLessDmg:
            case PowerUpData.PowerUpType.NormalAttackCooldownMultiplier:
            case PowerUpData.PowerUpType.NormalAttackDamageMultiplier:
            case PowerUpData.PowerUpType.NormalAttackComboStep:
            case PowerUpData.PowerUpType.CritChanceMultiplier:
            case PowerUpData.PowerUpType.KnockbackIntoPits:
            case PowerUpData.PowerUpType.ComboDisk:
                return "Attack";
            case PowerUpData.PowerUpType.SpecialDamage:
            case PowerUpData.PowerUpType.Stun:
            case PowerUpData.PowerUpType.HeavyAttackCooldownMultiplier:
            case PowerUpData.PowerUpType.HeavyAttackDamageMultiplier:
            case PowerUpData.PowerUpType.HeavyAttackRangeMultiplier:
            case PowerUpData.PowerUpType.HeavyAttackAOE:
            case PowerUpData.PowerUpType.HeavyAttackExplosion:
                return "Special";
            case PowerUpData.PowerUpType.DashSpeed:
            case PowerUpData.PowerUpType.DashDamage:
            case PowerUpData.PowerUpType.DashDistance:
            case PowerUpData.PowerUpType.DashAOEEffect:
            case PowerUpData.PowerUpType.DashCooldown:
                return "Dash";
            case PowerUpData.PowerUpType.Health:
            case PowerUpData.PowerUpType.PlayerInvincibility:
            case PowerUpData.PowerUpType.HealthDropChance:
            case PowerUpData.PowerUpType.DisableHealthDrops:
            case PowerUpData.PowerUpType.HealOnComboFinisherKill:
            case PowerUpData.PowerUpType.HealOnHeavyAttackKill:
                return "Health";
            case PowerUpData.PowerUpType.EnemyLoot:
            case PowerUpData.PowerUpType.EnemySpawn:
            case PowerUpData.PowerUpType.EnemyHealthReduction:
            case PowerUpData.PowerUpType.EnemyHealthMultiplier:
            case PowerUpData.PowerUpType.EnemyDamage:
            case PowerUpData.PowerUpType.EnemyTicketDropLoot:
                return "Enemies";
            default:
                return "Other";
        }
    }

    private static string SplitWords(string name)
    {
        if (string.IsNullOrEmpty(name)) return string.Empty;
        string trimmed = name.TrimStart('_');
        var sb = new StringBuilder(trimmed.Length + 6);
        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            if (i == 0) { sb.Append(char.ToUpperInvariant(c)); continue; }
            if (char.IsUpper(c) && (char.IsLower(trimmed[i - 1]) || (i + 1 < trimmed.Length && char.IsLower(trimmed[i + 1]))))
                sb.Append(' ');
            sb.Append(c);
        }
        return sb.ToString();
    }

    private static string Ok(string payload = null) =>
        JsonUtility.ToJson(new ActionResultDto { ok = true, payload = payload ?? string.Empty });

    private static string Error(string message) =>
        JsonUtility.ToJson(new ActionResultDto { ok = false, error = message });

    private static string Escape(string text) =>
        text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", string.Empty);

    // ---- JSON DTOs --------------------------------------------------------------------------

    [Serializable]
    private class ActionDto
    {
        public string type;
        public string name;
        public string[] names;
        public string mode;
        public string asset;
        public string section;
        public string field;
        public string value;
        public string layout;
        public bool flag;
        public bool wholeRoom;
        public bool immortal;
        public bool showRanges;
        public float number;
        public int id;
        public int index;
        public int count;
        public int row;
        public int scene;
    }

    [Serializable]
    private class ActionResultDto
    {
        public bool ok;
        public string error;
        public string payload;
    }

    [Serializable]
    private class StateDto
    {
        public string sceneName;
        public string lanUrl;
        public string pin;
        public bool hasPlayer;
        public bool hasMap;
        public bool isGamePaused;
        public bool canJumpRooms;
        public bool canChangeItems;
        public bool hasActiveRun;
        public bool paused;
        public float speed;
        public float timeScale;
        public string enemyMode;
        public bool wholeRoom;
        public bool immortal;
        public bool showRanges;
        public int focusedEnemyId;
        public string enemyNotice;
        public bool invincible;
        public bool noCooldowns;
        public float playerHealth;
        public float playerMaxHealth;
        public int coins;
        public int mapRows;
        public int scenesPerAct;
        public int playerChangedCount;
        public ItemDto[] items;
        public StatDto[] stats;
        public EnemyPrefabDto[] enemyPrefabs;
        public EnemyDto[] enemies;
        public FieldDto[] focusedEnemyFields;
        public PlayerAssetDto[] playerAssets;
        public string[] layouts;
    }

    [Serializable]
    private class ItemDto
    {
        public string id;
        public string name;
        public string description;
        public string effects;
        public string[] families;
        public int price;
        public bool owned;
        public bool hasIcon;
    }

    [Serializable]
    private class StatDto
    {
        public string name;
        public string baseValue;
        public string nowValue;
        public bool changed;
    }

    [Serializable]
    private class EnemyPrefabDto
    {
        public string id;
        public string name;
    }

    [Serializable]
    private class EnemyDto
    {
        public int id;
        public string name;
        public bool isTestEnemy;
        public float hp;
        public float maxHp;
        public string state;
        public int hits;
        public float lastHit;
        public float totalDamage;
        public float dps;
        public string[] attacks;
    }

    [Serializable]
    private class FieldDto
    {
        public string section;
        public string name;
        public string label;
        public string kind;
        public string value;
        public bool changed;
    }

    [Serializable]
    private class PlayerAssetDto
    {
        public string name;
        public bool hasChanges;
        public FieldDto[] fields;
    }
}
#endif
