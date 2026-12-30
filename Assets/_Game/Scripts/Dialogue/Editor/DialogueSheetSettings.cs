using UnityEditor;
using UnityEngine;

/// <summary>The team's dialogue sheet link. Lives in ProjectSettings so it is shared through git.</summary>
[FilePath("ProjectSettings/DialogueSheetSettings.asset", FilePathAttribute.Location.ProjectFolder)]
public class DialogueSheetSettings : ScriptableSingleton<DialogueSheetSettings>
{
    [SerializeField] private string sheetLink = string.Empty;

    public string SheetLink
    {
        get => sheetLink;
        set
        {
            if (sheetLink == value) return;
            sheetLink = value;
            Save(true);
        }
    }
}
