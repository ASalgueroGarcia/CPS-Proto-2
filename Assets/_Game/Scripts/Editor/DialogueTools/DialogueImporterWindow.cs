using UnityEngine;
using System.Collections.Generic;
using UnityEditor;
using System;
using TMPro;
using UnityEngine.Networking;

public class DialogueImporterWindow : EditorWindow
{
    private const int MAX_LINES_BARK = 2;
    private const int MAX_LINES_CONVERSATION = 3;
    private const int MIN_FONT_SIZE = 28;
    private const int DOWNLOAD_TIMEOUT_SECONDS = 20;
    private const string BARK_SIGN_PATH = "Assets/_Game/Scripts/Dialogue/Cube.prefab";
    private const string CONVERSATION_SIGN_PATH = "Assets/_Game/Scripts/Dialogue/ConversationSign.prefab";

    [SerializeField] private TextAsset csvFile;
    [SerializeField] private DialogueDatabase db;
    [SerializeField] private GameObject barkSignPrefab;
    [SerializeField] private GameObject conversationUIPrefab;

    private UnityWebRequest _download;
    private string _report = string.Empty;
    private MessageType _reportType = MessageType.None;
    private Vector2 _scroll;

    [MenuItem("Tools/Dialogue/Import & Validate CSV")]
    public static void ShowWindow()
    {
        GetWindow<DialogueImporterWindow>("Dialogue Importer");
    }

