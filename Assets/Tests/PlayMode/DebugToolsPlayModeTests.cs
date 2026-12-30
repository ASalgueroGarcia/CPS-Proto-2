using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

/// <summary>
/// The debug windows' tools (Tools/Debug) in the real game: from the map scene into the empty test
/// room, with the real enemy prefabs and the real player assets.
/// </summary>
public class DebugToolsPlayModeTests
{
    private const string MapScene = "Assets/_Game/Scenes/_MapScene.unity";
    private const float Reach = 3f;

    private readonly Dictionary<ScriptableObject, string> _assetsBefore = new Dictionary<ScriptableObject, string>();
    private Player _player;

    private static IEnumerable<string> EnemyNames => EnemiesWindow.Prefabs().Select(prefab => prefab.name);

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        LogAssert.ignoreFailingMessages = true; // navmesh and audio noise of a real room, not what is tested
        foreach (ScriptableObject asset in PlayerTuning.Assets) _assetsBefore[asset] = EditorJsonUtility.ToJson(asset);

        AsyncOperation load = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
            MapScene, new LoadSceneParameters(LoadSceneMode.Single));
        while (!load.isDone) yield return null;
        yield return null;
        if (PlayerStatsManager.Instance != null) PlayerStatsManager.Instance.ResetAllThePlayerStats();

        yield return Enter(RoomChoice.Empty);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        PlayerCheats.Invincible = false;
        PlayerCheats.NoWaits = false;
        foreach (KeyValuePair<ScriptableObject, string> asset in _assetsBefore)
        {
            EditorJsonUtility.FromJsonOverwrite(asset.Value, asset.Key);
            EditorUtility.ClearDirty(asset.Key);
        }
        PlayerTuningSync.Remember();

        Time.timeScale = 1f;
        if (PlayerStatsManager.Instance != null) PlayerStatsManager.Instance.ResetAllThePlayerStats();
        if (SceneController.Instance != null) SceneController.Instance.UnloadLevel();
        yield return null;
    }

    // ---- rooms ------------------------------------------------------------------------------

    [UnityTest]
    public IEnumerator TheEmptyRoom_HasAPlayer_NoEnemies_AndLetsThemLeave()
    {
        yield return new WaitForSeconds(1.5f);
        Assert.IsEmpty(Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None));
        Assert.IsNull(Object.FindFirstObjectByType<WaveManager>());
        Assert.IsFalse(_player.InputLocked, "the player can move once the door closes");
    }

    [UnityTest]
    public IEnumerator EveryRoom_OpensWithAPlayer([ValueSource(nameof(Rooms))] RoomChoice choice)
    {
        yield return Enter(choice);
        yield return new WaitForSeconds(0.5f);
        Assert.IsTrue(_player != null && _player.gameObject.scene.name == "SetScene");
    }

    private static RoomChoice[] Rooms => (RoomChoice[])System.Enum.GetValues(typeof(RoomChoice));

    [UnityTest]
    public IEnumerator ApplyingALayout_ReloadsTheRoom_WithThatLayout()
    {
        GameObject picked = SceneController.Instance.Layouts.Last();
        Assert.IsNotNull(picked);

        Player previous = _player;
        RoomJumper.ApplyLayout(0, 0, picked);
        yield return WaitUntil(() =>
        {
            Player found = Object.FindFirstObjectByType<Player>();
            return found != null && found != previous;
        }, 10f);
        _player = Object.FindFirstObjectByType<Player>();
        Assert.IsNotNull(_player);
        yield return WaitUntil(() => !_player.InputLocked, 5f);

        Assert.IsNull(Object.FindFirstObjectByType<WaveManager>(), "keeps the Empty test room mode");
        Assert.IsTrue(
            Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t => t.name.StartsWith(picked.name)),
            $"spawned layout {picked.name}");
    }

    [UnityTest]
    public IEnumerator KillingTheWave_LeavesTheTestEnemies()
    {
        EnemyDebugControl test = Spawn("Card_Soldier", 5f);
        GameObject wave = Object.Instantiate(Prefab("Card_Soldier"), test.transform.position + Vector3.right * 3f, Quaternion.identity);
        SceneManager.MoveGameObjectToScene(wave, _player.gameObject.scene);
        yield return null;

        Assert.AreEqual(1, RoomJumper.KillWave());
        yield return new WaitForSeconds(0.3f);
        Assert.IsTrue(wave == null, "the room's enemy is gone");
        Assert.IsTrue(test != null, "the test one is still there");
    }

    // ---- enemies ----------------------------------------------------------------------------

    [UnityTest]
    public IEnumerator AStatue_NeitherMovesNorAttacks([ValueSource(nameof(EnemyNames))] string enemy)
    {
        PlayerCheats.Invincible = false;
        EnemyDebugControl control = Spawn(enemy, Reach);
        control.Mode = EnemyDebugMode.Statue;
        yield return null;
        yield return null;
        Vector3 start = control.transform.position;
        float hp = _player.playerHealth.currentHealth;

        yield return new WaitForSeconds(3f);

        Assert.Less(Flat(control.transform.position - start), 0.05f, "it does not move");
        Assert.IsFalse(control.IsAttacking);
        Assert.AreEqual(hp, _player.playerHealth.currentHealth, 0.01f, "it does not hurt the player");
    }

    [UnityTest]
    public IEnumerator EveryAttack_StartsOnDemand_AndTheStatueFreezesAgain([ValueSource(nameof(EnemyNames))] string enemy)
    {
        PlayerCheats.Invincible = true;
        int attacks = Prefab(enemy).GetComponents<MonoBehaviour>().OfType<IEnemyAttackList>().Single().AttackNames.Length;
        Assert.Greater(attacks, 0);

        for (int i = 0; i < attacks; i++)
        {
            EnemyDebugControl control = Spawn(enemy, Reach);
            control.Mode = EnemyDebugMode.Statue;
            string attack = control.AttackNames[i];
            // Its own Start finds the player.
            yield return new WaitForSeconds(0.2f);
            Vector3 anchor = control.transform.position;

            Assert.IsTrue(control.StartAttack(i), $"{attack} is accepted");
            yield return WaitUntil(() => control.IsAttacking, 1.5f);
            Assert.IsTrue(control.IsAttacking, $"{attack} starts");

            yield return WaitUntil(() => !control.Enemy.enabled, 15f);
            Assert.IsFalse(control.Enemy.enabled, $"the statue is still again after {attack}");
            Assert.Less(Flat(control.transform.position - anchor), 0.3f, $"back on its spot after {attack}");

            EnemyDebugGroup.Current.Clear();
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator AnAnchoredEnemy_KeepsItsSpot_BetweenAttacks([ValueSource(nameof(EnemyNames))] string enemy)
    {
        PlayerCheats.Invincible = true;
        EnemyDebugControl control = Spawn(enemy, 6f);
        control.Mode = EnemyDebugMode.Anchored;
        Vector3 anchor = control.transform.position;

        int looks = 0;
        for (float end = Time.time + 6f; Time.time < end;)
        {
            // WaitForFixedUpdate resumes after LateUpdate and before the next Update, so the
            // check sees the anchor held at the end of the frame, not mid-frame movement.
            yield return new WaitForFixedUpdate();
            if (control.IsAttacking) continue;
            looks++;
            Assert.Less(Flat(control.transform.position - anchor), 0.6f, "it only leaves its spot to attack");
        }
        Assert.Greater(looks, 0);
    }

    [UnityTest]
    public IEnumerator AnImmortalEnemy_SurvivesMoreThanItsHealth_AndTheHitCounts([ValueSource(nameof(EnemyNames))] string enemy)
    {
        EnemyDebugControl control = Spawn(enemy, Reach);
        control.Mode = EnemyDebugMode.Statue;
        control.Immortal = true;
        yield return new WaitForSeconds(0.2f);

        Health health = control.Enemy.Health;
        float hit = health.maxHealth * 3f;
        health.TakeDamage(hit);
        yield return new WaitForSeconds(0.5f);

        Assert.IsTrue(control != null, "it is still alive");
        Assert.AreEqual(health.maxHealth, health.currentHealth, 0.01f, "with all its HP back");
        Assert.AreEqual(hit, control.Meter.LastHit, 0.01f);

        Assert.IsTrue(control.StartAttack(0), "it still attacks: it did not go into its death");
        yield return WaitUntil(() => control.IsAttacking, 1.5f);
        Assert.IsTrue(control.IsAttacking);
    }

    [UnityTest]
    public IEnumerator CloningAnEnemyWithDebugControl_DoesNotThrow_AndTracksDamage()
    {
        // FlowerAttack.SpawnPollinatedFlower clones a live enemy that already carries EnemyDebugControl.
        EnemyDebugControl source = Spawn("Flower", 6f);
        source.Mode = EnemyDebugMode.Statue;
        yield return null;

        var exceptions = new List<string>();
        void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Exception) exceptions.Add(condition);
        }

        Application.logMessageReceived += OnLog;
        GameObject cloneObj;
        try
        {
            cloneObj = Object.Instantiate(
                source.gameObject,
                source.transform.position + Vector3.right * 2f,
                Quaternion.identity,
                source.transform.parent);
            yield return null;
        }
        finally
        {
            Application.logMessageReceived -= OnLog;
        }

        CollectionAssert.IsEmpty(exceptions, "cloning a live enemy with EnemyDebugControl throws no exceptions");
        EnemyDebugControl clone = cloneObj.GetComponent<EnemyDebugControl>();
        Assert.IsNotNull(clone);
        clone.Enemy.Health.TakeDamage(5f);
        Assert.AreEqual(5f, clone.Meter.LastHit, 0.01f, "the clone still records damage");
    }

    [UnityTest]
    public IEnumerator ATestEnemy_DropsNothing()
    {
        Enemy.SetEnemyCoinDropChance(1f);
        try
        {
            EnemyDebugControl control = Spawn("Card_Soldier", 6f);
            Assert.IsFalse(control.Enemy.DropsLoot);
            yield return null;

            HashSet<string> before = RootNames();
            control.Enemy.Health.Kill();
            yield return new WaitForSeconds(0.4f);

            Assert.IsTrue(control == null, "a killed test enemy is gone");
            CollectionAssert.IsEmpty(RootNames().Except(before).Where(name => name.Contains("Coin")));
        }
        finally
        {
            Enemy.ResetEnemyCoinLoot();
        }
    }

    [UnityTest]
    public IEnumerator EditingAnEnemy_CopiesOnlyWhatChanged()
    {
        EnemyDebugControl edited = Spawn("Card_Soldier", 5f);
        yield return null;
        Enemy prefab = edited.SourcePrefab.GetComponent<Enemy>();
        Assert.AreEqual(0, EnemyPrefabSaver.CountChanges(edited.Enemy, prefab), "a new one is like its prefab");

        edited.Enemy.Settings.speed += 3f;
        edited.Enemy.Settings.maxHealth *= 2f;
        Assert.AreEqual(2, EnemyPrefabSaver.CountChanges(edited.Enemy, prefab));

        EnemyDebugControl copy = Spawn("Card_Soldier", 7f);
        Assert.AreEqual(2, EnemyPrefabSaver.CopyChanges(edited.Enemy, copy.Enemy));
        copy.Enemy.Retune();
        Assert.AreEqual(edited.Enemy.Settings.speed, copy.Enemy.Settings.speed);
        Assert.AreEqual(edited.Enemy.Settings.maxHealth * EnemyHealthModifier.m, copy.Enemy.Health.maxHealth, 0.01f);
        Assert.AreEqual(copy.Enemy.Health.maxHealth, copy.Enemy.Health.currentHealth, 0.01f, "full HP stays full");
    }

    // ---- player -----------------------------------------------------------------------------

    [UnityTest]
    public IEnumerator EditingTheAssets_ReachesTheRunningPlayer()
    {
        yield return null;
        PlayerConfig config = PlayerTuning.Assets.OfType<PlayerConfig>().Single();
        PlayerData data = PlayerTuning.Assets.OfType<PlayerData>().Single();
        ScissorsWeaponData scissors = PlayerTuning.Assets.OfType<ScissorsWeaponData>().Single();
        ScissorsWeapon weapon = PlayerTuning.WeaponOf(_player);
        PlayerTuningSync.Remember();
        float maxHp = _player.playerHealth.maxHealth;

        config.speed += 5f;
        config.acceleration += 7f;
        data.maxHealth += 50f;
        scissors.weaponBaseDamage += 4f;
        scissors.specialRange += 1f;
        Assert.AreEqual(5, PlayerTuningSync.ApplyChanges(), "only what changed is applied");

        Assert.AreEqual(config.speed, _player.speed, 0.001f);
        Assert.AreEqual(config.acceleration, _player.acceleration, 0.001f);
        Assert.AreEqual(maxHp + 50f, _player.playerHealth.maxHealth, 0.001f);
        Assert.AreEqual(scissors.weaponBaseDamage, _player.WeaponBaseDamage, 0.001f);
        Assert.AreEqual(scissors.specialRange, weapon.Data.specialRange, 0.001f);
        Assert.AreEqual(0, PlayerTuningSync.ApplyChanges(), "and only once");
    }

    [UnityTest]
    public IEnumerator EditingTheSpeed_KeepsThePercentageOfTheItems()
    {
        yield return null;
        PlayerConfig config = PlayerTuning.Assets.OfType<PlayerConfig>().Single();
        PlayerTuningSync.Remember();
        PlayerStatsManager.Instance.MoreSpeedPercentage(0.5f);

        config.speed = 10f;
        PlayerTuningSync.ApplyChanges();
        Assert.AreEqual(15f, _player.speed, 0.001f);
    }

    [UnityTest]
    public IEnumerator EditingTheSpeed_KeepsFlatAndPercentageItems()
    {
        yield return null;
        PlayerConfig config = PlayerTuning.Assets.OfType<PlayerConfig>().Single();
        PlayerTuningSync.Remember();
        float baseSpeed = PlayerStatsManager.Instance.GetBaseStat(PlayerBaseStat.Speed);
        PlayerStatsManager.Instance.MoreSpeed(2f);
        PlayerStatsManager.Instance.MoreSpeedPercentage(0.5f);

        config.speed = baseSpeed + 5f;
        PlayerTuningSync.ApplyChanges();
        Assert.AreEqual((baseSpeed + 7f) * 1.5f, _player.speed, 0.001f, "flat bonus stays flat and the percentage scales with the base");
    }

    [UnityTest]
    public IEnumerator EditingOnTheMap_ReachesTheNextRoomsPlayer()
    {
        yield return null;
        PlayerConfig config = PlayerTuning.Assets.OfType<PlayerConfig>().Single();
        PlayerData data = PlayerTuning.Assets.OfType<PlayerData>().Single();
        PlayerTuningSync.Remember();
        float maxHp = _player.playerHealth.maxHealth;

        RoomJumper.BackToMap();
        yield return WaitUntil(() => PlayerTuning.CurrentPlayer == null, 3f);
        config.speed = 21f;
        data.maxHealth += 30f;
        PlayerTuningSync.ApplyChanges();

        yield return Enter(RoomChoice.Empty);
        yield return null;
        Assert.AreEqual(21f, _player.speed, 0.001f);
        Assert.AreEqual(maxHp + 30f, _player.playerHealth.maxHealth, 0.001f);
    }

    [UnityTest]
    public IEnumerator LoweringTheMaxHealth_NeverLeavesThePlayerAtZero()
    {
        yield return null;
        _player.playerHealth.currentHealth = 5f;
        PlayerStatsManager.Instance.ShiftMaxHealth(-100000f);
        Assert.AreEqual(1f, _player.playerHealth.maxHealth);
        Assert.AreEqual(1f, _player.playerHealth.currentHealth);
    }

    [UnityTest]
    public IEnumerator AnInvinciblePlayer_IgnoresHits_UntilTurnedOff()
    {
        yield return null;
        Health health = _player.playerHealth;
        float full = health.currentHealth;
        PlayerCheats.Invincible = true;
        health.TakeDamage(10f);
        Assert.AreEqual(full, health.currentHealth, 0.001f);

        PlayerCheats.Invincible = false;
        health.TakeDamage(10f);
        Assert.AreEqual(full - 10f, health.currentHealth, 0.001f);
    }

    // ---- helpers ----------------------------------------------------------------------------

    private IEnumerator Enter(RoomChoice choice)
    {
        Player old = _player;
        Player.IsPaused = false;
        RoomJumper.Jump(choice, 0, 0);
        yield return WaitUntil(() =>
        {
            Player found = Object.FindFirstObjectByType<Player>();
            return found != null && found != old;
        }, 10f);
        _player = Object.FindFirstObjectByType<Player>();
        Assert.IsNotNull(_player, $"{choice} has a player");
        yield return WaitUntil(() => !_player.InputLocked, 5f);
    }

    private static GameObject Prefab(string name) => EnemiesWindow.Prefabs().Single(prefab => prefab.name == name);

    private EnemyDebugControl Spawn(string enemy, float distance)
    {
        Vector3 forward = _player.transform.forward;
        EnemyDebugControl control = EnemyDebugGroup.Spawn(
            Prefab(enemy), _player.transform.position + forward * distance, Quaternion.LookRotation(-forward), _player.gameObject.scene);
        Assert.IsNotNull(control, $"{enemy} fits in front of the player");
        return control;
    }

    private static IEnumerator WaitUntil(System.Func<bool> condition, float seconds)
    {
        for (float end = Time.time + seconds; !condition() && Time.time < end;) yield return null;
    }

    private static HashSet<string> RootNames() => new HashSet<string>(
        Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Select(t => t.name + t.GetInstanceID()));

    private static float Flat(Vector3 offset) => new Vector2(offset.x, offset.z).magnitude;
}
