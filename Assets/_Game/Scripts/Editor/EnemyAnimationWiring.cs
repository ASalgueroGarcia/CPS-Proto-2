using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Wires every enemy Animator controller from the clips Unity already imports out of the enemy
/// FBX files (the controllers ship empty). Idempotent: re-running rebuilds the states.
///
/// - Locomotion clips (idle/walk/run/hop) get loopTime enabled on the importer.
/// - Every imported clip becomes a state on the Base Layer; the idle-ish clip is the default.
/// - State names equal the clip names, which is what EnemyAnimatorDriver matches against.
/// - Enemy prefabs whose model carries its own embedded Animator (the FBX auto-controller) get
///   that child animator disabled, so the single root Animator is the only writer.
/// </summary>
public static class EnemyAnimationWiring
{
    private const string EnemyArt = "Assets/_Game/Art/Characters/Enemies";

    private class Spec
    {
        public readonly string Controller;
        public readonly string[] Fbx;
        public readonly string[] LoopClips;
        public readonly string DefaultState;

        public Spec(string controller, string defaultState, string[] loopClips, params string[] fbx)
        {
            Controller = controller;
            DefaultState = defaultState;
            LoopClips = loopClips;
            Fbx = fbx;
        }
    }

    private static readonly Spec[] Specs =
    {
        new Spec($"{EnemyArt}/Caterpìllar/AnimCtrl_Caterpìllar.controller", "Walk",
            new[] { "Walk" }, $"{EnemyArt}/Caterpìllar/CATERPILLAR_Anims_V1.fbx"),
        new Spec($"{EnemyArt}/Card_Soldier/AnimCtrl_CardSoldier.controller", "CARD idle",
            new[] { "CARD idle", "CARD walk", "CARD run" }, $"{EnemyArt}/Card_Soldier/CARD_SOLDIER_Anims_V1.fbx"),
        new Spec($"{EnemyArt}/White_Rabbit/AnimCtrl_WhiteRabbit.controller", "Hop",
            new[] { "Hop" },
            $"{EnemyArt}/White_Rabbit/BUNNY_animations_01_V1.fbx",
            $"{EnemyArt}/White_Rabbit/BUNNY_animations_02_V1.fbx"),
        new Spec($"{EnemyArt}/Flower/AnimCtrl_Flower.controller", "idle",
            new[] { "idle" }, $"{EnemyArt}/Flower/FLOWER_FINAL_V3.fbx"),
        new Spec($"{EnemyArt}/Card_Deck/AnimCtrl_CardDeck.controller", "Idle",
            new[] { "Idle" }, $"{EnemyArt}/Card_Deck/CARD_DECK_Anims_V1.fbx"),
    };

    [MenuItem("Tools/Enemies/Wire Animation Controllers")]
    public static void WireAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Leave Play Mode before wiring enemy animation controllers.");
            return;
        }

        foreach (Spec spec in Specs)
        {
            foreach (string fbx in spec.Fbx)
                EnableLoopTime(fbx, spec.LoopClips);
            WireController(spec);
        }
        DisableEmbeddedModelAnimators();
        AssetDatabase.SaveAssets();
        Debug.Log("[EnemyAnimWiring] All enemy controllers wired.");
    }

    private static void EnableLoopTime(string fbxPath, string[] loopClips)
    {
        var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[EnemyAnimWiring] no ModelImporter for {fbxPath}");
            return;
        }

        bool changed = false;
        // An importer without clip overrides reports no clip animations: seed from the takes.
        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips.Length == 0) clips = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            if (!loopClips.Contains(clip.name) || clip.loopTime) continue;
            clip.loopTime = true;
            changed = true;
            Debug.Log($"[EnemyAnimWiring] loopTime on '{clip.name}' ({fbxPath})");
        }
        if (changed)
        {
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
    }

    private static void WireController(Spec spec)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(spec.Controller);
        if (controller == null)
        {
            Debug.LogWarning($"[EnemyAnimWiring] controller missing: {spec.Controller}");
            return;
        }

        var clips = spec.Fbx
            .SelectMany(fbx => AssetDatabase.LoadAllAssetsAtPath(fbx))
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview"))
            // The Flower FBX ships each take twice (bare and "Armature|"-prefixed); prefer the bare name.
            .GroupBy(c => c.name.StartsWith("Armature|") ? c.name.Substring("Armature|".Length) : c.name)
            .Select(g => g.First())
            .ToDictionary(c => c.name, c => c);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (ChildAnimatorState existing in machine.states)
            machine.RemoveState(existing.state);

        AnimatorState defaultState = null;
        foreach (KeyValuePair<string, AnimationClip> entry in clips)
        {
            var state = machine.AddState(entry.Key);
            state.motion = entry.Value;
            if (entry.Key == spec.DefaultState) defaultState = state;
        }

        if (defaultState == null)
        {
            Debug.LogWarning($"[EnemyAnimWiring] default state '{spec.DefaultState}' not found for {spec.Controller}; " +
                             $"available: {string.Join(", ", clips.Keys)}");
            defaultState = machine.states.FirstOrDefault().state;
        }
        machine.defaultState = defaultState;
        EditorUtility.SetDirty(controller);
        Debug.Log($"[EnemyAnimWiring] wired {clips.Count} states into '{controller.name}' (default: {defaultState.name})");
    }

    /// <summary>An enemy model can end up duplicated: one instance still bound to the FBX
    /// importer's auto-controller (name = FBX name) next to the instance the artist wired to our
    /// AnimCtrl_* controller. The stray double-renders the model and writes the rig with a second
    /// Animator, so it is deactivated. Deleting the nested instance from a prefab save corrupts
    /// its instance bookkeeping, so the artist deletes it for real in the editor.</summary>
    private static void DisableEmbeddedModelAnimators()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs/Enemies" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null || prefab.GetComponent<Enemy>() == null) continue;

            using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
            {
                GameObject root = scope.prefabContentsRoot;
                List<GameObject> strays = root.GetComponentsInChildren<Animator>(false)
                    .Where(a => a.gameObject != root && a.runtimeAnimatorController != null
                                && !a.runtimeAnimatorController.name.StartsWith("AnimCtrl_"))
                    .Select(a => a.gameObject)
                    .Distinct()
                    .ToList();
                foreach (GameObject stray in strays)
                {
                    // A plain active-override survives the prefab save; destroying the nested
                    // instance here corrupts its instance bookkeeping (MissingReferenceException).
                    stray.SetActive(false);
                    Debug.Log($"[EnemyAnimWiring] disabled stray model '{stray.name}' in {path}");
                }
            }
        }
    }
}
