using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Wires every enemy Animator controller from the clips Unity already imports out of the enemy
/// FBX files (some controllers ship with states, some empty). Idempotent: re-running only adds
/// missing states and re-points the default, never wiping hand-authored transitions.
///
/// - Locomotion clips (idle/walk/run/hop) get loopTime enabled on the importer.
/// - Every imported clip becomes a state on the Base Layer; the idle-ish clip is the default.
/// - State names equal the clip names, which is what EnemyAnimatorDriver matches against.
/// - Model animators bound to one of our controllers get Apply Root Motion turned off, so the
///   NavMeshAgent stays the single writer of the enemy transform.
/// - Enemy prefabs whose model carries its own embedded Animator (the FBX auto-controller) get
///   that child animator disabled, so the wired animator is the only one playing.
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
        /// <summary>Prefab (without extension) whose placed FBX model instance gets this controller
        /// bound, or null when the prefab has no model to bind yet.</summary>
        public readonly string BindToPrefab;

        public Spec(string controller, string defaultState, string[] loopClips, string bindToPrefab, params string[] fbx)
        {
            Controller = controller;
            DefaultState = defaultState;
            LoopClips = loopClips;
            BindToPrefab = bindToPrefab;
            Fbx = fbx;
        }
    }

    private static readonly Spec[] Specs =
    {
        new Spec($"{EnemyArt}/Caterpìllar/AnimCtrl_Caterpìllar.controller", "Walk",
            new[] { "Walk" }, null, $"{EnemyArt}/Caterpìllar/CATERPILLAR_Anims_V1.fbx"),
        new Spec($"{EnemyArt}/Card_Soldier/AnimCtrl_CardSoldier.controller", "CARD idle",
            new[] { "CARD idle", "CARD walk", "CARD run" }, null, $"{EnemyArt}/Card_Soldier/CARD_SOLDIER_Anims_V1.fbx"),
        new Spec($"{EnemyArt}/White_Rabbit/AnimCtrl_WhiteRabbit.controller", "Hop",
            new[] { "Hop" }, "White_Rabbit",
            $"{EnemyArt}/White_Rabbit/BUNNY_animations_01_V1.fbx",
            $"{EnemyArt}/White_Rabbit/BUNNY_animations_02_V1.fbx"),
        new Spec($"{EnemyArt}/Flower/AnimCtrl_Flower.controller", "idle",
            new[] { "idle" }, null, $"{EnemyArt}/Flower/FLOWER_FINAL_V3.fbx"),
        new Spec($"{EnemyArt}/Card_Deck/AnimCtrl_CardDeck.controller", "Idle",
            new[] { "Idle" }, "Deck_Of_Cards", $"{EnemyArt}/Card_Deck/CARD_DECK_Anims_V1.fbx"),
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
            var foundLoops = new HashSet<string>();
            foreach (string fbx in spec.Fbx)
                foundLoops.UnionWith(EnableLoopTime(fbx, spec.LoopClips));
            foreach (string requested in spec.LoopClips)
            {
                if (!foundLoops.Contains(requested))
                    Debug.LogWarning($"[EnemyAnimWiring] requested loop clip '{requested}' was not found in any FBX of '{spec.Controller}'");
            }
            WireController(spec);
        }
        DisableEmbeddedModelAnimators();
        BindControllersToModels();
        PinRootMotionOff();
        AssetDatabase.SaveAssets();
        Debug.Log("[EnemyAnimWiring] All enemy controllers wired.");
    }

    /// <summary>Enemy prefabs that already have an FBX model instance placed but no Animator on it
    /// (the artist dropped the model, the animator never followed): add the Animator, bind the
    /// enemy's controller and turn root motion off. Idempotent - instances that already carry an
    /// Animator are left alone.</summary>
    private static void BindControllersToModels()
    {
        foreach (Spec spec in Specs.Where(s => !string.IsNullOrEmpty(s.BindToPrefab)))
        {
            string path = $"Assets/_Game/Prefabs/Enemies/{spec.BindToPrefab}.prefab";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(spec.Controller);
            if (controller == null)
            {
                Debug.LogWarning($"[EnemyAnimWiring] controller missing for {path}: {spec.Controller}");
                continue;
            }

            using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
            {
                GameObject root = scope.prefabContentsRoot;
                foreach (Transform child in root.transform)
                {
                    if (child.GetComponent<Animator>() != null) continue;
                    if (child.GetComponentInChildren<Renderer>(true) == null) continue;
                    // Only FBX model instances, never the procedural primitives (body, ears,
                    // clock head) that sit next to the model in these prefabs.
                    if (PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject) == null) continue;

                    var animator = child.gameObject.AddComponent<Animator>();
                    animator.runtimeAnimatorController = controller;
                    animator.applyRootMotion = false;
                    animator.avatar = null; // Generic rig: the controller's clips carry the paths.
                    Debug.Log($"[EnemyAnimWiring] bound {controller.name} to '{child.gameObject.name}' in {path}");
                }
            }
        }
    }

    /// <summary>Returns the subset of loopClips that exists in this FBX and is now looping.</summary>
    private static HashSet<string> EnableLoopTime(string fbxPath, string[] loopClips)
    {
        var found = new HashSet<string>();
        var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[EnemyAnimWiring] no ModelImporter for {fbxPath}");
            return found;
        }

        bool changed = false;
        // An importer without clip overrides reports no clip animations: seed from the takes.
        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips.Length == 0) clips = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            if (!loopClips.Contains(clip.name)) continue;
            found.Add(clip.name);
            if (clip.loopTime) continue;
            clip.loopTime = true;
            changed = true;
            Debug.Log($"[EnemyAnimWiring] loopTime on '{clip.name}' ({fbxPath})");
        }
        if (changed)
        {
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
        return found;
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
            // The Flower FBX ships each take twice (bare and "Armature|"-prefixed); within a group
            // the bare take must win, otherwise the driver's candidate names never match.
            .GroupBy(c => c.name.StartsWith("Armature|") ? c.name.Substring("Armature|".Length) : c.name)
            .Select(g => g.OrderBy(c => c.name.StartsWith("Armature|") ? 1 : 0).First())
            .ToDictionary(c => c.name, c => c);
        if (clips.Count == 0)
        {
            Debug.LogWarning($"[EnemyAnimWiring] no clips imported from {string.Join(", ", spec.Fbx)} - " +
                             "controller left untouched, check the FBX import.");
            return;
        }

        // Upsert: only add states that are missing, never wipe. Controllers can carry hand-authored
        // transitions (CardSoldier did on dev) and those must survive the wiring.
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        var existing = machine.states.Select(s => s.state.name).ToHashSet();
        int added = 0;
        foreach (KeyValuePair<string, AnimationClip> entry in clips)
        {
            if (existing.Contains(entry.Key)) continue;

            // A hand-authored state may already play this clip under a Unity-renamed name
            // ("CARD open mouth 0"). Rename it to the canonical clip name so the driver matches
            // it, keeping the authored transitions that point at it.
            AnimatorState authored = machine.states.Select(s => s.state)
                .FirstOrDefault(s => s != null && s.motion == entry.Value);
            if (authored != null)
            {
                Debug.Log($"[EnemyAnimWiring] renamed authored state '{authored.name}' -> '{entry.Key}' in '{controller.name}'");
                authored.name = entry.Key;
                existing.Add(entry.Key);
                continue;
            }

            var state = machine.AddState(entry.Key);
            state.motion = entry.Value;
            added++;
        }

        // Tidy: Flower bakes ship each take twice; the bare-name state is what the driver matches.
        // Drop "Armature|"-prefixed states that no transition uses, so the graph stays readable.
        foreach (ChildAnimatorState child in machine.states.ToArray())
        {
            AnimatorState duplicate = child.state;
            if (duplicate == null || !duplicate.name.StartsWith("Armature|")) continue;
            if (duplicate.transitions.Length > 0) continue;
            bool referenced =
                machine.anyStateTransitions.Any(t => t.destinationState == duplicate) ||
                machine.entryTransitions.Any(t => t.destinationState == duplicate) ||
                machine.states.Any(other => other.state != null &&
                                            other.state.transitions.Any(t => t.destinationState == duplicate));
            if (referenced) continue;
            string duplicateName = duplicate.name;
            machine.RemoveState(duplicate);
            Debug.Log($"[EnemyAnimWiring] removed unused duplicate state '{duplicateName}' from '{controller.name}'");
        }

        AnimatorState defaultState = machine.states
            .Select(s => s.state)
            .FirstOrDefault(s => s != null && s.name == spec.DefaultState);        if (defaultState == null)
        {
            Debug.LogWarning($"[EnemyAnimWiring] default state '{spec.DefaultState}' not found in {spec.Controller}; " +
                             $"available: {string.Join(", ", machine.states.Select(s => s.state.name))}");
            if (machine.states.Length == 0) return;
            defaultState = machine.states[0].state;
        }
        machine.defaultState = defaultState;
        EditorUtility.SetDirty(controller);
        Debug.Log($"[EnemyAnimWiring] wired '{controller.name}': {added} states added, " +
                  $"{machine.states.Length} total (default: {defaultState.name})");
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

    /// <summary>Agent-driven enemies must not have their transform written by animation root
    /// motion: the NavMeshAgent (and code moves like the card's dash) own the transform. Mirrors
    /// Enemy_Heavy, whose model animator already carries Apply Root Motion off.</summary>
    private static void PinRootMotionOff()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs/Enemies" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null || prefab.GetComponent<Enemy>() == null) continue;

            using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
            {
                GameObject root = scope.prefabContentsRoot;
                foreach (Animator animator in root.GetComponentsInChildren<Animator>(false))
                {
                    if (animator.gameObject == root) continue;
                    if (animator.runtimeAnimatorController == null) continue;
                    if (!animator.runtimeAnimatorController.name.StartsWith("AnimCtrl_")) continue;
                    if (!animator.applyRootMotion) continue;

                    animator.applyRootMotion = false;
                    Debug.Log($"[EnemyAnimWiring] Apply Root Motion off on '{animator.gameObject.name}' in {path}");
                }
            }
        }
    }
}
