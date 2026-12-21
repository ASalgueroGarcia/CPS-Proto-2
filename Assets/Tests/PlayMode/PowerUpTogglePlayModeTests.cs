using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Taking an item away (the Tools/Debug/Items window): the effects stack, so removing one item
/// resets every stat and re-applies the others. The other items must keep their effect, and
/// the removed one must leave no trace.
/// </summary>
public class PowerUpTogglePlayModeTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private readonly List<Object> _created = new List<Object>();
    private PlayerStatsManager _stats;
    private Player _player;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        // Tests that load real scenes leave a persistent PlayerStatsManager (and maybe a player)
        // behind: the singletons would keep that one and FindFirstObjectByType would bind it.
        foreach (PlayerStatsManager old in Object.FindObjectsByType<PlayerStatsManager>(FindObjectsSortMode.None))
            Object.Destroy(old.gameObject);
        foreach (PowerUpNotificator old in Object.FindObjectsByType<PowerUpNotificator>(FindObjectsSortMode.None))
            Object.Destroy(old.gameObject);
        foreach (Player old in Object.FindObjectsByType<Player>(FindObjectsSortMode.None))
            Object.Destroy(old.gameObject);
        yield return null; // Destroy lands at the end of the frame
        _player = NewPlayer();

        var manager = new GameObject("TestStats");
        _created.Add(manager);
        manager.AddComponent<PowerUpNotificator>();
        _stats = manager.AddComponent<PlayerStatsManager>();

        // The effects of a room. Built inactive so their type is set before they register.
        var room = new GameObject("TestRoomEffects");
        room.SetActive(false);
        _created.Add(room);
        AddEffect<PowerUpNormalSpeedConcrete>(room, PowerUpData.PowerUpType.NormalSpeed);
        AddEffect<PowerUpNormalSpeedPercentageConcrete>(room, PowerUpData.PowerUpType.NormalSpeedPercentage);
        AddEffect<PowerUpTrapInmulnerabilityConcrete>(room, PowerUpData.PowerUpType.TrapProtection);
        AddEffect<PowerUpEnemyDamageConcrete>(room, PowerUpData.PowerUpType.EnemyDamage);
        AddEffect<PowerUpHealthConcrete>(room, PowerUpData.PowerUpType.Health);
        room.SetActive(true);

        yield return null; // Start(): the stats manager captures the player, the effects register
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in _created)
        {
            if (o != null) Object.Destroy(o);
        }
        _created.Clear();
        EnemyDamageModifier.Reset();
    }

    [UnityTest]
    public IEnumerator TakingAnItemAway_PutsItsStatBack()
    {
        yield return null;
        float baseSpeed = _player.speed;
        PowerUpData fast = NewItem("Fast", PowerUpData.PowerUpType.NormalSpeed, 2f);

        _stats.ApplyPowerUpEffect(fast);
        Assert.AreEqual(baseSpeed + 2f, _player.speed, 0.001f, "the item applies");

        Assert.IsTrue(_stats.RemovePowerUp(fast));
        Assert.AreEqual(baseSpeed, _player.speed, 0.001f, "the speed goes back to base");
        Assert.IsFalse(_stats.HasPowerUp(fast));
        Assert.AreEqual(0, _stats.InventoryItemsCount);
    }

    [UnityTest]
    public IEnumerator TakingAnItemAway_KeepsTheOthers_AppliedOnce()
    {
        yield return null;
        float baseSpeed = _player.speed;
        PowerUpData fast = NewItem("Fast", PowerUpData.PowerUpType.NormalSpeed, 2f);
        PowerUpData faster = NewItem("Faster", PowerUpData.PowerUpType.NormalSpeedPercentage, 0.5f);
        PowerUpData trap = NewItem("Trap", PowerUpData.PowerUpType.TrapProtection, 1f);
        PowerUpData weakEnemies = NewItem("Weak enemies", PowerUpData.PowerUpType.EnemyDamage, 0.5f);

        _stats.ApplyPowerUpEffect(fast);
        _stats.ApplyPowerUpEffect(faster);
        _stats.ApplyPowerUpEffect(trap);
        _stats.ApplyPowerUpEffect(weakEnemies);
        Assert.AreEqual((baseSpeed + 2f) * 1.5f, _player.speed, 0.001f);

        _stats.RemovePowerUp(fast);

        Assert.AreEqual(baseSpeed * 1.5f, _player.speed, 0.001f, "the % item stays, on the base speed");
        Assert.IsTrue(_stats.TrapImmunity, "the trap item stays");
        Assert.AreEqual(0.5f, EnemyDamageModifier.m, 0.001f, "re-applied once, not stacked again");

        _stats.RemovePowerUp(trap);
        Assert.IsFalse(_stats.TrapImmunity, "the trap item is gone");
    }

    [UnityTest]
    public IEnumerator TakingAnItemAway_DoesNotHealAgain()
    {
        Health health = _player.GetComponent<Health>();
        yield return null; // Health.Start() fills the HP
        PowerUpData heal = NewItem("Heal", PowerUpData.PowerUpType.Health, 30f);
        PowerUpData fast = NewItem("Fast", PowerUpData.PowerUpType.NormalSpeed, 2f);
        _stats.ApplyPowerUpEffect(heal);
        _stats.ApplyPowerUpEffect(fast);

        health.TakeDamage(50f);
        float hurt = health.currentHealth;
        _stats.RemovePowerUp(fast);

        Assert.AreEqual(hurt, health.currentHealth, 0.001f, "the heal item stays owned but does not heal again");
    }

    /// <summary>
    /// The shop keeps its offers between visits: an item switched on in the debug window can
    /// still be bought from an offer drawn before, so the inventory holds it twice.
    /// </summary>
    [UnityTest]
    public IEnumerator TakingAnItemAway_RemovesEveryCopy()
    {
        yield return null;
        float baseSpeed = _player.speed;
        PowerUpData fast = NewItem("Fast", PowerUpData.PowerUpType.NormalSpeed, 2f);

        _stats.ApplyPowerUpEffect(fast); // switched on in the window
        _stats.ApplyPowerUpEffect(fast); // then bought from a cached shop offer
        Assert.AreEqual(baseSpeed + 4f, _player.speed, 0.001f);

        Assert.IsTrue(_stats.RemovePowerUp(fast));
        Assert.IsFalse(_stats.HasPowerUp(fast), "no copy is left in the inventory");
        Assert.AreEqual(0, _stats.InventoryItemsCount);
        Assert.AreEqual(baseSpeed, _player.speed, 0.001f, "no copy is left applied");
    }

    [UnityTest]
    public IEnumerator AnItemNotOwned_CannotBeTakenAway()
    {
        yield return null;
        Assert.IsFalse(_stats.RemovePowerUp(NewItem("Never bought", PowerUpData.PowerUpType.NormalSpeed, 2f)));
    }

    // ---- helpers ------------------------------------------------------------------------------

    private Player NewPlayer()
    {
        var go = new GameObject("TestPlayer");
        go.SetActive(false);
        _created.Add(go);

        Health health = go.AddComponent<Health>();
        SetField(health, "checkFall", false);

        PlayerConfig config = ScriptableObject.CreateInstance<PlayerConfig>();
        _created.Add(config);
        config.gravity = 0f;

        Player player = go.AddComponent<Player>();
        SetField(player, "config", config);
        player.controller = go.AddComponent<CharacterController>();
        player.InputLocked = true;

        go.SetActive(true);
        return player;
    }

    private static void AddEffect<T>(GameObject room, PowerUpData.PowerUpType type) where T : PowerUpConcreteBase
    {
        SetField(room.AddComponent<T>(), "type", type);
    }

    private PowerUpData NewItem(string name, PowerUpData.PowerUpType type, float value)
    {
        PowerUpData item = ScriptableObject.CreateInstance<PowerUpData>();
        _created.Add(item);
        item.powerUpName = name;
        item.effects = new[] { new PowerUpData.PowerUpEffect { type = type, value = value } };
        return item;
    }

    // Walks up the class chain: "type" is private to PowerUpConcreteBase.
    private static void SetField(object target, string field, object value)
    {
        for (System.Type t = target.GetType(); t != null; t = t.BaseType)
        {
            FieldInfo info = t.GetField(field, Any | BindingFlags.DeclaredOnly);
            if (info == null) continue;
            info.SetValue(target, value);
            return;
        }
        Assert.Fail($"{target.GetType().Name} has no field '{field}' - this test needs updating.");
    }
}
