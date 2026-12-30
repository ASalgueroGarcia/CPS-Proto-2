using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(ScarfStyleConfig)), CanEditMultipleObjects]
public class ScarfStyleConfigEditor : Editor
{
    private bool _showDerived;

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
        EditorGUILayout.Space(4f);
        DrawBody(insideBox: false);
    }

    internal void DrawBody(bool insideBox = true)
    {
        serializedObject.Update();
        DrawFeelSliders(serializedObject);

        EditorGUILayout.Space(6f);
        DrawPresetButtons();

        serializedObject.ApplyModifiedProperties();

        if (!serializedObject.isEditingMultipleObjects)
        {
            EditorGUILayout.Space(6f);
            using (new EditorGUI.IndentLevelScope(insideBox ? 1 : 0))
            {
                _showDerived = EditorGUILayout.Foldout(_showDerived, "Derived Physics (Read-Only)", true);
                if (_showDerived)
                    DrawDerivedPreview((ScarfStyleConfig)target);
            }
        }
    }

    internal static void DrawFeelSliders(SerializedObject so)
    {
        EditorGUILayout.LabelField("Scarf Feel", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty("weight"), new GUIContent("Weight (Silk → Wool)"));
        EditorGUILayout.PropertyField(so.FindProperty("stiffness"), new GUIContent("Stiffness (Soft → Structured)"));
        EditorGUILayout.PropertyField(so.FindProperty("movementResponse"), new GUIContent("Movement Response"));
        EditorGUILayout.PropertyField(so.FindProperty("idleBreeze"), new GUIContent("Idle Breeze"));
        EditorGUILayout.PropertyField(so.FindProperty("waveSpeed"), new GUIContent("Wave Speed"));
    }

    private void DrawPresetButtons()
    {
        EditorGUILayout.LabelField("Presets", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Heavy Wool (Default)"))
                ApplyPreset("Apply Heavy Wool Scarf Preset", cfg => cfg.ApplyHeavyWoolPreset());

            if (GUILayout.Button("Calm & Still"))
                ApplyPreset("Apply Calm Scarf Preset", cfg => cfg.ApplyCalmPreset());

            if (GUILayout.Button("Light & Breezy"))
                ApplyPreset("Apply Light & Breezy Scarf Preset", cfg => cfg.ApplyLightBreezyPreset());
        }
    }

    private void ApplyPreset(string undoLabel, System.Action<ScarfStyleConfig> apply)
    {
        Undo.RecordObjects(targets, undoLabel);
        foreach (Object obj in targets)
        {
            var cfg = (ScarfStyleConfig)obj;
            apply(cfg);
            EditorUtility.SetDirty(cfg);
        }
        serializedObject.Update();
    }

    private static void DrawDerivedPreview(ScarfStyleConfig cfg)
    {
        ScarfPhysicsSettings p = cfg.Evaluate();
        using (new EditorGUI.IndentLevelScope())
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.FloatField("Gravity", p.Gravity);
            EditorGUILayout.FloatField("Damping (60 Hz)", p.Damping);
            EditorGUILayout.FloatField("Stiffness", p.Stiffness);
            EditorGUILayout.FloatField("Max Bend Angle (deg)", p.MaxBendAngle);
            EditorGUILayout.FloatField("Inertia Damping", p.InertiaDamping);
            EditorGUILayout.FloatField("Back Flow (Idle / Move)", p.BackFlowForce);
            EditorGUILayout.FloatField("Move Back Flow Boost", p.MoveBackFlowBoost);
            EditorGUILayout.FloatField("Wave Frequency", p.WaveFrequency);
            EditorGUILayout.FloatField("Wave Spatial Freq", p.WaveSpatialFreq);
            EditorGUILayout.FloatField("Wave Sway (Idle)", p.WaveSideAmplitude);
            EditorGUILayout.FloatField("Move Wave Boost", p.MoveWaveSideBoost);
        }
    }
}
