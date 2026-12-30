using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(ScarfBoneResolver))]
public class ScarfBoneResolverEditor : Editor
{
    private const string DefaultStylePath = "Assets/_Game/Data/Player/ScarfStyle_HeavyWool.asset";

    private bool _showAdvanced;
    private Editor _cachedStyleEditor;

    private void OnDisable()
    {
        if (_cachedStyleEditor != null)
        {
            DestroyImmediate(_cachedStyleEditor);
            _cachedStyleEditor = null;
        }
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));

        EditorGUILayout.Space(4f);

        SerializedProperty styleProp = serializedObject.FindProperty("styleConfig");
        EditorGUILayout.PropertyField(styleProp, new GUIContent("Style Config"));

        if (styleProp.objectReferenceValue != null)
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                CreateCachedEditor(styleProp.objectReferenceValue, typeof(ScarfStyleConfigEditor), ref _cachedStyleEditor);
                if (_cachedStyleEditor is ScarfStyleConfigEditor styleEditor)
                    styleEditor.DrawBody(insideBox: true);
            }
        }
        else
        {
            EditorGUILayout.HelpBox(
                "No Style Config assigned: using Heavy Wool defaults. Assign a ScarfStyleConfig asset to tune live without modifying Player.prefab.",
                MessageType.Info);

            if (GUILayout.Button("Assign Default (ScarfStyle_HeavyWool)"))
            {
                var defaultConfig = AssetDatabase.LoadAssetAtPath<ScarfStyleConfig>(DefaultStylePath);
                if (defaultConfig != null)
                    styleProp.objectReferenceValue = defaultConfig;
                else
                    Debug.LogWarning($"[ScarfBoneResolverEditor] Default config not found at {DefaultStylePath}");
            }
        }

        EditorGUILayout.Space(8f);
        _showAdvanced = EditorGUILayout.Foldout(_showAdvanced, "Rigging & Anti-Clipping (Advanced)", true, EditorStyles.foldoutHeader);
        if (_showAdvanced)
        {
            using (new EditorGUI.IndentLevelScope())
            {
                EditorGUILayout.HelpBox(
                    "Technical rig setup & collision clearance. Changes here can cause clipping if misconfigured.",
                    MessageType.None);

                EditorGUILayout.PropertyField(serializedObject.FindProperty("scarfRoot"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("torsoRef"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("bodyColliders"));

                EditorGUILayout.Space(4f);
                EditorGUILayout.PropertyField(serializedObject.FindProperty("scarfRadius"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("floorMargin"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("backstopOffset"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("backstopHalfWidth"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("teleportThreshold"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("maxStepDisplacement"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("debug"));
            }
        }

        serializedObject.ApplyModifiedProperties();
    }
}
