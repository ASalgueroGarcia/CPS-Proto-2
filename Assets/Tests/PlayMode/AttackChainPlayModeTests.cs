using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

/// <summary>
/// Regression tests for the player attack chain end-to-end in the live SetScene room:
/// player prefab (with the #114 animator guard), weapon equip, hitbox arming via
/// animation events, and damage on a dummy. Guards against the "attacks deal zero
/// damage" class of regressions (Nov 2025 build blocker).
///
/// Cases: light attack inside the front arc damages; light attack from behind does
/// NOT damage (directional control — proves this suite can fail); the heavy sphere
/// AOE damages a point-blank overlapping enemy (the answer to hugging enemies); the
/// push on a hit comes from the weapon's knockback, and a weapon with 0 leaves the enemy in place.
///
/// The hitbox arms at a VARIABLE delay (~0.9-1.5 s after input, measured): every case
/// polls HasActiveHitbox instead of waiting a fixed time.
/// </summary>
public class AttackChainPlayModeTests
{
    private const float ArmTimeout = 2.5f;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        LogAssert.ignoreFailingMessages = true; // navmesh sweep noise, not game behaviour

        var load = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/_Game/Scenes/SetScene.unity",
            new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
        while (!load.isDone) yield return null;
        yield return null;

        // quiet the room so nothing else fights the probe
        foreach (Enemy existing in Object.FindObjectsByType<Enemy>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            existing.gameObject.SetActive(false);
    }

    private Player SpawnPlayer()
    {
        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab");
        var playerGo = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
        var player = playerGo.GetComponent<Player>();
        Assert.IsNotNull(player, "player prefab has no Player component");
        Assert.IsNotNull(player.animator, "Player.animator must resolve (prefab stub or the Awake fallback)");
        return player;
    }

    private (GameObject go, Health health) SpawnDummy(Vector3 position)
    {
        var dummy = new GameObject("AttackChainDummy");
        dummy.layer = 6; // Enemy
        dummy.tag = "Enemy";
        var col = dummy.AddComponent<BoxCollider>();
        col.size = new Vector3(1f, 2f, 1f);
        var health = dummy.AddComponent<Health>();
        dummy.transform.position = position;
        return (dummy, health);
    }

    /// <summary>Wait until the hitbox arms (variable delay), then hold a few physics frames.</summary>
    private static IEnumerator WaitArmedThenPhysics(PlayerWeaponController weapon)
    {
        float start = Time.realtimeSinceStartup;
        bool armed = false;
        while (Time.realtimeSinceStartup - start < ArmTimeout)
        {
            yield return null;
            if (weapon.CurrentWeapon.HasActiveHitbox) { armed = true; break; }
        }
        Assert.IsTrue(armed, "the hitbox never armed (EnableHitbox animation event did not arrive)");
        yield return new WaitForSeconds(0.3f); // physics frames for the overlap
    }

    [UnityTest]
    public IEnumerator LightAttack_InArc_DamagesDummy()
    {
        Player player = SpawnPlayer();
        var (dummy, health) = SpawnDummy(player.transform.position + player.transform.forward * 2f);
        float before = health.currentHealth;

        player.transform.LookAt(new Vector3(dummy.transform.position.x, player.transform.position.y, dummy.transform.position.z));
        player.Weapon.OnAttackInput();
        player.SwitchState(Player.PlayerState.Attacking);
        yield return WaitArmedThenPhysics(player.Weapon);

        Assert.Less(health.currentHealth, before,
            "a light attack at 2u in the front arc must damage the dummy (regression: attacks dealt zero damage in builds)");
    }

    [UnityTest]
    public IEnumerator LightAttack_BehindPlayer_DoesNotDamage()
    {
        Player player = SpawnPlayer();
        Vector3 behind = player.transform.position - player.transform.forward * 2f;
        var (dummy, health) = SpawnDummy(behind);
        float before = health.currentHealth;

        // player faces +forward, dummy is behind: the front arc cannot reach it
        player.Weapon.OnAttackInput();
        player.SwitchState(Player.PlayerState.Attacking);
        yield return WaitArmedThenPhysics(player.Weapon);

        Assert.AreEqual(before, health.currentHealth,
            "a light attack must NOT damage an enemy behind the player (directional control for this suite)");
    }

    private static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

    private IEnumerator LightAttackOnDummyWithKnockback(float knockback, System.Action<float> movedBy)
    {
        Player player = SpawnPlayer();
        var scissors = (ScissorsWeapon)player.Weapon.CurrentWeapon;
        scissors.Data.knockBackForce = knockback; // the runtime copy, not the shared asset
        // No lunge: the player walking into the dummy would muddy what the weapon's push did.
        scissors.Data.lungeDistance = 0f;
        var (dummy, health) = SpawnDummy(player.transform.position + player.transform.forward * 1.2f);
        float before = health.currentHealth;
        Vector3 start = dummy.transform.position;

        player.Weapon.OnAttackInput();
        player.SwitchState(Player.PlayerState.Attacking);
        yield return WaitArmedThenPhysics(player.Weapon);

        Assert.Less(health.currentHealth, before, "the attack has to land for its push to be measured");
        movedBy(FlatDistance(start, dummy.transform.position));
    }

    [UnityTest]
    public IEnumerator LightAttack_WeaponKnockback_PushesDummyAway()
    {
        float moved = 0f;
        yield return LightAttackOnDummyWithKnockback(3f, m => moved = m);

        Assert.Greater(moved, 0.2f, "a weapon with knockback must push the enemy it hits");
    }

    [UnityTest]
    public IEnumerator LightAttack_ZeroWeaponKnockback_LeavesDummyInPlace()
    {
        float moved = -1f;
        yield return LightAttackOnDummyWithKnockback(0f, m => moved = m);

        Assert.Less(moved, 0.01f, "a weapon with 0 knockback must leave the enemy where it stood");
    }

    [UnityTest]
    public IEnumerator HeavyAttack_OverlappingDummy_Damages()
    {
        Player player = SpawnPlayer();
        // overlapping: the sphere AOE is the intended answer to hugging enemies
        var (dummy, health) = SpawnDummy(player.transform.position + player.transform.forward * 0.5f);
        float before = health.currentHealth;

        player.Weapon.OnHeavyAttackInput();
        player.SwitchState(Player.PlayerState.SpecialAttacking);
        yield return new WaitForSeconds(1.5f); // swing + ExecuteHeavyDamage event

        Assert.Less(health.currentHealth, before,
            "the heavy attack's sphere AOE must damage an overlapping enemy");
    }
}
