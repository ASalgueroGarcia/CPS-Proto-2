using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

public class AliceTests
{
    private AliceStateMachineConfig MakeConfig() => new AliceStateMachineConfig
    {
        maxHealth = 100f,
        stage2HealthRatio = 0.5f,
        initialAnimationDuration = 1.0f,
        stageTransitionDuration = 1.5f,
        scytheRange = 2.8f,
        scytheCooldown = 1.8f,
        scytheAnticipation = 0.45f,
        scytheSwingDuration = 0.25f,
        scytheRecovery = 0.4f,
        teaGunReach = 10f,
        teaGunDuration = 5f,
        teaGunTickInterval = 2f,
        teaGunRecharge = 5f,
        teaGunAnticipation = 0.5f,
        teaGunRecovery = 0.35f,
        slamTriggerRange = 11f,
        slamAnticipation = 1.0f,
        slamRecovery = 1.0f,
        slamCooldown = 4.5f,
        panicTeleportDamageThreshold = 15f,
        digDuration = 0.45f,
        emergeDuration = 0.45f,
        stage1SummonInterval = 12f,
        stage2SummonInterval = 8f,
        stage2SummonChance = 1f,
        summonWaitTickDuration = 0.4f,
        summonMaxWaits = 2,
        summonAnimDuration = 0.8f
    };

    private static AliceTickInput Input(
        float dt,
        float distance = 5f,
        float health = 100f,
        float maxHealth = 100f,
        bool hasLos = true,
        bool playerInSight = true,
        bool teleportArrived = false,
        float random01 = 0f)
    {
        return new AliceTickInput
        {
            deltaTime = dt,
            distanceToPlayer = distance,
            currentHealth = health,
            maxHealth = maxHealth,
            hasLineOfSight = hasLos,
            playerInSight = playerInSight,
            teleportArrived = teleportArrived,
            random01 = random01
        };
    }

    private AliceStateMachine AdvanceToStage1Seeking(AliceStateMachineConfig cfg)
    {
        var sm = new AliceStateMachine(cfg);
        sm.Tick(Input(0.1f, distance: 12f, playerInSight: true));
        Assert.AreEqual(AlicePhase.InitialAnimation, sm.Phase);

        sm.Tick(Input(1.05f, distance: 12f));
        Assert.AreEqual(AlicePhase.Summoning, sm.Phase);

        sm.Tick(Input(0.85f, distance: 12f));
        Assert.AreEqual(AlicePhase.Seeking, sm.Phase);
        return sm;
    }

    [Test]
    public void Stage1_FollowsAwake_InitialAnimation_Summoning_Seeking()
    {
        var cfg = MakeConfig();
        var sm = new AliceStateMachine(cfg);

        Assert.AreEqual(AliceStage.Stage1, sm.Stage);
        Assert.AreEqual(AlicePhase.Idle, sm.Phase);

        var e1 = sm.Tick(Input(0.1f, distance: 12f, playerInSight: false));
        Assert.AreEqual(AlicePhase.Idle, sm.Phase);
        Assert.AreEqual(AliceEventFlags.None, e1);

        var e2 = sm.Tick(Input(0.1f, distance: 12f, playerInSight: true));
        Assert.AreEqual(AlicePhase.InitialAnimation, sm.Phase);
        Assert.IsTrue((e2 & AliceEventFlags.EnteredInitialAnimation) != 0);

        var e3 = sm.Tick(Input(1.0f, distance: 12f));
        Assert.AreEqual(AlicePhase.Summoning, sm.Phase);
        Assert.IsTrue((e3 & AliceEventFlags.ExecutedSummon) != 0);

        sm.Tick(Input(0.8f, distance: 12f));
        Assert.AreEqual(AlicePhase.Seeking, sm.Phase);
    }

