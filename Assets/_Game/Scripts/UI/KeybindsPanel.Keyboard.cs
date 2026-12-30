using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The keyboard half of the Keybinds page. Its rows are copies of a template row, laid out in
/// two columns under the keyboard diagram.
/// </summary>
public partial class KeybindsPanel
{
    private const string ResetSlotId = "Reset";

    private readonly List<RebindActionRow> keyboardRows = new List<RebindActionRow>();
    private string listeningSlotId;
    private TMP_Text keyboardHint;
    private string keyboardHintText;

    public IReadOnlyList<RebindActionRow> KeyboardRows => keyboardRows;

    /// <summary>Starts waiting for the key or mouse button that should drive this slot.</summary>
    public bool BeginKeyboardRebind(string slotId)
    {
        EnsureInitialized();
        if (rebindService == null)
            return false;

        bool started = rebindService.StartInteractiveKeyboardRebind(slotId, EndKeyboardRebind, EndKeyboardRebind);
        if (!started)
            return false;

        listeningSlotId = slotId;
        RefreshKeyboardRows();
        return true;
    }

    private void EndKeyboardRebind()
    {
        listeningSlotId = null;
        lastRebindFinishFrame = Time.frameCount;
        RefreshAll();
    }

    private void BuildKeyboardRows()
    {
        if (keyboardRows.Count > 0 || keyboardScheme == null || keyRowTemplate == null)
            return;

        Transform template = keyRowTemplate;
        Transform hint = keyboardScheme.transform.Find("SwitchHint");
        keyboardHint = hint != null ? hint.GetComponent<TMP_Text>() : null;
        keyboardHintText = keyboardHint != null ? keyboardHint.text : string.Empty;

        // Movement and Pause on the left, the actions and the reset on the right.
        var order = new[] { "MoveUp", "MoveDown", "MoveLeft", "MoveRight", "Pause",
            "Attack", "Special", "Dash", "Interact", ResetSlotId };
        const int perColumn = 5;
        const float top = 0.42f, height = 0.067f;

        for (int i = 0; i < order.Length; i++)
        {
            string slotId = order[i];
            GameObject row = Instantiate(template.gameObject, keyboardScheme.transform, false);
            row.name = "KeyRow_" + slotId;

            var rect = (RectTransform)row.transform;
            float left = i / perColumn * 0.5f;
            float rowTop = top - (i % perColumn) * height;
            rect.anchorMin = new Vector2(left + 0.005f, rowTop - height + 0.004f);
            rect.anchorMax = new Vector2(left + 0.495f, rowTop);
            rect.offsetMin = rect.offsetMax = Vector2.zero;

            Button button = row.GetComponentInChildren<Button>(true);
            button.name = "KeyBtn_" + slotId;
            TMP_Text binding = button.GetComponentInChildren<TMP_Text>(true);
            Transform labelTransform = row.transform.Find("ActionLabel");
            TMP_Text label = labelTransform != null ? labelTransform.GetComponent<TMP_Text>() : null;

            foreach (TMP_Text text in new[] { label, binding })
            {
                if (text == null) continue;
                text.enableAutoSizing = true;
                text.fontSizeMin = 10f;
                text.fontSizeMax = 20f;
            }

            if (label != null) label.text = LabelFor(slotId);

            string captured = slotId;
            button.onClick.AddListener(() =>
            {
                if (captured == ResetSlotId) rebindService?.ResetKeyboardBindings();
                else BeginKeyboardRebind(captured);
            });

            keyboardRows.Add(new RebindActionRow { actionName = slotId, rebindButton = button, bindingLabel = binding });
        }
    }

    private static string LabelFor(string slotId)
    {
        foreach (KeyboardSlot slot in ControllerRebindService.KeyboardSlots)
        {
            if (slot.Id == slotId) return slot.Label;
        }

        return "All Keys";
    }

    private void RefreshKeyboardRows()
    {
        if (rebindService == null)
            return;

        foreach (RebindActionRow row in keyboardRows)
        {
            if (row.bindingLabel == null) continue;

            row.bindingLabel.text = row.actionName == ResetSlotId ? "Reset"
                : row.actionName == listeningSlotId ? "PRESS..."
                : KeyName(rebindService.GetKeyboardPath(row.actionName));
        }

        if (keyboardHint != null)
        {
            keyboardHint.text = string.IsNullOrEmpty(listeningSlotId)
                ? keyboardHintText
                : $"PRESS A KEY OR MOUSE BUTTON FOR {LabelFor(listeningSlotId).ToUpperInvariant()} (ESC CANCELS)";
        }
    }

    private static string KeyName(string path)
    {
        if (string.IsNullOrEmpty(path)) return "-";

        switch (path.Substring(path.IndexOf('/') + 1))
        {
            case "leftButton": return "LMB";
            case "rightButton": return "RMB";
            case "middleButton": return "MMB";
            default:
                return UnityEngine.InputSystem.InputControlPath.ToHumanReadableString(
                    path, UnityEngine.InputSystem.InputControlPath.HumanReadableStringOptions.OmitDevice);
        }
    }
}
