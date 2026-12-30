using System;
using System.Collections.Generic;

/// <summary>
/// The three save slots as the menu logic sees them: take a place (naming it when empty),
/// erase one, or go back. The view only displays SlotSummary snapshots (SlotCardText has the
/// wording) and reports choices.
/// </summary>
public interface ISlotSelectView : IMenuView
{
    event Action<int> SlotChosen;

    /// <summary>The player finished holding erase on a card.</summary>
    event Action<int> EraseRequested;

    /// <summary>The naming card was accepted; carries the raw text (may be blank).</summary>
    event Action<string> PerformerNameSubmitted;

    /// <summary>The naming card was cancelled with Esc / East / Cancel.</summary>
    event Action PerformerNameCancelled;

    event Action BackRequested;

    /// <summary>Redraws the slots without showing or hiding anything (also used after an erase).</summary>
    void SetSlots(IReadOnlyList<SlotSummary> slots, int preselectedSlot);

    /// <summary>Opens the naming card for an empty slot, pre-filled with <paramref name="suggestedName"/>.</summary>
    void OpenNaming(int slot, string suggestedName);

    /// <summary>Closes the naming card, returning to the slot cards.</summary>
    void CloseNaming();
}
