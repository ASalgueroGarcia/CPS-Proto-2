using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Editor utility that generates/updates <see cref="AliceSettings"/> and <c>Alice.prefab</c>
/// with real exported FBX rigs, URP materials, and Act 1 summon pool references.
/// </summary>
public static class AlicePrefabBuilder
{
    public const string SettingsPath = "Assets/_Game/Data/Enemies/AliceSettings.asset";
    public const string PrefabPath = "Assets/_Game/Prefabs/Enemies/Alice.prefab";

    private const string SmallFbxPath = "Assets/_Game/Art/Characters/Enemies/Alice/ALICE_Small_Rig_V1.fbx";
    private const string BigFbxPath = "Assets/_Game/Art/Characters/Enemies/Alice/ALICE_Big_Rig_V1.fbx";
    private const string PastryFbxPath = "Assets/_Game/Art/Characters/Enemies/Alice/ALICE_Pastry.fbx";

    private const string SmallMatPath = "Assets/_Game/Art/Characters/Enemies/Alice/Mat_Alice_Small.mat";
    private const string BigMatPath = "Assets/_Game/Art/Characters/Enemies/Alice/Mat_Alice_Big.mat";
    private const string PastryMatPath = "Assets/_Game/Art/Characters/Enemies/Alice/Mat_Alice_Pastry.mat";
    private const string LaunchSettingsPath = "Assets/_Game/Data/Enemies/EnemyLaunchSettings.asset";

    [MenuItem("Tools/Enemies/Build Alice Boss Assets")]
    public static void BuildAll()
    {
        Material smallMat = EnsureMaterial(SmallMatPath, new Color(0.91f, 0.87f, 0.85f, 1f), Color.black);
        Material bigMat = EnsureMaterial(BigMatPath, new Color(0.32f, 0.22f, 0.28f, 1f), new Color(0.18f, 0.02f, 0.05f, 1f));
        Material pastryMat = EnsureMaterial(PastryMatPath, new Color(0.92f, 0.58f, 0.68f, 1f), Color.black);

        AliceSettings settings = EnsureSettingsAsset();
        BuildPrefab(settings, smallMat, bigMat, pastryMat);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[AlicePrefabBuilder] Built {SettingsPath} and {PrefabPath}");
    }

    public static void BuildFromBatchmode()
    {
        BuildAll();
        EditorApplication.Exit(0);
    }

