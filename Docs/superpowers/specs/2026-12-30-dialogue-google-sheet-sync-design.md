# Dialogue: sync from a Google Sheet

**Status:** approved 2026-12-30.

**Why:** the team should write and translate dialogue in one shared online sheet instead of passing CSV files around.

## Behaviour

- `Tools > Dialogue > Import & Validate CSV` has a sheet link field and a **Sync** button. The link is saved in
  `ProjectSettings/DialogueSheetSettings.asset`, so the whole team shares it through git.
- Columns, in this order: `ID, Type, Speaker, Next_ID, EN, ES`. Anything to the right is ignored (free for notes).
- The sheet is the source of truth. A local CSV can still be imported, under the same rules.
- Checked before saving: header, empty or repeated IDs, unknown type or speaker, empty EN, `Next_ID` pointing to a
  line that does not exist, no lines at all. **Any error means the database is left untouched**; every error is
  listed with its sheet row.
- Text overflow on the signs is still only a warning. An empty ES is allowed (the game falls back to EN).
- Afterwards the window lists the lines added, changed and removed.
- Line breaks inside a cell are kept.

## Not included

- Reading the sheet from the built game. Writing to the sheet. Private sheets (they need Google credentials): the
  sheet must be shared as "Anyone with the link: Viewer".

## Approaches

- **Download as CSV from the editor (chosen):** no credentials or packages, game works offline, changes reviewed in git.
- Read the sheet at runtime: text changes without a build, but needs internet and ships mistakes straight to players.
- Google Sheets API: allows private sheets, but every teammate needs credentials.

## Parts (`Assets/_Game/Scripts/Editor/DialogueTools/`)

1. `GoogleSheetLink`: browser link to CSV download link.
2. `DialogueCsv`: CSV text to rows and cells.
3. `DialogueSheetReader`: rows to entries or errors; comparison with the current entries.
4. `DialogueSheetSettings`: the shared link.
5. `DialogueImporterWindow`: moved here because an editor window outside `Editor/` breaks player builds.
6. `Tests/DialogueSheetTests`: edit mode tests for 1 to 3.
