using System.Linq;
using UnityEditor;
using UnityEngine;

// TEMPORARY: this will be gone when all the sounds are ready.
// It is only here so designers can fill sounds in as they try things.
/// <summary>Opens each sound library in place, so every sound is reachable from the AudioManager.</summary>
[CustomEditor(typeof(AudioManager))]
public class AudioManagerEditor : Editor
{
    private const string OpenKey = "AudioManagerEditor.open.";

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.LabelField("Sound Libraries", EditorStyles.boldLabel);
        SerializedProperty libraries = serializedObject.FindProperty("soundLibraries");
        for (int i = 0; i < libraries.arraySize; i++)
        {
            var library = libraries.GetArrayElementAtIndex(i).objectReferenceValue as SoundLibrary;
            if (library == null || library.Sounds == null) continue;

            int filled = library.Sounds.Count(s => s.First != null);
            bool open = EditorPrefs.GetBool(OpenKey + library.name, false);
            bool nowOpen = EditorGUILayout.Foldout(open, $"{library.name}   ({filled} of {library.Sounds.Length} filled)", true,
                EditorStyles.foldoutHeader);
            if (nowOpen != open) EditorPrefs.SetBool(OpenKey + library.name, nowOpen);
            if (!nowOpen) continue;

            EditorGUI.indentLevel++;
            SoundLibraryEditor.DrawRows(new SerializedObject(library));
            EditorGUI.indentLevel--;
            EditorGUILayout.Space();
        }

        EditorGUILayout.PropertyField(libraries, new GUIContent("Library files"), true);
        EditorGUILayout.Space();
        DrawPropertiesExcluding(serializedObject, "m_Script", "soundLibraries");
        serializedObject.ApplyModifiedProperties();
    }
}