    private static AliceSettings EnsureSettingsAsset()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
        AliceSettings settings = AssetDatabase.LoadAssetAtPath<AliceSettings>(SettingsPath);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<AliceSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
        }

        var pool = new List<AliceSummonEntry>();
        AddPoolEntry(pool, "Card_Soldier", "Assets/_Game/Prefabs/Enemies/Card_Soldier.prefab", cost: 1, minStage: 1);
        AddPoolEntry(pool, "Flower", "Assets/_Game/Prefabs/Enemies/Flower.prefab", cost: 2, minStage: 1);
        AddPoolEntry(pool, "White_Rabbit", "Assets/_Game/Prefabs/Enemies/White_Rabbit.prefab", cost: 2, minStage: 1);

        settings.summonPool = pool;
        EditorUtility.SetDirty(settings);
        return settings;
    }

    private static void AddPoolEntry(List<AliceSummonEntry> pool, string id, string prefabPath, int cost, int minStage)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            Debug.LogWarning($"[AlicePrefabBuilder] Missing summon prefab at {prefabPath}");
            return;
        }

        pool.Add(new AliceSummonEntry
        {
            id = id,
            prefab = prefab,
            cost = cost,
            minStage = minStage,
            isMiniBoss = false
        });
    }

    private static Material EnsureMaterial(string assetPath, Color baseColor, Color emission)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }

        mat.SetColor("_BaseColor", baseColor);
        mat.SetColor("_Color", baseColor);
        if (emission != Color.black && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void BuildPrefab(AliceSettings settings, Material smallMat, Material bigMat, Material pastryMat)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));

        GameObject root = new GameObject("Alice");
        try
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer < 0) enemyLayer = 6;
            root.layer = enemyLayer;
            root.tag = "Enemy";

            Health health = root.AddComponent<Health>();
            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
            AliceVisualTelegraphs telegraphs = root.AddComponent<AliceVisualTelegraphs>();
            AliceAttack aliceAttack = root.AddComponent<AliceAttack>();
            Enemy enemy = root.AddComponent<Enemy>();
            root.AddComponent<EnemyUIAutoSetup>();
            EnemyVisualFeedback feedback = root.AddComponent<EnemyVisualFeedback>();

            agent.radius = 0.65f;
            agent.height = 2.4f;
            agent.speed = settings.stage1MoveSpeed;
            agent.acceleration = 60f;
            agent.angularSpeed = settings.rotationSpeedDegPerSec;
            agent.stoppingDistance = settings.stoppingDistance;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;

            capsule.isTrigger = true;
            capsule.radius = 0.65f;
            capsule.height = 2.4f;
            capsule.center = new Vector3(0f, 1.2f, 0f);

            GameObject smallVisual = InstantiateSubAsset(SmallFbxPath, "Visuals_Small", root.transform, smallMat, 0.85f);
            GameObject bigVisual = InstantiateSubAsset(BigFbxPath, "Visuals_Big", root.transform, bigMat, 0.95f);
            if (bigVisual != null) bigVisual.SetActive(false);

            GameObject pastry = InstantiateSubAsset(PastryFbxPath, "Prop_Pastry", root.transform, pastryMat, 0.25f);
            if (pastry != null)
            {
                pastry.transform.localPosition = new Vector3(0.45f, 1.15f, 0.45f);
                pastry.SetActive(false);
            }

            GameObject muzzle = new GameObject("MuzzleAnchor");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 1.15f, 0.68f);

            telegraphs.ConfigureRoots(
                smallVisual != null ? smallVisual.transform : null,
                bigVisual != null ? bigVisual.transform : null,
                pastry != null ? pastry.transform : null,
                muzzle.transform);

            Renderer primaryRenderer = smallVisual != null ? smallVisual.GetComponentInChildren<Renderer>(true) : null;

            SerializedObject healthSo = new SerializedObject(health);
            healthSo.FindProperty("_maxHealth").floatValue = settings.maxHealth;
            healthSo.FindProperty("_currentHealth").floatValue = settings.maxHealth;
            healthSo.FindProperty("useInternalKnockback").boolValue = false;
            healthSo.FindProperty("targetRenderer").objectReferenceValue = primaryRenderer;
            healthSo.FindProperty("checkFall").boolValue = true;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject feedbackSo = new SerializedObject(feedback);
            feedbackSo.FindProperty("targetRenderer").objectReferenceValue = primaryRenderer;
            feedbackSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject attackSo = new SerializedObject(aliceAttack);
            attackSo.FindProperty("settings").objectReferenceValue = settings;
            attackSo.FindProperty("visualTelegraphs").objectReferenceValue = telegraphs;
            attackSo.FindProperty("navAgent").objectReferenceValue = agent;
            attackSo.ApplyModifiedPropertiesWithoutUndo();

            EnemyLaunchSettings launchSettings = AssetDatabase.LoadAssetAtPath<EnemyLaunchSettings>(LaunchSettingsPath);
            SerializedObject enemySo = new SerializedObject(enemy);
            SerializedProperty enemySettingsProp = enemySo.FindProperty("settings");
            if (enemySettingsProp != null)
            {
                enemySettingsProp.FindPropertyRelative("maxHealth").floatValue = settings.maxHealth;
                enemySettingsProp.FindPropertyRelative("damage").floatValue = settings.scytheDamage;
                enemySettingsProp.FindPropertyRelative("speed").floatValue = settings.stage1MoveSpeed;
                enemySettingsProp.FindPropertyRelative("alertRange").floatValue = settings.detectionRange;
                enemySettingsProp.FindPropertyRelative("alertDuration").floatValue = 0.1f;
                enemySettingsProp.FindPropertyRelative("awarenessIsPermanent").boolValue = true;
                enemySettingsProp.FindPropertyRelative("roamRadius").floatValue = 0f;
                enemySettingsProp.FindPropertyRelative("idleDuration").floatValue = 0.1f;
                enemySettingsProp.FindPropertyRelative("attackRange").floatValue = settings.teaGunReach;
                enemySettingsProp.FindPropertyRelative("windupDuration").floatValue = 0.05f;
                enemySettingsProp.FindPropertyRelative("attackCooldown").floatValue = 0.05f;
            }
            enemySo.FindProperty("attackStrategyComponent").objectReferenceValue = aliceAttack;
            if (launchSettings != null)
                enemySo.FindProperty("launchSettings").objectReferenceValue = launchSettings;
            // A boss is never killed outright by being knocked into a pit.
            enemySo.FindProperty("immuneToPitFalls").boolValue = true;
            enemySo.ApplyModifiedPropertiesWithoutUndo();

            SetLayerRecursively(root, enemyLayer);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static GameObject InstantiateSubAsset(string fbxPath, string name, Transform parent, Material mat, float scale)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        GameObject instance = asset != null
            ? (GameObject)PrefabUtility.InstantiatePrefab(asset, parent)
            : GameObject.CreatePrimitive(PrimitiveType.Capsule);

        instance.name = name;
        instance.transform.SetParent(parent, false);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one * scale;

        foreach (Collider col in instance.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(col);

        foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
            r.sharedMaterial = mat;

        return instance;
    }

    private static void SetLayerRecursively(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform child in go.transform)
            SetLayerRecursively(child.gameObject, layer);
    }
}
