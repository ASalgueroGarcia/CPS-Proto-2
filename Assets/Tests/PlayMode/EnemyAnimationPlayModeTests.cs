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

/// <summary>
/// Proves the enemy animations actually run, using the real prefabs:
/// - the procedural animations (card fold/dash, rabbit clock/chain, clock bomb AOE, flower burrow,
///   colour telegraphs) keep working while the Animator wiring lands on top of them;
/// - the wired Enemy_Heavy Animator plays its clips and the EnemyAnimatorDriver switches states
///   with the enemy behaviour, including inside the real SetScene room with screenshots.
/// Enemy animation is code-driven (scale/position/colour) plus the wired Animator, so these
/// asserts are the "is it animated" proof. Asserts are state and transform based, not colour based.
/// </summary>
public class EnemyAnimationPlayModeTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const string PrefabFolder = "Assets/_Game/Prefabs/Enemies/";
    private static readonly string ShotDir = Path.Combine(Path.GetTempPath(), "enem-anim-shots");

    private readonly List<GameObject> _created = new List<GameObject>();
    private readonly List<Object> _assets = new List<Object>();
    private NavMeshSurface _surface;
    private UnityEngine.SceneManagement.Scene _scene;

    [TearDown]
    public void TearDown()
    {
        if (_surface != null)
        {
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
        // Unload the test scene (async, fire and forget) so leftover bodies cannot leak into the
        // next test; all asserts are instance-based, so a straggler player is harmless anyway.
        if (_scene.IsValid() && _scene.isLoaded)
            UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(_scene);
        _scene = default;
    }

    [UnityTest]
    public IEnumerator CardSoldier_FoldsDuringWindup_DashesFolded_AndUnfoldsForRecovery()
    {
        LogAssert.ignoreFailingMessages = true; // bare scene logs agent warnings while the NavMesh bakes
        yield return NewScene("AnimCard", new Vector3(0f, 0f, 10f));

        GameObject enemyGo = SpawnEnemy("Card_Soldier.prefab", Vector3.zero);
        Enemy enemy = enemyGo.GetComponent<Enemy>();
        Transform cardVisual = (Transform)GetField(enemyGo.GetComponent<CardChargeAttack>(), "cardVisual");
        Assert.IsNotNull(cardVisual, "Card_Soldier prefab lost its cardVisual wiring");
        Vector3 defaultScale = cardVisual.localScale;
        Assert.Greater(defaultScale.y, 0.01f, "card visual has no scale to fold from");

        // Long approach so the restore window is wide; slow follow speed so the charge starts far.
        SetField(enemyGo.GetComponent<CardChargeAttack>(), "followDuration", 1.5f);
        enemy.Settings.speed = 2f;
        enemy.Settings.alertRange = 100f;
        enemy.Settings.alertDuration = 0.1f;
        enemy.Settings.windupDuration = 0.4f;
        enemy.Settings.attackCooldown = 0.3f;
        enemy.ApplySettings();

        yield return WaitUntilAttacking(enemy);
        // 1.5s approach + 0.2s into the 0.4s windup -> card should be roughly half folded.
        yield return new WaitForSeconds(1.7f);
        float windupY = cardVisual.localScale.y;
        Assert.Less(windupY, defaultScale.y * 0.95f, "card did not fold during the windup");
        Assert.Greater(windupY, defaultScale.y * 0.55f, "card fold went past fully folded too early");

        // 0.1s after the windup ends the card is dashing: folded to ~half and moving.
        yield return new WaitForSeconds(0.2f);
        float dashY = cardVisual.localScale.y;
        Assert.Less(dashY, defaultScale.y * 0.6f, "card was not folded while dashing");
        Assert.Greater(dashY, defaultScale.y * 0.4f, "card dash scale collapsed");
        Vector3 dashStart = enemyGo.transform.position;
        yield return new WaitForSeconds(0.1f);
        float dashTravel = Vector3.Distance(dashStart, enemyGo.transform.position);
        Assert.Greater(dashTravel, 0.3f, "card soldier did not travel while its dash animation played");

        // Charge range 6 at speed 8 ends ~0.75s in, then 0.3s cooldown, then 1.5s approach:
        // sampling here must land inside the unfolded window.
        yield return new WaitForSeconds(1.3f);
        Assert.That(cardVisual.localScale.y, Is.EqualTo(defaultScale.y).Within(defaultScale.y * 0.06f),
            "card did not unfold after the charge");
        Assert.That(cardVisual.localScale.x, Is.EqualTo(defaultScale.x).Within(defaultScale.x * 0.06f),
            "card width did not return after the dash pulse");
        Assert.AreEqual(Enemy.EnemyState.Attack, enemy.currentState, "card soldier should keep cycling attacks");
    }

    [UnityTest]
    public IEnumerator WhiteRabbit_ThrowsWaistClock_StretchesChain_AndRecallsItHome()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return NewScene("AnimClock", new Vector3(0f, 0f, 5f));

        GameObject enemyGo = SpawnEnemy("White_Rabbit.prefab", Vector3.zero);
        Enemy enemy = enemyGo.GetComponent<Enemy>();
        var attack = enemyGo.GetComponent<WhiteRabbitAttack>();
        Transform clockHead = (Transform)GetField(attack, "clockHead");
        Transform chain = (Transform)GetField(attack, "chain");
        Assert.IsNotNull(clockHead, "White_Rabbit prefab lost its clockHead wiring");
        Assert.IsNotNull(chain, "White_Rabbit prefab lost its chain wiring");
        Vector3 headHome = clockHead.localPosition;

        SetField(attack, "kiteDuration", 0.05f);
        SetField(attack, "clockBombChance", 0f); // force the waist clock throw
        enemy.Settings.attackRange = 100f;
        enemy.Settings.alertRange = 100f;
        enemy.Settings.alertDuration = 0.1f;
        enemy.Settings.windupDuration = 0.3f;
        enemy.Settings.attackCooldown = 0.5f;
        enemy.ApplySettings();

        yield return WaitUntilAttacking(enemy);
        // Poll for the throw instead of trusting absolute timing: the head must leave its rest pose.
        float displaced = 0f;
        for (float waited = 0f; displaced <= 0.3f && waited < 2f; waited += 0.05f)
        {
            yield return new WaitForSeconds(0.05f);
            displaced = Vector3.Distance(clockHead.position, enemyGo.transform.TransformPoint(headHome));
        }
        Assert.Greater(displaced, 0.3f, "waist clock never left its rest pose");
        // Give the throw a moment of flight, then it must be far out with the chain stretched.
        yield return new WaitForSeconds(0.25f);
        displaced = Vector3.Distance(clockHead.position, enemyGo.transform.TransformPoint(headHome));
        Assert.Greater(displaced, 1f, "waist clock stopped flying right after leaving the rest pose");
        Assert.IsTrue(chain.gameObject.activeInHierarchy, "chain was not shown while the clock flew");

        // Throw out 9m at 14m/s + back at 18m/s returns the head ~1.15s after the throw began,
        // then 0.5s cooldown before the next cycle: sampling here must catch the reset clock.
        yield return new WaitForSeconds(1.5f);
        Assert.That(clockHead.localPosition.x, Is.EqualTo(headHome.x).Within(0.05f), "clock head did not return home (x)");
        Assert.That(clockHead.localPosition.y, Is.EqualTo(headHome.y).Within(0.05f), "clock head did not return home (y)");
        Assert.That(clockHead.localPosition.z, Is.EqualTo(headHome.z).Within(0.05f), "clock head did not return home (z)");
        Assert.IsFalse(chain.gameObject.activeInHierarchy, "chain was not hidden after the clock returned");
    }

    [UnityTest]
    public IEnumerator ClockBomb_Flies_FillsItsAoeRing_AndDetonates()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return NewScene("AnimBomb", new Vector3(0f, 0f, 5f));

        GameObject enemyGo = SpawnEnemy("White_Rabbit.prefab", Vector3.zero);
        Enemy enemy = enemyGo.GetComponent<Enemy>();
        var attack = enemyGo.GetComponent<WhiteRabbitAttack>();

        SetField(attack, "kiteDuration", 0.05f);
        SetField(attack, "clockBombChance", 1f); // force the lobbed bomb
        SetField(attack, "bombFuseTime", 0.5f);
        enemy.Settings.attackRange = 100f;
        enemy.Settings.alertRange = 100f;
        enemy.Settings.alertDuration = 0.1f;
        enemy.Settings.windupDuration = 0.3f;
        enemy.Settings.attackCooldown = 0.5f;
        enemy.ApplySettings();

        yield return WaitUntilAttacking(enemy);

        // The bomb is spawned as its own GameObject; catch it, then stop the rabbit so the
        // attack cycle cannot throw a second bomb while this one ticks.
        ClockBomb bomb = null;
        for (float waited = 0f; bomb == null && waited < 3f; waited += 0.05f)
        {
            yield return new WaitForSeconds(0.05f);
            bomb = Object.FindFirstObjectByType<ClockBomb>();
        }
        Assert.IsNotNull(bomb, "clock bomb was never spawned");
        enemyGo.SetActive(false);

        // Flight 0.8s, then the fuse fills the ring for 0.5s before the blast.
        yield return new WaitForSeconds(1f);
        Assert.IsTrue(bomb != null, "clock bomb vanished before its fuse ended");
        Transform fill = (Transform)GetField(bomb, "fuseFill");
        Assert.IsNotNull(fill, "clock bomb has no fuse fill disc");
        float fillEarly = fill.localScale.x;
        Assert.Greater(fillEarly, 0.05f, "AOE ring did not start filling after landing");
        yield return new WaitForSeconds(0.15f);
        Assert.Greater(fill.localScale.x, fillEarly, "AOE ring fill did not grow while the fuse ticked");

        yield return new WaitForSeconds(0.6f);
        Assert.IsTrue(bomb == null, "clock bomb was not destroyed when its fuse ran out");
    }

    [UnityTest]
    public IEnumerator Flower_Sinks_TravelsUndergroundInvulnerable_AndResurfaces()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return NewScene("AnimFlower", new Vector3(0f, 0f, 4f));

        GameObject enemyGo = SpawnEnemy("Flower.prefab", Vector3.zero);
        Enemy enemy = enemyGo.GetComponent<Enemy>();
        var flower = enemyGo.GetComponent<FlowerAttack>();
        Transform visualRoot = (Transform)GetField(flower, "visualRoot");
        Assert.IsNotNull(visualRoot, "Flower prefab lost its visualRoot wiring");

        SetField(flower, "burrowDelay", 0.05f);
        SetField(flower, "undergroundTravelTime", 0.3f);
        enemy.Settings.attackRange = 100f;
        enemy.Settings.alertRange = 100f;
        enemy.Settings.alertDuration = 0.1f;
        enemy.Settings.windupDuration = 0.3f;
        enemy.Settings.attackCooldown = 0.3f;
        enemy.ApplySettings();

        yield return WaitUntilAttacking(enemy);

        // 0.05s sink + 0.1s underground: hidden, moving, crack shown, invulnerable.
        yield return new WaitForSeconds(0.15f);
        Vector3 burrowStart = enemyGo.transform.position;
        Assert.IsFalse(visualRoot.gameObject.activeInHierarchy, "flower visual stayed visible while underground");
        Assert.IsTrue(enemy.Health.IsInvulnerable, "flower was not invulnerable while underground");
        Transform crack = (Transform)GetField(flower, "crack");
        Assert.IsNotNull(crack, "no ground crack strip while the flower travels underground");
        yield return new WaitForSeconds(0.1f);
        Assert.Greater(Vector3.Distance(burrowStart, enemyGo.transform.position), 0.1f,
            "flower did not travel while underground");

        // Travel ends 0.35s in, then the 0.3s windup resurfaces it: visible, rising, crack gone.
        yield return new WaitForSeconds(0.25f);
        Assert.IsTrue(visualRoot.gameObject.activeInHierarchy, "flower visual did not come back for the windup");
        Assert.IsFalse(enemy.Health.IsInvulnerable, "flower stayed invulnerable after resurfacing");
        crack = (Transform)GetField(flower, "crack");
        Assert.IsTrue(crack == null, "ground crack strip was not cleaned up after the burrow");
        float resurfaceY = visualRoot.localPosition.y;
        Assert.Less(resurfaceY, -0.05f, "flower had already fully resurfaced mid-windup (sink animation skipped)");
        Assert.Greater(resurfaceY, -1.2f, "flower visual did not rise during the windup");

        // Execution plants it at the surface.
        yield return new WaitForSeconds(0.3f);
        Assert.That(visualRoot.localPosition.y, Is.EqualTo(0f).Within(0.05f),
            "flower did not stand at the surface when the attack executed");
    }

    [UnityTest]
    public IEnumerator VisualFeedback_TelegraphHitFlashAndClear_RoundTrip()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return NewScene("AnimFeedback", Vector3.zero);

        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "FeedbackCube";
        _created.Add(cube);
        var redMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = Color.red };
        _assets.Add(redMaterial);
        cube.GetComponent<Renderer>().sharedMaterial = redMaterial;
        var feedback = cube.AddComponent<EnemyVisualFeedback>();
        Assert.IsTrue(feedback.BaseColor.Equals(Color.red), "feedback did not read the renderer base colour");

        feedback.SetTelegraph(Color.yellow, 10f);
        yield return null;
        Assert.IsTrue(GetMpbColor(cube).Equals(Color.yellow), "telegraph colour did not reach the renderer");

        feedback.ClearTelegraph();
        yield return null;
        Assert.IsTrue(GetMpbColor(cube).Equals(Color.red), "clearing the telegraph did not restore the base colour");

        feedback.ShowHitFlash();
        yield return null;
        Color flashed = GetMpbColor(cube);
        Assert.IsFalse(flashed.Equals(Color.red), "hit flash did not brighten the renderer");
        yield return new WaitForSeconds(0.25f); // hitDuration defaults to 0.12s
        Assert.IsTrue(GetMpbColor(cube).Equals(Color.red), "hit flash did not expire");
    }

    [UnityTest]
    public IEnumerator EnemyHeavy_AnimatorPlaysTheWiredClips()
    {
        yield return NewScene("AnimHeavyWired", new Vector3(0f, 0f, 8f));

        GameObject enemyGo = SpawnEnemy("Enemy_Heavy.prefab", Vector3.zero);
        Enemy enemy = enemyGo.GetComponent<Enemy>();
        var driver = enemyGo.GetComponent<EnemyAnimatorDriver>();
        Assert.IsNotNull(driver, "Enemy did not add the EnemyAnimatorDriver");
        Assert.IsTrue(driver.IsDriving, "driver found no Animator with a controller on Enemy_Heavy");
        Assert.IsNotNull(driver.Animator, "driver did not bind an animator");

        // Exactly one animator on a live rig after the stray cleanup: duplicates are inactive.
        Animator[] animators = enemyGo.GetComponentsInChildren<Animator>(true);
        Assert.AreEqual(1, animators.Count(a => a.enabled && a.gameObject.activeInHierarchy),
            "expected exactly one enabled animator on a live Enemy_Heavy");

        // The wiring put clips behind the states, so time must advance now (it did not when empty).
        yield return new WaitForSeconds(0.3f);
        float firstSample = driver.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
        yield return new WaitForSeconds(0.3f);
        float secondSample = driver.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
        Assert.Greater(secondSample, firstSample, "animator state time is not advancing - nothing is playing");
    }

    [UnityTest]
    public IEnumerator EnemyHeavy_DriverSwitchesToDie_OnDeath()
    {
        yield return NewScene("AnimHeavyDie", new Vector3(0f, 0f, 8f));

        GameObject enemyGo = SpawnEnemy("Enemy_Heavy.prefab", Vector3.zero);
        var driver = enemyGo.GetComponent<EnemyAnimatorDriver>();
        Assert.IsTrue(driver.IsDriving, "driver found no Animator with a controller on Enemy_Heavy");
        yield return null;

        enemyGo.GetComponent<Health>().TakeDamage(9999f);
        Assert.IsTrue(driver.IsDriving == false, "driver did not latch onto death");
        yield return null;
        int dieHash = Animator.StringToHash("Die");
        Assert.AreEqual(dieHash, (int)GetField(driver, "currentHash"),
            "the animator was not told to play the Die clip on death");
    }

    /// <summary>The live-room proof: a real SetScene room, the real player, a spawned Enemy_Heavy
    /// walking up to attack, screenshots straight from the render pipeline.</summary>
    [UnityTest]
    public IEnumerator EnemyHeavy_WalksAndDiesInLiveRoom_WithShots()
    {
        System.IO.Directory.CreateDirectory(ShotDir);

        var load = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/_Game/Scenes/SetScene.unity",
            new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
        while (!load.isDone) yield return null;
        yield return null;

        // Quiet the room: no existing enemies fighting the player while the heavy performs.
        foreach (Enemy existing in Object.FindObjectsByType<Enemy>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            existing.gameObject.SetActive(false);

        Player player = Object.FindFirstObjectByType<Player>();
        Assert.IsNotNull(player, "SetScene has no player - cannot stage the live-room check");

        Vector3 spawn = player.transform.position + player.transform.forward * 5f;
        Assert.IsTrue(NavMesh.SamplePosition(spawn, out NavMeshHit hit, 3f, NavMesh.AllAreas),
            "no NavMesh point near the player to spawn the heavy on");
        GameObject enemyGo = SpawnEnemy("Enemy_Heavy.prefab", hit.position);
        Enemy enemy = enemyGo.GetComponent<Enemy>();
        var driver = enemyGo.GetComponent<EnemyAnimatorDriver>();
        Assert.IsTrue(driver.IsDriving, "heavy driver did not bind in the live room");

        // Skip the alert stand-off so the test catches the walk itself.
        enemy.Settings.alertDuration = 0.1f;
        enemy.ApplySettings();

        // The heavy is inside its alert range: alert, then the approach walks it toward the player.
        yield return WaitUntilAttacking(enemy);
        yield return new WaitForSeconds(0.4f); // cross-fade into the walk clip
        Assert.Greater(enemy.Agent.velocity.magnitude, 0.05f, "heavy is not moving toward the player");
        Shot("heavy-live-walk");

        enemy.Health.TakeDamage(9999f);
        yield return null;
        Assert.IsTrue(driver.IsDriving == false, "driver did not latch onto death in the live room");
        Shot("heavy-live-die");

        Assert.IsTrue(System.IO.File.Exists($"{ShotDir}/heavy-live-walk.png"), "walk screenshot was not written");
        Assert.IsTrue(System.IO.File.Exists($"{ShotDir}/heavy-live-die.png"), "die screenshot was not written");
    }

    [UnityTest]
    public IEnumerator WhiteRabbit_ModelPlaysTheWiredClips_AndBonesMove()
    {
        // The NavMesh collector sweeps every mesh in the scene (bunny, roofs, windows) and batch
        // mode logs unreadable ones intermittently; it is environment noise, not game behaviour.
        LogAssert.ignoreFailingMessages = true;
        yield return NewScene("AnimRabbitModel", new Vector3(0f, 0f, 5f));

        GameObject enemyGo = SpawnEnemy("White_Rabbit.prefab", Vector3.zero);
        var driver = enemyGo.GetComponent<EnemyAnimatorDriver>();
        Assert.IsTrue(driver.IsDriving, "rabbit driver found no animator to bind");
        Assert.AreEqual("AnimCtrl_WhiteRabbit", driver.Animator.runtimeAnimatorController.name,
            "the rabbit's model animator did not get the wired controller");

        // The player sits closer than idealDistance, so the rabbit kites away and Hop should play.
        // Rig-match proof: a clip from BUNNY_animations_01 on a BUNNY_animations_02 model only
        // counts if the bones actually move.
        yield return new WaitForSeconds(0.5f);
        Vector3 before = SumBoneLocalPositions(driver.Animator.transform);
        yield return new WaitForSeconds(0.5f);
        Vector3 after = SumBoneLocalPositions(driver.Animator.transform);
        Assert.Greater(Vector3.Distance(before, after), 0.0005f,
            "rabbit bones did not move - clip/rig mismatch or the Hop state never played");
    }

    [UnityTest]
    public IEnumerator DeckOfCards_ModelPlaysTheWiredClips()
    {
        // Same NavMesh collector noise as the rabbit model test.
        LogAssert.ignoreFailingMessages = true;
        yield return NewScene("AnimDeck", new Vector3(0f, 0f, 8f));

        GameObject enemyGo = SpawnEnemy("Deck_Of_Cards.prefab", Vector3.zero);
        var driver = enemyGo.GetComponent<EnemyAnimatorDriver>();
        Assert.IsTrue(driver.IsDriving, "deck driver found no animator to bind");
        Assert.AreEqual("AnimCtrl_CardDeck", driver.Animator.runtimeAnimatorController.name,
            "the deck's model animator did not get the wired controller");

        yield return new WaitForSeconds(0.3f);
        float firstSample = driver.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
        yield return new WaitForSeconds(0.3f);
        float secondSample = driver.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
        Assert.Greater(secondSample, firstSample, "deck Idle state time is not advancing");
    }

    // ---- helpers ------------------------------------------------------------------------------

    /// <summary>Active scene + camera + flat walkable ground with a baked NavMesh, so agents,
    /// charges and burrows all have somewhere real to move on.</summary>
    private IEnumerator NewScene(string sceneName, Vector3 playerPosition)
    {
        _scene = UnityEngine.SceneManagement.SceneManager.CreateScene(sceneName);
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(_scene);
        var cam = new GameObject("Main Camera", typeof(Camera));
        cam.tag = "MainCamera";
        cam.transform.position = new Vector3(0f, 6f, -10f);
        BuildGround();
        NewPlayer(playerPosition);
        yield return null;
    }

    /// <summary>Flat walkable ground with a baked NavMesh.</summary>
    private void BuildGround()
    {
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "TestGround";
        ground.transform.position = new Vector3(0f, -0.5f, 0f);
        ground.transform.localScale = new Vector3(60f, 1f, 60f);
        _created.Add(ground);

        Physics.SyncTransforms();
        _surface = ground.AddComponent<NavMeshSurface>();
        _surface.collectObjects = CollectObjects.All;
        _surface.BuildNavMesh();
        Assert.IsTrue(NavMesh.SamplePosition(Vector3.zero, out _, 2f, NavMesh.AllAreas),
            "NavMesh bake produced nothing walkable - the animation drivers cannot be exercised.");
    }

    /// <summary>A real Player (gravity off, input locked) so Enemy finds PlayerTransform/PlayerHealth.</summary>
    private void NewPlayer(Vector3 position)
    {
        var go = new GameObject("TestPlayer") { transform = { position = position } };
        go.SetActive(false);
        _created.Add(go);

        Health health = go.AddComponent<Health>();
        SetField(health, "checkFall", false);

        PlayerConfig config = ScriptableObject.CreateInstance<PlayerConfig>();
        _assets.Add(config);
        config.gravity = 0f;

        Player player = go.AddComponent<Player>();
        SetField(player, "config", config);
        player.controller = go.AddComponent<CharacterController>();
        player.InputLocked = true;

        go.SetActive(true);
    }

    private GameObject SpawnEnemy(string prefabName, Vector3 position)
    {
        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + prefabName);
        Assert.IsNotNull(prefab, $"{prefabName} could not be loaded - path changed?");
        GameObject enemyGo = Object.Instantiate(prefab, position, Quaternion.identity);
        _created.Add(enemyGo);
        return enemyGo;
    }

    private static IEnumerator WaitUntilAttacking(Enemy enemy)
    {
        for (float waited = 0f; enemy.currentState != Enemy.EnemyState.Attack && waited < 3f; waited += 0.05f)
            yield return new WaitForSeconds(0.05f);
        Assert.AreEqual(Enemy.EnemyState.Attack, enemy.currentState, "enemy never reached its attack state");
    }

    /// <summary>Sum of descendant local positions - cheap proof that an Animator is actually
    /// deforming a rig (a clip bound to a mismatched rig advances time but moves no bones).</summary>
    private static Vector3 SumBoneLocalPositions(Transform root)
    {
        Vector3 sum = Vector3.zero;
        foreach (Transform child in root.GetComponentsInChildren<Transform>())
            sum += child.localPosition;
        return sum;
    }

    private static Color GetMpbColor(GameObject target)
    {
        var mpb = new MaterialPropertyBlock();
        target.GetComponent<Renderer>().GetPropertyBlock(mpb);
        return mpb.GetColor(Shader.PropertyToID("_BaseColor"));
    }

    private static object GetField(object target, string field)
    {
        FieldInfo info = target.GetType().GetField(field, Any);
        Assert.IsNotNull(info, $"{target.GetType().Name} has no field '{field}' - this test needs updating.");
        return info.GetValue(target);
    }

    private static void SetField(object target, string field, object value)
    {
        FieldInfo info = target.GetType().GetField(field, Any);
        Assert.IsNotNull(info, $"{target.GetType().Name} has no field '{field}' - this test needs updating.");
        info.SetValue(target, value);
    }

    /// <summary>Render straight from the render pipeline, even in batch mode. Overlay canvases are
    /// switched to ScreenSpaceCamera so they land in the shot too.</summary>
    private static void Shot(string name)
    {
        Camera cam = Camera.main;
        GameObject temp = null;
        if (cam == null)
        {
            temp = new GameObject("ShotCam", typeof(Camera));
            cam = temp.GetComponent<Camera>();
        }

        var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && c.isActiveAndEnabled).ToList();
        foreach (var c in canvases)
        {
            c.renderMode = RenderMode.ScreenSpaceCamera;
            c.worldCamera = cam;
            c.planeDistance = cam.nearClipPlane + 0.5f;
        }

        Canvas.ForceUpdateCanvases();
        var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
        var request = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, request))
        {
            RenderPipeline.SubmitRenderRequest(cam, request);
        }
        else
        {
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
        }

        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(ShotDir, name + ".png"), tex.EncodeToPNG());

        foreach (var c in canvases) c.renderMode = RenderMode.ScreenSpaceOverlay;
        Object.Destroy(tex);
        rt.Release();
        if (temp != null) Object.Destroy(temp);
    }
}
