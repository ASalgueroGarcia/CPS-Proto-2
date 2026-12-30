using System.Linq;
using UnityEditor;
using UnityEngine;

// TEMPORARY: this will be gone when all the sounds are ready.
// It is only here so designers can fill sounds in as they try things.
/// <summary>One line per sound: its name and a box that is either filled or waiting for a file.</summary>
[CustomEditor(typeof(SoundLibrary))]
public class SoundLibraryEditor : Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox(
            "Drag an audio file from the Project window onto a blank box. A blank sound is silent. " +
            "Press Ctrl+S to save.", MessageType.Info);

        DrawRows(serializedObject);

        EditorGUILayout.Space();
        if (GUILayout.Button("Add a new sound"))
        {
            serializedObject.Update();
            SerializedProperty sounds = serializedObject.FindProperty("sounds");
            sounds.arraySize++;
            SerializedProperty added = sounds.GetArrayElementAtIndex(sounds.arraySize - 1);
            added.FindPropertyRelative("name").stringValue = "New sound";
            added.FindPropertyRelative("id").intValue = (int)SoundId.None;
            added.FindPropertyRelative("clip").objectReferenceValue = null;
            added.FindPropertyRelative("moreClips").ClearArray();
            serializedObject.ApplyModifiedProperties();
        }
    }

    /// <summary>Draws a library's sounds; the AudioManager's inspector shows the same rows.</summary>
    public static void DrawRows(SerializedObject library)
    {
        library.Update();
        SerializedProperty sounds = library.FindProperty("sounds");

        for (int i = 0; i < sounds.arraySize; i++)
        {
            SerializedProperty sound = sounds.GetArrayElementAtIndex(i);
            SerializedProperty name = sound.FindPropertyRelative("name");
            SerializedProperty clip = sound.FindPropertyRelative("clip");

            Rect line = EditorGUILayout.GetControlRect();
            Rect arrow = new Rect(line.x, line.y, 14f, line.height);
            Rect label = new Rect(arrow.xMax + 2f, line.y, Mathf.Max(100f, line.width * 0.5f - 16f), line.height);
            Rect field = new Rect(label.xMax + 4f, line.y, line.xMax - label.xMax - 4f, line.height);

            sound.isExpanded = EditorGUI.Foldout(arrow, sound.isExpanded, GUIContent.none);
            EditorGUI.LabelField(label, new GUIContent(ShortName(name.stringValue), name.stringValue));
            AcceptSeveral(line, sound);
            clip.objectReferenceValue = EditorGUI.ObjectField(field, clip.objectReferenceValue, typeof(AudioClip), false);

            if (!sound.isExpanded) continue;

            EditorGUI.indentLevel++;
            if (sound.FindPropertyRelative("id").intValue == (int)SoundId.None)
            {
                // Only hand-added sounds can be removed: the game plays the others.
                EditorGUILayout.PropertyField(name);
                if (GUILayout.Button("Remove this sound"))
                {
                    sounds.DeleteArrayElementAtIndex(i);
                    EditorGUI.indentLevel--;
                    break;
                }
            }
            EditorGUILayout.PropertyField(sound.FindPropertyRelative("moreClips"), new GUIContent("More variations"), true);
            EditorGUILayout.PropertyField(sound.FindPropertyRelative("volume"));
            EditorGUILayout.PropertyField(sound.FindPropertyRelative("pitch"));
            SerializedProperty random = sound.FindPropertyRelative("randomizePitch");
            EditorGUILayout.PropertyField(random, new GUIContent("Vary pitch"));
            if (random.boolValue) EditorGUILayout.PropertyField(sound.FindPropertyRelative("pitchVariation"));
            EditorGUI.indentLevel--;
        }

        library.ApplyModifiedProperties();
    }

    // Dropping several files on a line fills the box and adds the rest as variations.
    private static void AcceptSeveral(Rect line, SerializedProperty sound)
    {
        Event current = Event.current;
        if ((current.type != EventType.DragUpdated && current.type != EventType.DragPerform) || !line.Contains(current.mousePosition))
            return;

        AudioClip[] dropped = DragAndDrop.objectReferences.OfType<AudioClip>().ToArray();
        if (dropped.Length < 2) return; // a single file is handled by the box itself

        DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
        if (current.type == EventType.DragPerform)
        {
            DragAndDrop.AcceptDrag();
            sound.FindPropertyRelative("clip").objectReferenceValue = dropped[0];
            SerializedProperty more = sound.FindPropertyRelative("moreClips");
            more.arraySize = dropped.Length - 1;
            for (int i = 1; i < dropped.Length; i++)
                more.GetArrayElementAtIndex(i - 1).objectReferenceValue = dropped[i];
        }
        current.Use();
    }

    // Row names are "Who / What"; the library already says who.
    private static string ShortName(string name)
    {
        int slash = name.IndexOf('/');
        return slash > 0 ? name.Substring(slash + 1).Trim() : name;
    }
}