    private void OnEnable()
    {
        if (db == null)
        {
            string[] found = AssetDatabase.FindAssets("t:DialogueDatabase");
            if (found.Length == 1)
                db = AssetDatabase.LoadAssetAtPath<DialogueDatabase>(AssetDatabase.GUIDToAssetPath(found[0]));
        }

        if (barkSignPrefab == null)
            barkSignPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BARK_SIGN_PATH);
        if (conversationUIPrefab == null)
            conversationUIPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CONVERSATION_SIGN_PATH);
    }

    private void OnDisable()
    {
        _download?.Dispose();
        _download = null;
    }

    private void OnGUI()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        db = (DialogueDatabase)EditorGUILayout.ObjectField("Dialogue Database", db, typeof(DialogueDatabase), false);

        EditorGUILayout.Space();
        GUILayout.Label("Prefabs to validate the character overflow (TMP)", EditorStyles.boldLabel);
        barkSignPrefab = (GameObject)EditorGUILayout.ObjectField("Bark Sign Prefab", barkSignPrefab, typeof(GameObject), false);
        conversationUIPrefab = (GameObject)EditorGUILayout.ObjectField("Conversation UI Sign Prefab", conversationUIPrefab, typeof(GameObject), false);

        EditorGUILayout.Space();
        GUILayout.Label("Google Sheet", EditorStyles.boldLabel);
        DialogueSheetSettings settings = DialogueSheetSettings.instance;
        settings.SheetLink = EditorGUILayout.DelayedTextField("Sheet Link", settings.SheetLink);
        EditorGUILayout.HelpBox("Open the dialogue tab in the browser and copy its link. The sheet must be shared as \"Anyone with the link: Viewer\".", MessageType.None);

        using (new EditorGUI.DisabledScope(db == null || _download != null || string.IsNullOrWhiteSpace(settings.SheetLink)))
        {
            if (GUILayout.Button(_download != null ? "Downloading..." : "Sync", GUILayout.Height(35)))
                SyncFromSheet(settings.SheetLink);
        }

        EditorGUILayout.Space();
        GUILayout.Label("Local CSV (alternative)", EditorStyles.boldLabel);
        csvFile = (TextAsset)EditorGUILayout.ObjectField("CSV File", csvFile, typeof(TextAsset), false);

        using (new EditorGUI.DisabledScope(db == null || _download != null || csvFile == null))
        {
            if (GUILayout.Button("Import and Validate"))
                Import(csvFile.text);
        }

        if (_report.Length > 0)
        {
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(_report, _reportType);
        }

        EditorGUILayout.EndScrollView();
    }

    private void SyncFromSheet(string link)
    {
        if (!GoogleSheetLink.TryGetCsvUrl(link, out string url))
        {
            Report("Nothing was imported. That is not a Google Sheet link. Copy it from the browser's address bar with the sheet open.", MessageType.Error);
            return;
        }

        UnityWebRequest request = UnityWebRequest.Get(url);
        request.timeout = DOWNLOAD_TIMEOUT_SECONDS;
        _download = request;
        request.SendWebRequest().completed += _ => OnDownloaded(request);
    }

    private void OnDownloaded(UnityWebRequest request)
    {
        // The window was closed while downloading.
        if (_download != request) return;
        _download = null;

        using (request)
        {
            string contentType = request.GetResponseHeader("Content-Type") ?? string.Empty;

            if (request.responseCode == 401 || request.responseCode == 403)
                Report("Nothing was imported. Google refused access: share the sheet as \"Anyone with the link: Viewer\".", MessageType.Error);
            else if (request.result != UnityWebRequest.Result.Success)
                Report($"Nothing was imported. The download failed: {request.error}", MessageType.Error);
            // A private sheet answers with Google's sign-in page instead of the CSV.
            else if (!contentType.StartsWith("text/csv"))
                Report("Nothing was imported. Google did not return the sheet: share it as \"Anyone with the link: Viewer\".", MessageType.Error);
            else
                Import(request.downloadHandler.text);
        }
    }

    private void Import(string csv)
    {
        if (db == null) return;

        DialogueSheetReader.Result result = DialogueSheetReader.Read(csv);
        if (result.Errors.Count > 0)
        {
            Report($"Nothing was imported. Fix these {result.Errors.Count} error(s) and try again:\n" + string.Join("\n", result.Errors), MessageType.Error);
            return;
        }

        DialogueSheetReader.Changes changes = DialogueSheetReader.Compare(db.AllEntries, result.Entries);
        db.SetEntries(result.Entries);
        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssetIfDirty(db);

        int warnings = ValidateTextOverflow(result.Entries);

        string report = $"Imported {result.Entries.Count} lines."
            + Describe("New", changes.Added)
            + Describe("Changed", changes.Changed)
            + Describe("Removed", changes.Removed);
        if (warnings > 0)
            report += $"\n{warnings} text(s) do not fit on their sign. See the Console.";

        Report(report, warnings > 0 ? MessageType.Warning : MessageType.Info);
    }

    private static string Describe(string label, List<string> ids) =>
        ids.Count == 0 ? $"\n{label}: 0" : $"\n{label}: {ids.Count} ({string.Join(", ", ids)})";

    private void Report(string message, MessageType type)
    {
        _report = message;
        _reportType = type;

        if (type == MessageType.Error) Debug.LogError($"[DialogueImporter] {message}");
        else if (type == MessageType.Warning) Debug.LogWarning($"[DialogueImporter] {message}");
        else Debug.Log($"[DialogueImporter] {message}");

        Repaint();
    }

    private int ValidateTextOverflow(List<DialogueEntry> entries)
    {
        if(barkSignPrefab == null || conversationUIPrefab == null)
        {
            Debug.LogWarning("[DialogueImporter] Both sign prefabs are needed for text overflow validation. Skipping validation.");
            return 0;
        }   

        int warnings = 0;

        GameObject tmpBark = Instantiate(barkSignPrefab);
        GameObject tmpConv = Instantiate(conversationUIPrefab);

        tmpBark.hideFlags = HideFlags.HideAndDontSave;
        tmpConv.hideFlags = HideFlags.HideAndDontSave;

        try
        {
            TMP_Text barkText = tmpBark.GetComponentInChildren<TMP_Text>();
            TMP_Text convText = tmpConv.GetComponentInChildren<TMP_Text>();

            CheckFontSize(barkText, "Bark Sign Prefab");
            CheckFontSize(convText, "Conversation Sign Prefab");

            foreach(var entry in entries)
            {
                TMP_Text targetTmp = entry.type == DialogueLineType.Bark ? barkText : convText;
                int maxAllowedLines = entry.type == DialogueLineType.Bark ? MAX_LINES_BARK : MAX_LINES_CONVERSATION;

                for(int i = 0; i < DialogueDatabase.NumberOfLanguages; i++)
                {
                    string languageCode = ((GameLanguage)i).ToString();
                    string text = GetTextByLanguage(entry, (GameLanguage)i);
                    warnings += CheckSingleText(targetTmp, entry.id, languageCode, text, maxAllowedLines);
                }
            }
        }
        finally
        {
            DestroyImmediate(tmpBark);
            DestroyImmediate(tmpConv);
        }

        return warnings;
    }

    private int CheckSingleText(TMP_Text tmp, string id, string lang, string content, int maxLines)
    {
        if (string.IsNullOrEmpty(content)) return 0;

        tmp.text = content;
        tmp.ForceMeshUpdate();

        int actualLines = tmp.textInfo.lineCount;
        if (actualLines > maxLines)
        {
            Debug.LogWarning($"[Overflow] ID '{id}' ({lang}) ocupa {actualLines} líneas (máximo permitido: {maxLines}). Texto: \"{content}\"");
            return 1;
        }

        return 0;
    }

    private void CheckFontSize(TMP_Text tmp, string prefabName)
    {
        if (tmp != null && tmp.fontSize < MIN_FONT_SIZE)
        {
            Debug.LogWarning($"[DialogueImporter] The TMP_Text in '{prefabName}' has a font size of {tmp.fontSize}. Which is smaller than the recommended minimum of {MIN_FONT_SIZE}.");
        }
    }

    private string GetTextByLanguage(DialogueEntry entry, GameLanguage lang)
    {
        return lang switch
        {
            GameLanguage.EN => entry.textEN,
            GameLanguage.ES => entry.textES,
            _ => throw new ArgumentOutOfRangeException(nameof(lang), $"Unsupported language: {lang}")
        };
    }
}