    [Test]
    public void Stage1_Seeking_ChoosesScytheClose_AndTeaGunWhenOutsideScytheRange()
    {
        var cfg = MakeConfig();

        var closeSm = AdvanceToStage1Seeking(cfg);
        var eClose = closeSm.Tick(Input(0.05f, distance: 2.2f, hasLos: true));
        Assert.AreEqual(AlicePhase.ScytheAttack, closeSm.Phase);
        Assert.AreEqual(AliceAttackSubPhase.Anticipation, closeSm.SubPhase);
        Assert.IsTrue((eClose & AliceEventFlags.StartedScytheAnticipation) != 0);

        var farSm = AdvanceToStage1Seeking(cfg);
        var eFar = farSm.Tick(Input(0.05f, distance: 7.0f, hasLos: true));
        Assert.AreEqual(AlicePhase.TeaGunAttack, farSm.Phase);
        Assert.AreEqual(AliceAttackSubPhase.Anticipation, farSm.SubPhase);
        Assert.IsTrue((eFar & AliceEventFlags.StartedTeaGunAnticipation) != 0);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void TeaGun_CloseTargetStartsFullScytheWarning(bool firing)
    {
        var cfg = MakeConfig();
        var sm = AdvanceToStage1Seeking(cfg);
        sm.Tick(Input(0.05f, distance: 7f));
        if (firing) sm.Tick(Input(cfg.teaGunAnticipation, distance: 7f));
        sm.Tick(Input(0.05f, distance: 2f, hasLos: false));
        Assert.AreEqual(AlicePhase.TeaGunAttack, sm.Phase);
        Assert.AreEqual(AliceEventFlags.StartedScytheAnticipation, sm.Tick(Input(0.05f, distance: 2f)));
        Assert.AreEqual(AliceAttackSubPhase.Anticipation, sm.SubPhase);
        Assert.AreEqual(AliceEventFlags.None, sm.Tick(Input(cfg.scytheAnticipation - 0.05f, distance: 2f)));
        Assert.AreEqual(AliceEventFlags.ExecutedScytheSwing, sm.Tick(Input(0.06f, distance: 2f)));
        sm.Tick(Input(cfg.scytheSwingDuration));
        sm.Tick(Input(cfg.scytheRecovery));
        sm.Tick(Input(0.05f, distance: 2f));
        Assert.AreEqual(AlicePhase.Seeking, sm.Phase, "Do not start a beam at melee range during scythe cooldown.");
        sm.Tick(Input(0.05f, distance: 7f));
        Assert.AreEqual(firing ? AlicePhase.Seeking : AlicePhase.TeaGunAttack, sm.Phase);
    }

    [Test]
    public void TeaGun_FiresFor5SecondsWith2SecondTicks_ThenRechargesFor5Seconds()
    {
        var cfg = MakeConfig();
        var sm = AdvanceToStage1Seeking(cfg);

        sm.Tick(Input(0.05f, distance: 6.5f));
        Assert.AreEqual(AlicePhase.TeaGunAttack, sm.Phase);

        var startBeam = sm.Tick(Input(0.55f, distance: 6.5f));
        Assert.AreEqual(AliceAttackSubPhase.Active, sm.SubPhase);
        Assert.IsTrue((startBeam & AliceEventFlags.StartedTeaGunBeam) != 0);
        Assert.IsTrue((startBeam & AliceEventFlags.TeaGunTickDamage) != 0);

        int tickCount = 1;
        for (int i = 0; i < 20; i++)
        {
            var e = sm.Tick(Input(0.25f, distance: 6.5f));
            if ((e & AliceEventFlags.TeaGunTickDamage) != 0)
                tickCount++;
        }

        // 5s beam with immediate tick at t=0, t=2, t=4 => 3 ticks total.
        Assert.AreEqual(3, tickCount);
        Assert.AreEqual(AlicePhase.TeaGunAttack, sm.Phase);
        Assert.AreEqual(AliceAttackSubPhase.Recovery, sm.SubPhase);

        sm.Tick(Input(0.4f, distance: 6.5f));
        Assert.AreEqual(AlicePhase.Seeking, sm.Phase);

        // Immediately trying again while Tea Gun is on 5s recharge must NOT start Tea Gun.
        sm.Tick(Input(0.1f, distance: 6.5f));
        Assert.AreEqual(AlicePhase.Seeking, sm.Phase);

        sm.Tick(Input(5.1f, distance: 6.5f));
        Assert.AreEqual(AlicePhase.TeaGunAttack, sm.Phase);
    }

    [Test]
    public void Scythe_RunsAnticipation_SwingOnce_Recovery_AndRespectsCooldown()
    {
        var cfg = MakeConfig();
        var sm = AdvanceToStage1Seeking(cfg);

        sm.Tick(Input(0.05f, distance: 2.0f));
        Assert.AreEqual(AlicePhase.ScytheAttack, sm.Phase);
        Assert.AreEqual(AliceAttackSubPhase.Anticipation, sm.SubPhase);

        var swingEvents = sm.Tick(Input(0.5f, distance: 2.0f));
        Assert.AreEqual(AliceAttackSubPhase.Active, sm.SubPhase);
        Assert.IsTrue((swingEvents & AliceEventFlags.ExecutedScytheSwing) != 0);

        var midSwing = sm.Tick(Input(0.1f, distance: 2.0f));
        Assert.IsFalse((midSwing & AliceEventFlags.ExecutedScytheSwing) != 0);

        sm.Tick(Input(0.2f, distance: 2.0f));
        Assert.AreEqual(AliceAttackSubPhase.Recovery, sm.SubPhase);

        sm.Tick(Input(0.45f, distance: 2.0f));
        Assert.AreEqual(AlicePhase.Seeking, sm.Phase);

        // On cooldown: should not enter ScytheAttack immediately (will pick TeaGun or Seeking; with LOS=false stays Seeking).
        sm.Tick(Input(0.2f, distance: 2.0f, hasLos: false));
        Assert.AreEqual(AlicePhase.Seeking, sm.Phase);
    }

    [Test]
    public void HealthThreshold_InterruptsStage1IntoStage2Transition_EvenBeforeZeroCheck()
    {
        var cfg = MakeConfig();
        var sm = AdvanceToStage1Seeking(cfg);

        // Health.png evaluates "Health <= 50% AND First Stage" BEFORE "Health <= 0".
        var events = sm.Tick(Input(0.05f, distance: 4f, health: 45f, maxHealth: 100f));
        Assert.AreEqual(AliceStage.Stage2, sm.Stage);
        Assert.AreEqual(AlicePhase.StageTransition, sm.Phase);
        Assert.IsTrue(sm.IsInvulnerable);
        Assert.IsTrue((events & AliceEventFlags.StartedStage2Transition) != 0);
        Assert.IsFalse((events & AliceEventFlags.Died) != 0);

        var completed = sm.Tick(Input(1.55f, distance: 4f, health: 45f, maxHealth: 100f));
        Assert.IsTrue((completed & AliceEventFlags.CompletedStage2Transition) != 0);
        Assert.AreEqual(AlicePhase.Summoning, sm.Phase);
        Assert.IsTrue((completed & AliceEventFlags.ExecutedSummon) != 0);

        sm.Tick(Input(0.85f, distance: 4f, health: 45f, maxHealth: 100f));
        Assert.AreEqual(AlicePhase.Seeking, sm.Phase);
        Assert.IsFalse(sm.IsInvulnerable);
    }

    [Test]
    public void Stage2_Seeking_PicksScytheClose_AndSlammingFurtherAway()
    {
        var cfg = MakeConfig();
        var sm = AdvanceToStage1Seeking(cfg);
        sm.Tick(Input(0.05f, health: 50f));
        sm.Tick(Input(1.55f, health: 50f));
        sm.Tick(Input(0.85f, health: 50f));
        Assert.AreEqual(AliceStage.Stage2, sm.Stage);
        Assert.AreEqual(AlicePhase.Seeking, sm.Phase);

        var eSlam = sm.Tick(Input(0.05f, distance: 7.5f, health: 50f));
        Assert.AreEqual(AlicePhase.SlammingAttack, sm.Phase);
        Assert.AreEqual(AliceAttackSubPhase.Anticipation, sm.SubPhase);
        Assert.IsTrue((eSlam & AliceEventFlags.StartedSlamCharge) != 0);
    }

    [Test]
    public void Stage2_Slamming_TriggersPanicTeleportAndForcedSummon_WhenDamagedInPunishWindow()
    {
        var cfg = MakeConfig();
        var sm = AdvanceToStage1Seeking(cfg);
        sm.Tick(Input(0.05f, health: 50f));
        sm.Tick(Input(1.55f, health: 50f));
        sm.Tick(Input(0.85f, health: 50f));

        sm.Tick(Input(0.05f, distance: 7.5f, health: 50f));
        Assert.AreEqual(AlicePhase.SlammingAttack, sm.Phase);

        var impact = sm.Tick(Input(1.05f, distance: 2.0f, health: 50f));
        Assert.IsTrue((impact & AliceEventFlags.ExecutedSlamImpact) != 0);
        Assert.AreEqual(AliceAttackSubPhase.Recovery, sm.SubPhase);

        // Player punishes Alice for 16 damage (>= 15 threshold) during Slam Recovery.
        sm.NotifyDamageTaken(16f);
        var digEvents = sm.Tick(Input(1.05f, distance: 2.0f, health: 34f));
        Assert.AreEqual(AlicePhase.Teleporting, sm.Phase);
        Assert.AreEqual(AliceAttackSubPhase.BurrowDigging, sm.SubPhase);
        Assert.IsTrue((digEvents & AliceEventFlags.StartedTeleportDig) != 0);

        var moveEvents = sm.Tick(Input(0.5f, distance: 2.0f, health: 34f));
        Assert.AreEqual(AliceAttackSubPhase.BurrowMoving, sm.SubPhase);
        Assert.IsTrue((moveEvents & AliceEventFlags.StartedTeleportMove) != 0);

        var emergeEvents = sm.Tick(Input(0.2f, distance: 9.0f, health: 34f, teleportArrived: true));
        Assert.AreEqual(AliceAttackSubPhase.BurrowEmerging, sm.SubPhase);
        Assert.IsTrue((emergeEvents & AliceEventFlags.StartedTeleportEmerge) != 0);

        // Appearing immediately triggers Summoning bypassing the summon timer!
        var forcedSummon = sm.Tick(Input(0.5f, distance: 9.0f, health: 34f));
        Assert.AreEqual(AlicePhase.Summoning, sm.Phase);
        Assert.IsTrue((forcedSummon & AliceEventFlags.ExecutedSummon) != 0);
    }

    [Test]
    public void Stage2_Slamming_ReturnsToSeeking_WhenDamageBelowPanicThreshold()
    {
        var cfg = MakeConfig();
        var sm = AdvanceToStage1Seeking(cfg);
        sm.Tick(Input(0.05f, health: 50f));
        sm.Tick(Input(1.55f, health: 50f));
        sm.Tick(Input(0.85f, health: 50f));

        sm.Tick(Input(0.05f, distance: 7.5f, health: 50f));
        sm.Tick(Input(1.05f, distance: 2.0f, health: 50f));
        sm.NotifyDamageTaken(10f);

        sm.Tick(Input(1.05f, distance: 2.0f, health: 40f));
        Assert.AreEqual(AlicePhase.Seeking, sm.Phase);
    }

    [Test]
    public void Summoning_WaitOverTwo_ReturnsToSeeking_WhenTimerNotReady()
    {
        var cfg = MakeConfig();
        var sm = AdvanceToStage1Seeking(cfg);

        sm.ForceEnterSummonCheckForTest();
        Assert.AreEqual(AlicePhase.Summoning, sm.Phase);
        Assert.AreEqual(AliceAttackSubPhase.WaitingForTimer, sm.SubPhase);

        sm.Tick(Input(0.45f));
        Assert.AreEqual(AlicePhase.Summoning, sm.Phase);

        sm.Tick(Input(0.45f));
        Assert.AreEqual(AlicePhase.Summoning, sm.Phase);

        // Third check makes wait > 2 -> returns to Seeking per behaviour tree diagram.
        sm.Tick(Input(0.45f));
        Assert.AreEqual(AlicePhase.Seeking, sm.Phase);
    }

    [Test]
    public void SummonSelection_RespectsBudgetMaxAlive_AndExcludesMiniBosses()
    {
        var pool = new List<AliceSummonSpec>
        {
            new AliceSummonSpec { id = "Card_Soldier", cost = 1, minStage = 1, isMiniBoss = false },
            new AliceSummonSpec { id = "Caterpillar", cost = 2, minStage = 1, isMiniBoss = true },
            new AliceSummonSpec { id = "Deck_Of_Cards", cost = 3, minStage = 1, isMiniBoss = true },
            new AliceSummonSpec { id = "Flower", cost = 2, minStage = 1, isMiniBoss = false },
            new AliceSummonSpec { id = "White_Rabbit", cost = 2, minStage = 1, isMiniBoss = false }
        };

        var rngCalls = 0;
        var chosen = AliceStateMachine.SelectSummons(
            pool,
            AliceStage.Stage1,
            budget: 3,
            aliveCount: 2,
            maxAlive: 4,
            nextIndex: count => (rngCalls++) % count);

        Assert.LessOrEqual(chosen.Count, 2);
        foreach (var spec in chosen)
        {
            Assert.IsFalse(spec.isMiniBoss);
            Assert.AreNotEqual("Caterpillar", spec.id);
            Assert.AreNotEqual("Deck_Of_Cards", spec.id);
        }

        int totalCost = 0;
        foreach (var spec in chosen) totalCost += spec.cost;
        Assert.LessOrEqual(totalCost, 3);
    }

    [Test]
    public void Stage2_HealthZero_EntersDead()
    {
        var cfg = MakeConfig();
        var sm = AdvanceToStage1Seeking(cfg);
        sm.Tick(Input(0.05f, health: 50f));
        sm.Tick(Input(1.55f, health: 50f));
        sm.Tick(Input(0.85f, health: 50f));

        var e = sm.Tick(Input(0.05f, health: 0f));
        Assert.AreEqual(AlicePhase.Dead, sm.Phase);
        Assert.IsTrue((e & AliceEventFlags.Died) != 0);
    }

    [Test]
    public void AliceSettingsAsset_MatchesPlaytestTuningAndExcludesMiniBosses()
    {
        var settings = AssetDatabase.LoadAssetAtPath<AliceSettings>("Assets/_Game/Data/Enemies/AliceSettings.asset");
        Assert.IsNotNull(settings, "AliceSettings.asset must exist.");
        Assert.AreEqual(150f, settings.maxHealth);
        Assert.AreEqual(0.5f, settings.stage2HealthRatio);
        Assert.AreEqual(5f, settings.bodySlamDamage);
        Assert.Less(settings.stoppingDistance, settings.bodySlamRadius, "stoppingDistance must be strictly inside bodySlamRadius so Body Slam connects while moving.");
        Assert.AreEqual(10f, settings.scytheDamage);
        Assert.AreEqual(180f, settings.scytheArcDegrees);
        Assert.AreEqual(5f, settings.teaGunDamage);
        Assert.AreEqual(2f, settings.teaGunTickInterval);
        Assert.AreEqual(10f, settings.teaGunReach);
        Assert.AreEqual(5f, settings.teaGunDuration);
        Assert.AreEqual(5f, settings.teaGunRecharge);
        Assert.AreEqual(20f, settings.slamDamage);
        Assert.AreEqual(3f, settings.slamAoERadius);
        Assert.AreEqual(1f, settings.slamAnticipation);
        Assert.AreEqual(8f, settings.slamChargeSpeed);
        Assert.AreEqual(10f, settings.teleportSearchRadius);
        Assert.AreEqual(8f, settings.teleportMoveSpeed);

        Assert.GreaterOrEqual(settings.summonPool.Count, 3);
        foreach (var entry in settings.summonPool)
        {
            Assert.IsFalse(entry.isMiniBoss);
            Assert.IsNotNull(entry.prefab, $"Summon entry {entry.id} must have a prefab assigned.");
            Assert.AreNotEqual("Caterpillar", entry.id);
            Assert.AreNotEqual("Deck_Of_Cards", entry.id);
        }
    }

    [Test]
    public void AlicePrefab_HasRequiredComponentsNoMissingScriptsAndBothVisualRoots()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Enemies/Alice.prefab");
        Assert.IsNotNull(prefab, "Alice.prefab must exist.");
        Assert.AreEqual("Enemy", prefab.tag);

        Assert.IsNotNull(prefab.GetComponent<Enemy>());
        Assert.IsNotNull(prefab.GetComponent<Health>());
        Assert.IsNotNull(prefab.GetComponent<NavMeshAgent>());
        Assert.IsNotNull(prefab.GetComponent<CapsuleCollider>());
        Assert.IsNotNull(prefab.GetComponent<AliceAttack>());
        Assert.IsNotNull(prefab.GetComponent<AliceVisualTelegraphs>());
        Assert.IsNotNull(prefab.GetComponent<EnemyUIAutoSetup>());
        Assert.IsNotNull(prefab.GetComponent<EnemyVisualFeedback>());

        Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(prefab));
        foreach (Transform child in prefab.GetComponentsInChildren<Transform>(true))
            Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject));

        Transform smallRoot = prefab.transform.Find("Visuals_Small");
        Transform bigRoot = prefab.transform.Find("Visuals_Big");
        Transform pastry = prefab.transform.Find("Prop_Pastry");
        Assert.IsNotNull(smallRoot);
        Assert.IsNotNull(bigRoot);
        Assert.IsNotNull(pastry);
        Assert.IsTrue(smallRoot.gameObject.activeSelf);
        Assert.IsFalse(bigRoot.gameObject.activeSelf);
    }
}
