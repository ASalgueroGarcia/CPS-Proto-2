using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;

public class AlicePlayModeTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const string AlicePrefabPath = "Assets/_Game/Prefabs/Enemies/Alice.prefab";

    private readonly List<GameObject> _created = new List<GameObject>();
    private readonly List<Object> _assets = new List<Object>();
    private NavMeshSurface _surface;
    private UnityEngine.SceneManagement.Scene _scene;
    private Health _playerHealth;
    private Transform _playerTf;

    private class TestPit : MonoBehaviour, IPit
    {
        private Collider col;
        public Bounds WorldBounds => col != null ? col.bounds : new Bounds(transform.position, Vector3.one * 2f);
        private void Awake() => col = GetComponent<Collider>();
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        if (_surface != null)
        {
            // Summons reset their agents on disable and still need the arena NavMesh.
            foreach (var root in _scene.GetRootGameObjects())
                if (root.GetComponent<Enemy>() != null) root.SetActive(false);
            _surface.RemoveData();
            _surface = null;
        }
        foreach (GameObject go in _created)
        {
            if (go != null) Object.Destroy(go);
        }
        foreach (Object asset in _assets)
        {
            if (asset != null) Object.Destroy(asset);
        }
        _created.Clear();
        _assets.Clear();

        if (_scene.IsValid() && _scene.isLoaded)
            UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(_scene);
        _scene = default;
    }

    [UnityTest]
    public IEnumerator Stage1_IntroAndSummoning_WorksThroughRealEnemyAndRaisesIEnemySpawner()
    {
        yield return CreateArenaScene("AliceArena_Summon", new Vector3(0f, 0f, 9f));
        GameObject aliceGo = SpawnAlice(Vector3.zero);
        AliceAttack alice = aliceGo.GetComponent<AliceAttack>();
        ConfigureFastTestSettings(alice, out _);

        var spawned = new List<GameObject>();
        alice.OnEnemySpawned += go =>
        {
            if (go != null)
            {
                spawned.Add(go);
                _created.Add(go);
            }
        };

        // Wait until real Enemy.Update transitions through InitialAnimation -> Summoning -> Seeking.
        float elapsed = 0f;
        while (elapsed < 4f && spawned.Count == 0)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        Assert.GreaterOrEqual(spawned.Count, 1, "Alice must summon Act 1 minions via IEnemySpawner.OnEnemySpawned.");
        foreach (GameObject minion in spawned)
        {
            Assert.IsFalse(minion.name.ToLowerInvariant().Contains("caterpillar"));
            Assert.IsFalse(minion.name.ToLowerInvariant().Contains("deck"));
        }

        yield return new WaitForSeconds(0.25f);
        Shot("01_stage1_summon_seeking");
    }

    [UnityTest]
    public IEnumerator BodySlam_Deals5Damage_WhenMovingIntoPlayer()
    {
        yield return CreateArenaScene("AliceArena_BodySlam", new Vector3(0f, 0f, 0.9f));
        Health playerHealth = _playerHealth;
        Transform playerTf = _playerTf;
        GameObject aliceGo = SpawnAlice(new Vector3(0f, 0f, -2.5f));
        AliceAttack alice = aliceGo.GetComponent<AliceAttack>();
        AliceSettings cfg = ConfigureFastTestSettings(alice, out _);
        cfg.initialAnimationDuration = 0.05f;
        cfg.summonAnimDuration = 0.05f;
        cfg.stage1SummonInterval = 99f;
        cfg.scytheRange = 0.05f;
        cfg.teaGunReach = 0.05f;
        cfg.scytheDamage = 0f;
        cfg.teaGunDamage = 0f;
        cfg.bodySlamDamage = 5f;
        // Validate shipped AliceSettings defaults: stoppingDistance (0.9f) < bodySlamRadius (1.5f) so Body Slam connects while moving.
        alice.Configure(cfg);

        // Let real Enemy + NavMeshAgent walk Alice into contact with the player.
        float startHp = playerHealth.currentHealth;
        float waited = 0f;
        while (waited < 3f && Mathf.Approximately(playerHealth.currentHealth, startHp))
        {
            waited += Time.deltaTime;
            yield return null;
        }

        Assert.Less(playerHealth.currentHealth, startHp, "Body Slam should deal contact damage while moving.");
        Assert.AreEqual(startHp - 5f * EnemyDamageModifier.m, playerHealth.currentHealth, 0.05f);
    }

    [UnityTest]
    public IEnumerator TeaGun_ClosingDistanceHidesBeamAndShowsScytheBeforeDamage()
    {
        yield return CreateArenaScene("AliceArena_Closing", Vector3.forward * 7f);
        var boss = SpawnAlice(Vector3.zero);
        var alice = boss.GetComponent<AliceAttack>();
        var cfg = ConfigureFastTestSettings(alice, out _);
        cfg.summonBudgetStage1 = 0;
        alice.Configure(cfg);
        for (int i = 0; i < 50; i++)
        {
            alice.Step(_playerTf.position, 0.05f, _playerHealth);
            if (alice.StateMachine.Phase == AlicePhase.TeaGunAttack &&
                alice.StateMachine.SubPhase == AliceAttackSubPhase.Active) break;
        }
        var beam = boss.GetComponentsInChildren<LineRenderer>(true).Single(line => line.enabled);
        Assert.AreEqual(AlicePhase.TeaGunAttack, alice.StateMachine.Phase);
        _playerHealth.ClearTimedInvulnerability();
        float hp = _playerHealth.currentHealth;
        _playerTf.position = boss.transform.position + Vector3.forward * 2f;
        Physics.SyncTransforms();
        alice.Step(_playerTf.position, 0.016f, _playerHealth);
        Assert.AreEqual(AlicePhase.ScytheAttack, alice.StateMachine.Phase);
        Assert.AreEqual(AliceAttackSubPhase.Anticipation, alice.StateMachine.SubPhase);
        Assert.IsFalse(beam.enabled);
        Assert.IsTrue(boss.transform.Find("VFX_ScytheArc").gameObject.activeSelf);
        Assert.AreEqual(hp, _playerHealth.currentHealth);
    }

    [UnityTest]
    public IEnumerator TeaGun_HitsAtRange_AndIsOccludedByObstacle()
    {
        yield return CreateArenaScene("AliceArena_TeaGun", new Vector3(0f, 0f, 7f));
        Health playerHealth = _playerHealth;
        Transform playerTf = _playerTf;
        GameObject aliceGo = SpawnAlice(Vector3.zero);
        AliceAttack alice = aliceGo.GetComponent<AliceAttack>();
        AliceSettings cfg = ConfigureFastTestSettings(alice, out _);
        cfg.initialAnimationDuration = 0.05f;
        cfg.summonAnimDuration = 0.05f;
        cfg.stage1SummonInterval = 99f;
        cfg.teaGunAnticipation = 0.1f;
        cfg.teaGunTickInterval = 0.25f;
        cfg.teaGunDuration = 0.6f;
        cfg.teaGunRecharge = 0.1f;
        cfg.teaGunRecovery = 0.05f;
        cfg.teaGunDamage = 5f;
        alice.Configure(cfg);

        // Reach Seeking first.
        for (int i = 0; i < 20 && alice.StateMachine.Phase != AlicePhase.Seeking; i++)
            alice.Step(playerTf.position, 0.05f, playerHealth);

        float hpBeforeHit = playerHealth.currentHealth;
        for (int i = 0; i < 20 && alice.StateMachine.Phase != AlicePhase.TeaGunAttack; i++)
            alice.Step(playerTf.position, 0.05f, playerHealth);
        for (int i = 0; i < 20 && alice.StateMachine.SubPhase != AliceAttackSubPhase.Active; i++)
            alice.Step(playerTf.position, 0.05f, playerHealth);

        Shot("02_tea_gun_beam");
        Assert.AreEqual(hpBeforeHit - 5f * EnemyDamageModifier.m, playerHealth.currentHealth, 0.05f, "Unobstructed Tea Gun beam must damage player.");

        // Move thin cover into a live beam, closer to the player than the beam hit radius.
        GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _created.Add(screen);
        screen.transform.position = playerTf.position + Vector3.up - Vector3.forward * 0.4f;
        screen.transform.localScale = new Vector3(4f, 3f, 0.1f);
        Physics.SyncTransforms();
        playerHealth.ClearTimedInvulnerability();
        float hpInCover = playerHealth.currentHealth;
        for (int i = 0; i < 7; i++)
            alice.Step(playerTf.position, 0.05f, playerHealth);
        Assert.AreEqual(hpInCover, playerHealth.currentHealth, 0.05f, "Thin cover must stop an active beam.");
        screen.SetActive(false);

        // Finish beam + recovery cleanly, then place an opaque wall obstacle between Alice and Player.
        for (int i = 0; i < 40 && alice.StateMachine.Phase != AlicePhase.Seeking; i++)
            alice.Step(playerTf.position, 0.05f, playerHealth);

        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "ObstacleWall";
        wall.transform.position = new Vector3(0f, 1.2f, 3.5f);
        wall.transform.localScale = new Vector3(4f, 3f, 0.8f);
        wall.layer = LayerMask.NameToLayer("Obstacle");
        _created.Add(wall);
        Physics.SyncTransforms();

        // Seeking requires LOS to start TeaGunAttack; verify LOS blocks ranged initiation/hit cleanly.
        float hpBeforeBlocked = playerHealth.currentHealth;
        for (int i = 0; i < 25; i++)
            alice.Step(playerTf.position, 0.05f, playerHealth);

        Assert.AreEqual(hpBeforeBlocked, playerHealth.currentHealth, 0.05f, "Wall obstacle must block Tea Gun line of sight / damage.");
    }

    [UnityTest]
    public IEnumerator Scythe_DamagesInside180FrontArc_AndMissesBehind()
    {
        yield return CreateArenaScene("AliceArena_Scythe", new Vector3(0f, 0f, 1.8f));
        Health playerHealth = _playerHealth;
        Transform playerTf = _playerTf;
        GameObject aliceGo = SpawnAlice(Vector3.zero);
        aliceGo.transform.rotation = Quaternion.identity;
        AliceAttack alice = aliceGo.GetComponent<AliceAttack>();
        AliceSettings cfg = ConfigureFastTestSettings(alice, out _);
        cfg.initialAnimationDuration = 0.05f;
        cfg.summonAnimDuration = 0.05f;
        cfg.stage1SummonInterval = 99f;
        cfg.scytheAnticipation = 0.1f;
        cfg.scytheSwingDuration = 0.1f;
        cfg.scytheRecovery = 0.1f;
        cfg.scytheCooldown = 0.15f;
        cfg.scytheDamage = 10f;
        cfg.bodySlamDamage = 0f;
        alice.Configure(cfg);

        for (int i = 0; i < 20 && alice.StateMachine.Phase != AlicePhase.Seeking; i++)
            alice.Step(playerTf.position, 0.05f, playerHealth);

        float hpBeforeFront = playerHealth.currentHealth;
        for (int i = 0; i < 20; i++)
        {
            alice.Step(playerTf.position, 0.05f, playerHealth);
            if (i == 0) Shot("02_scythe_warning");
            if (playerHealth.currentHealth < hpBeforeFront) break;
        }
        Assert.AreEqual(hpBeforeFront - 10f * EnemyDamageModifier.m, playerHealth.currentHealth, 0.05f, "Scythe must hit player in front 180° arc.");

        // Finish swing + cooldown, aim forward, move player behind Alice, and step through anticipation->swing quickly before Alice turns 180°.
        for (int i = 0; i < 30 && alice.StateMachine.Phase != AlicePhase.Seeking; i++)
            alice.Step(playerTf.position, 0.05f, playerHealth);

        playerTf.position = new Vector3(0f, 0f, -1.8f);
        Physics.SyncTransforms();

        // Start scythe facing +Z toward a dummy point slightly ahead, then swing while player is behind Alice (-Z).
        cfg.rotationSpeedDegPerSec = 0.01f;
        aliceGo.transform.rotation = Quaternion.identity;
        Vector3 inFrontDummy = new Vector3(0f, 0f, 1.8f);
        for (int i = 0; i < 15 && alice.StateMachine.Phase != AlicePhase.ScytheAttack; i++)
            alice.Step(inFrontDummy, 0.05f, playerHealth);

        float hpBeforeBehind = playerHealth.currentHealth;
        for (int i = 0; i < 15; i++)
            alice.Step(playerTf.position, 0.05f, playerHealth);

        Assert.AreEqual(hpBeforeBehind, playerHealth.currentHealth, 0.05f, "Scythe 180° frontal arc must miss behind Alice.");
    }

    [UnityTest]
    public IEnumerator Slam_InterceptsCrossingTarget_WithoutExtendingRadius()
    {
        Vector3 start = new Vector3(-5f, 0f, 4f);
        yield return CreateArenaScene("AliceArena_Intercept", start);
        GameObject boss = SpawnAlice(Vector3.zero);
        boss.GetComponent<Enemy>().enabled = false; // Step the strategy once per simulated frame.
        AliceAttack alice = boss.GetComponent<AliceAttack>();
        var cfg = ConfigureFastTestSettings(alice, out _);
        cfg.summonBudgetStage2 = 0;
        alice.Configure(cfg);
        boss.GetComponent<Health>().TakeDamage(cfg.maxHealth * 0.6f);
        for (int i = 0; i < 30 && alice.StateMachine.Phase != AlicePhase.SlammingAttack; i++)
            alice.Step(start, 0.05f, _playerHealth);
        Assert.AreEqual(AlicePhase.SlammingAttack, alice.StateMachine.Phase);
        float hp = _playerHealth.currentHealth;
        for (int i = 1; i <= 20; i++)
        {
            Vector3 target = start + Vector3.right * (i * 0.5f);
            _playerTf.position = target;
            Physics.SyncTransforms();
            alice.Step(target, 0.05f, _playerHealth);
            if (i == 20) break; // Check impact before knockback is integrated.
            yield return null; // NavMeshAgent.Move updates the transform on the next frame.
        }
        Assert.AreEqual(AliceAttackSubPhase.Recovery, alice.StateMachine.SubPhase);
        Assert.LessOrEqual(Vector3.Distance(boss.transform.position, _playerTf.position), 3f);
        Assert.AreEqual(hp - 20f * EnemyDamageModifier.m, _playerHealth.currentHealth, 0.05f);
    }

    [UnityTest]
    public IEnumerator Stage1_SurvivesOverkillBurst_AndSwapsToStage2BigAlice()
    {
        yield return CreateArenaScene("AliceArena_Stage2Swap", new Vector3(0f, 0f, 8f));
        Transform playerTf = _playerTf;
        GameObject aliceGo = SpawnAlice(Vector3.zero);
        AliceAttack alice = aliceGo.GetComponent<AliceAttack>();
        AliceSettings cfg = ConfigureFastTestSettings(alice, out _);
        cfg.stageTransitionDuration = 0.25f;
        cfg.summonAnimDuration = 0.1f;
        alice.Configure(cfg);

        Health aliceHealth = aliceGo.GetComponent<Health>();
        bool diedInStage1 = false;
        aliceHealth.OnDeath.AddListener(() => diedInStage1 = true);

        int summonCount = 0;
        alice.OnEnemySpawned += go =>
        {
            summonCount++;
            if (go != null) _created.Add(go);
        };

        for (int i = 0; i < 25 && alice.StateMachine.Phase != AlicePhase.Seeking; i++)
        {
            alice.Step(playerTf.position, 0.05f);
            yield return null;
        }

        // Overkill burst from 100 -> 0 in Stage 1 must trigger Stage 2 instead of dying.
        aliceHealth.TakeDamage(aliceHealth.maxHealth * 1.5f);
        yield return null;

        Assert.IsFalse(diedInStage1, "Stage 1 lethal burst must trigger Stage 2 transition instead of dying.");
        Assert.AreEqual(AliceStage.Stage2, alice.StateMachine.Stage);
        Assert.AreEqual(AlicePhase.StageTransition, alice.StateMachine.Phase);
        Assert.Greater(aliceHealth.currentHealth, 0f);

        int summonsBeforeTransitionEnd = summonCount;
        for (int i = 0; i < 25 && alice.StateMachine.Phase == AlicePhase.StageTransition; i++)
        {
            alice.Step(playerTf.position, 0.05f);
            yield return null;
        }

        Transform smallRoot = aliceGo.transform.Find("Visuals_Small");
        Transform bigRoot = aliceGo.transform.Find("Visuals_Big");
        Assert.IsFalse(smallRoot.gameObject.activeSelf);
        Assert.IsTrue(bigRoot.gameObject.activeSelf);
        Assert.Greater(summonCount, summonsBeforeTransitionEnd, "Entering Stage 2 must trigger a summoning wave.");
        Shot("03_stage2_big_alice");
    }

    [UnityTest]
    public IEnumerator Stage2_Slam_AndPanicFloorboardBurrowTeleport_AvoidingPits()
    {
        yield return CreateArenaScene("AliceArena_SlamTeleport", new Vector3(0f, 0f, 6f));
        Health playerHealth = _playerHealth;
        Transform playerTf = _playerTf;

        // Place an IPit hazard behind -X to verify burrow selection avoids pits.
        GameObject pitGo = new GameObject("TestPitHazard");
        pitGo.transform.position = new Vector3(-6f, 0f, 0f);
        BoxCollider pitCol = pitGo.AddComponent<BoxCollider>();
        pitCol.isTrigger = true;
        pitCol.size = new Vector3(4f, 2f, 4f);
        pitGo.AddComponent<TestPit>();
        _created.Add(pitGo);
        Physics.SyncTransforms();

        GameObject aliceGo = SpawnAlice(Vector3.zero);
        AliceAttack alice = aliceGo.GetComponent<AliceAttack>();
        AliceSettings cfg = ConfigureFastTestSettings(alice, out _);
        cfg.stageTransitionDuration = 0.1f;
        cfg.initialAnimationDuration = 0.05f;
        cfg.summonAnimDuration = 0.05f;
        cfg.stage1SummonInterval = 99f;
        cfg.stage2SummonInterval = 99f;
        // Leave space for the post-burrow summon even when the opener rolls all 1-cost soldiers.
        cfg.summonBudgetStage2 = 2;
        cfg.slamAnticipation = 0.25f;
        cfg.slamRecovery = 0.4f;
        cfg.slamDamage = 20f;
        cfg.slamAoERadius = 3f;
        cfg.panicTeleportDamageThreshold = 15f;
        cfg.digDuration = 0.1f;
        cfg.emergeDuration = 0.1f;
        alice.Configure(cfg);

        Health aliceHealth = aliceGo.GetComponent<Health>();
        aliceHealth.TakeDamage(aliceHealth.maxHealth * 0.6f); // enters Stage 2
        for (int i = 0; i < 20 && alice.StateMachine.Phase != AlicePhase.Seeking; i++)
        {
            alice.Step(playerTf.position, 0.05f, playerHealth);
            yield return null;
        }

        // Start SlammingAttack.
        for (int i = 0; i < 15 && alice.StateMachine.Phase != AlicePhase.SlammingAttack; i++)
            alice.Step(playerTf.position, 0.05f, playerHealth);
        Assert.AreEqual(AlicePhase.SlammingAttack, alice.StateMachine.Phase);

        // Move player right under Alice at impact frame to verify 20 HP AoE hit.
        alice.Step(playerTf.position, 0.1f, playerHealth);
        Shot("04_slam_warning");
        playerTf.position = aliceGo.transform.position + Vector3.forward * 1.2f;
        float hpBeforeSlam = playerHealth.currentHealth;
        for (int i = 0; i < 15 && alice.StateMachine.SubPhase != AliceAttackSubPhase.Recovery; i++)
            alice.Step(playerTf.position, 0.05f, playerHealth);

        Assert.AreEqual(AliceAttackSubPhase.Recovery, alice.StateMachine.SubPhase);
        Assert.AreEqual(hpBeforeSlam - 20f * EnemyDamageModifier.m, playerHealth.currentHealth, 0.05f, "Slam must deal 20 damage in 3m AoE.");
        Shot("04_stage2_slam_impact");

        // Burst Alice during Slam Recovery (>= 15 HP) -> triggers Teleporting -> forced Summoning.
        aliceHealth.TakeDamage(20f);
        for (int i = 0; i < 15 && alice.StateMachine.Phase != AlicePhase.Teleporting; i++)
            alice.Step(playerTf.position, 0.05f, playerHealth);
        Assert.AreEqual(AlicePhase.Teleporting, alice.StateMachine.Phase);

        int summonCountAfterTeleport = 0;
        alice.OnEnemySpawned += go =>
        {
            summonCountAfterTeleport++;
            if (go != null) _created.Add(go);
        };

        float totalWait = 0f;
        float moveTime = 0f;
        bool captured = false;
        while (totalWait < 6.0f && alice.StateMachine.Phase == AlicePhase.Teleporting)
        {
            // Advance the burrow clock at the same rate as the live NavMeshAgent.
            float stepDt = Time.deltaTime;
            if (alice.StateMachine.SubPhase == AliceAttackSubPhase.BurrowMoving) moveTime += stepDt;
            alice.Step(playerTf.position, stepDt, playerHealth);
            if (!captured && moveTime > 0f)
            {
                Shot("05_burrow");
                captured = true;
            }
            totalWait += stepDt;
            yield return null;
        }

        Assert.Less(moveTime, cfg.maxBurrowTravelDuration - 0.05f, "Burrow must arrive via NavMeshAgent (stoppingDistance 0) instead of stalling until the travel timeout.");
        Assert.AreEqual(AlicePhase.Summoning, alice.StateMachine.Phase, "Appearing from floorboard burrow must force Summoning.");
        Assert.GreaterOrEqual(summonCountAfterTeleport, 1);
        Assert.IsFalse(pitCol.bounds.Contains(aliceGo.transform.position), "Teleport destination must avoid IPit hazards.");
    }

    [UnityTest]
    public IEnumerator Stage2_KillingAlice_FiresOnDeath()
    {
        yield return CreateArenaScene("AliceArena_Death", new Vector3(0f, 0f, 6f));
        Transform playerTf = _playerTf;
        GameObject aliceGo = SpawnAlice(Vector3.zero);
        AliceAttack alice = aliceGo.GetComponent<AliceAttack>();
        ConfigureFastTestSettings(alice, out _);

        Health aliceHealth = aliceGo.GetComponent<Health>();
        yield return null; // Health.Start fills the initial HP before combat.
        bool dead = false;
        aliceHealth.OnDeath.AddListener(() => dead = true);

        aliceHealth.TakeDamage(aliceHealth.maxHealth * 0.6f);
        for (int i = 0; i < 30 && alice.StateMachine.Phase == AlicePhase.StageTransition; i++)
        {
            alice.Step(playerTf.position, 0.1f);
            yield return null;
        }

        Shot("06_before_death");
        aliceHealth.TakeDamage(aliceHealth.maxHealth);
        yield return null;

        Assert.IsTrue(dead, "Killing Stage 2 Alice must fire Health.OnDeath.");
        Assert.AreEqual(AlicePhase.Dead, alice.StateMachine.Phase);
        Shot("06_death");
        yield return new WaitForSeconds(0.2f);
        Assert.IsTrue(aliceGo == null, "Dead Alice should despawn.");
        Shot("06_despawned");
    }

    [UnityTest]
    public IEnumerator BossRoom_SpawnsOneAlice_AndClearsOnceAfterLastSummon()
    {
        var previousSave = Services.Save;
        var previousRun = Services.Run;
        var save = new SaveService(new JsonFileStore(Path.GetFullPath("Logs/AliceRun-" + System.Guid.NewGuid())));
        save.SelectSlot(0);
        save.Data.scenesCleared[0] = ProgressRules.ScenesPerAct - 1;
        var run = new RunSession(save);
        Services.Install(save, Services.Settings, run);
        int clears = 0, completions = 0;
        void Clear() => clears++;
        void Complete() => completions++;
        WaveManager.OnEnemiesCleared += Clear;
        WaveManager.OnRoomCompleted += Complete;
        try
        {
            run.BeginRun(0);
            yield return SceneManager.LoadSceneAsync("_MapScene", LoadSceneMode.Additive);
            _scene = SceneManager.GetSceneByName("_MapScene");
            SceneManager.SetActiveScene(_scene);
            var map = Object.FindFirstObjectByType<MapBehaviour>();
            var final = Object.FindObjectsByType<Node>(FindObjectsSortMode.None)
                .Single(n => n.Type == NodeTypeEnum.FinalFight);
            typeof(MapBehaviour).GetMethod("Enter", Any).Invoke(map, new object[] { final });
            float deadline = Time.realtimeSinceStartup + 15f;
            while (!Object.FindFirstObjectByType<AliceAttack>() && Time.realtimeSinceStartup < deadline)
                yield return null;
            var manager = Object.FindFirstObjectByType<WaveManager>();
            Assert.IsNotNull(manager);
            Assert.AreEqual(RoomType.Boss, manager.currentRoomType);
            var bosses = manager.GetComponentsInChildren<AliceAttack>();
            Assert.AreEqual(1, bosses.Length);
            var boss = bosses.Single();
            var summons = new List<GameObject>();
            boss.OnEnemySpawned += summons.Add;
            var player = Object.FindFirstObjectByType<Player>();
            Assert.IsTrue(boss.GetComponent<NavMeshAgent>().Warp(player.transform.position + player.transform.forward * 6f));
            yield return new WaitForSeconds(2f);
            _camera = Camera.main;
            Shot("07_boss_room");
            yield return null;
            var health = boss.GetComponent<Health>();
            Assert.AreEqual(boss.Settings.maxHealth * EnemyHealthModifier.m, health.maxHealth, 0.01f);
            Assert.AreEqual(health.maxHealth, health.currentHealth, 0.01f);
            health.TakeDamage(health.maxHealth * 0.6f);
            yield return new WaitForSeconds(boss.Settings.stageTransitionDuration + 0.3f);
            Assert.IsNotEmpty(summons);
            health.TakeDamage(1000f);
            Assert.AreEqual(AlicePhase.Dead, boss.StateMachine.Phase);
            Assert.AreEqual(0, clears);
            // A burrowing Flower is temporarily invulnerable.
            deadline = Time.realtimeSinceStartup + 8f;
            while (clears == 0 && Time.realtimeSinceStartup < deadline)
            {
                foreach (var minion in summons)
                    if (minion != null) minion.GetComponent<Health>().TakeDamage(1000f);
                yield return null;
            }
            Assert.AreEqual(1, clears);
            Assert.AreEqual(1, completions);
            Assert.IsFalse(run.IsActive);
            Assert.AreEqual(ProgressRules.ScenesPerAct, save.Data.scenesCleared[0]);
        }
        finally
        {
            WaveManager.OnEnemiesCleared -= Clear;
            WaveManager.OnRoomCompleted -= Complete;
            Services.Install(previousSave, Services.Settings, previousRun);
            if (SceneManager.GetSceneByName("SetScene").isLoaded)
                SceneManager.UnloadSceneAsync("SetScene");
        }
    }

    private AliceSettings ConfigureFastTestSettings(AliceAttack alice, out AliceSettings clone)
    {
        clone = Object.Instantiate(alice.Settings);
        _assets.Add(clone);
        clone.initialAnimationDuration = 0.1f;
        clone.summonAnimDuration = 0.1f;
        clone.stageTransitionDuration = 0.25f;
        alice.Configure(clone);
        return clone;
    }

    private GameObject SpawnAlice(Vector3 pos)
    {
        GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(AlicePrefabPath);
        Assert.IsNotNull(prefab, "Alice.prefab missing.");
        GameObject go = Object.Instantiate(prefab, pos, Quaternion.identity);
        _created.Add(go);
        return go;
    }

    private IEnumerator CreateArenaScene(string name, Vector3 playerPos)
    {
        _scene = UnityEngine.SceneManagement.SceneManager.CreateScene(name);
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(_scene);

        var lightGo = new GameObject("Directional Light", typeof(Light));
        lightGo.GetComponent<Light>().type = LightType.Directional;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        _created.Add(lightGo);

        var cam = new GameObject("Main Camera", typeof(Camera));
        _camera = cam.GetComponent<Camera>();
        cam.tag = "MainCamera";
        cam.transform.position = new Vector3(0f, 8f, 11f);
        cam.transform.rotation = Quaternion.Euler(45f, 180f, 0f);
        _created.Add(cam);

        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "TestGround";
        ground.layer = LayerMask.NameToLayer("Ground");
        ground.tag = "Ground";
        ground.transform.position = new Vector3(0f, -0.5f, 0f);
        ground.transform.localScale = new Vector3(60f, 1f, 60f);
        _created.Add(ground);

        Physics.SyncTransforms();
        _surface = ground.AddComponent<NavMeshSurface>();
        _surface.collectObjects = CollectObjects.All;
        _surface.BuildNavMesh();

        var pGo = new GameObject("TestPlayer") { transform = { position = playerPos } };
        pGo.layer = LayerMask.NameToLayer("Player");
        pGo.SetActive(false);
        _created.Add(pGo);

        _playerHealth = pGo.AddComponent<Health>();
        SetField(_playerHealth, "checkFall", false);
        _playerHealth.SetMaxHealth(400f);
        _playerHealth.ResetHealth();

        PlayerConfig config = ScriptableObject.CreateInstance<PlayerConfig>();
        _assets.Add(config);
        config.gravity = 0f;

        Player player = pGo.AddComponent<Player>();
        SetField(player, "config", config);
        player.controller = pGo.AddComponent<CharacterController>();
        player.InputLocked = true;
        pGo.SetActive(true);
        _playerTf = pGo.transform;

        yield return null;
    }

    private static void SetField(object target, string field, object value)
    {
        FieldInfo info = target.GetType().GetField(field, Any);
        if (info != null) info.SetValue(target, value);
    }

    private Camera _camera;

    private void Shot(string name)
    {
        // Capture only on request. Launch with -batchmode -force-d3d11 -aliceShots.
        if (!System.Array.Exists(System.Environment.GetCommandLineArgs(), arg => arg == "-aliceShots")) return;
        Assert.AreNotEqual(GraphicsDeviceType.Null, SystemInfo.graphicsDeviceType, "Remove -nographics to capture Alice.");
        const string dir = "Logs/AliceShots";
        Directory.CreateDirectory(dir);
        var previous = RenderTexture.active;
        var target = _camera.targetTexture;
        var rt = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        try
        {
            _camera.targetTexture = rt;
            _camera.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
        }
        finally
        {
            _camera.targetTexture = target;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(tex);
        }
    }
}
