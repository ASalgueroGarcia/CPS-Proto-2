using System;
using UnityEngine;

/// <summary>
/// Save slot screen logic: shows the three slots, names an empty slot before taking it, plays the
/// chosen one, and erases a slot after its card finishes the hold gesture. Input is ignored while
/// the view animates or the naming card is open, so a double press can't start two games.
/// </summary>
public class SlotSelectPresenter : IDisposable
{
    private readonly ISlotSelectView _view;
    private readonly SaveService _save;
    private readonly IGameFlow _flow;
    private readonly Func<string> _nameFactory;
    private Action _onBack;
    private bool _busy = true;
    private int _namingSlot = -1;
    private string _suggestedName;

    public SlotSelectPresenter(ISlotSelectView view, SaveService save, IGameFlow flow, Func<string> nameFactory = null)
    {
        _view = view;
        _save = save;
        _flow = flow;
        _nameFactory = nameFactory ?? PerformerNames.RandomDefault;

        _view.SlotChosen += OnSlotChosen;
        _view.EraseRequested += OnEraseRequested;
        _view.PerformerNameSubmitted += OnPerformerNameSubmitted;
        _view.PerformerNameCancelled += OnPerformerNameCancelled;
        _view.BackRequested += OnBack;
    }

    public void Dispose()
    {
        _view.SlotChosen -= OnSlotChosen;
        _view.EraseRequested -= OnEraseRequested;
        _view.PerformerNameSubmitted -= OnPerformerNameSubmitted;
        _view.PerformerNameCancelled -= OnPerformerNameCancelled;
        _view.BackRequested -= OnBack;
    }

    /// <summary>Shows the slots; <paramref name="onBack"/> runs once the player has backed out.</summary>
    public void Open(Action onBack)
    {
        _onBack = onBack;
        _busy = true;
        _namingSlot = -1;
        Refresh();
        _view.Show(() => _busy = false);
    }

    private void Refresh()
    {
        var slots = new SlotSummary[SaveService.SlotCount];
        for (int slot = 0; slot < slots.Length; slot++)
        {
            slots[slot] = _save.Peek(slot);
        }

        _view.SetSlots(slots, _save.HasActiveSlot ? _save.ActiveSlot : 0);
    }

    private void OnSlotChosen(int slot)
    {
        if (_busy || !SaveService.IsValidSlot(slot)) return;
        if (_flow == null)
        {
            Debug.LogError("[SlotSelectPresenter] No IGameFlow registered - can't enter the game.");
            return;
        }

        SlotSummary summary = _save.Peek(slot);

        // A file another program holds can't be read: playing it would start from nothing and save
        // nothing. Read it again instead - if it opens now, the card updates and the next press plays.
        if (summary.Locked)
        {
            Refresh();
            return;
        }

        if (!summary.Exists)
        {
            _busy = true;
            _namingSlot = slot;
            _suggestedName = PerformerNames.Resolve(_nameFactory?.Invoke(), null);
            _view.OpenNaming(slot, _suggestedName);
            return;
        }

        _busy = true;
        _save.SelectSlot(slot);
        _view.Hide(_flow.EnterHub);
    }

    private void OnPerformerNameSubmitted(string rawName)
    {
        if (_namingSlot < 0) return;

        int slot = _namingSlot;
        string suggested = _suggestedName;
        _namingSlot = -1;
        _suggestedName = null;

        if (_flow == null)
        {
            Debug.LogError("[SlotSelectPresenter] No IGameFlow registered - can't enter the game.");
            _busy = false;
            _view.CloseNaming();
            Refresh();
            return;
        }

        if (_save.Peek(slot).Locked)
        {
            _busy = false;
            _view.CloseNaming();
            Refresh();
            return;
        }

        string name = PerformerNames.Resolve(rawName, suggested);
        _save.SelectSlot(slot, name);
        _view.CloseNaming();
        _view.Hide(_flow.EnterHub);
    }

    private void OnPerformerNameCancelled()
    {
        if (_namingSlot < 0) return;

        _namingSlot = -1;
        _suggestedName = null;
        _busy = false;
        _view.CloseNaming();
        Refresh();
    }

    private void OnEraseRequested(int slot)
    {
        if (_busy || !SaveService.IsValidSlot(slot)) return;

        SlotSummary summary = _save.Peek(slot);
        if (!summary.Exists) return;

        // A locked file can't be deleted; the redraw shows what is actually on disk either way.
        _save.DeleteSlot(slot);
        Refresh();
    }

    private void OnBack()
    {
        if (_busy) return;
        _busy = true;
        _view.Hide(() => _onBack?.Invoke());
    }
}
