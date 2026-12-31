# Scripts / Dialogue

Everything that turns written lines into signs on screen. Read this file and you can add a
bark, a conversation and a branching choice without touching a script.

**Pipeline:** Google Sheet -> `Tools > Dialogue > Import & Validate CSV` -> **Sync** -> `DialogueDatabase.asset`
-> line IDs listed in a `DialoguePool` -> NPC with a `DialogueSpeaker` -> signs.

Working example to copy from: `Assets/_Sandbox/Mario/Dialogue.unity`.

---

## 1. The four steps

1. **Write the lines** in the team's Google Sheet (see §2). Its link is already in the importer window.
2. **Import them**: `Tools > Dialogue > Import & Validate CSV`, press **Sync**. If the sheet has any
   error, nothing is imported and the window lists each error with its row. The importer also checks
   that every line fits on its sign (§6). A local CSV with the same columns works too (`test 1.csv`).
3. **Group them into a pool**: `Assets > Create > Dialogue > Dialogue Pool`, then drag the
   line IDs into its **Lines IDs** list. A pool is just "these IDs, in no particular order".
4. **Hook the pool to an NPC**: add a `DialogueSpeaker` component to the NPC and assign the
   pools (§9).

Steps 1-2 are yours. Step 3-4 are yours too, but they need the Unity Editor.

---

## 2. The sheet format

One row per line of dialogue, with the columns in this order. Columns to the right of `ES` are ignored,
so they are free for notes. The sheet must be shared as "Anyone with the link: Viewer".
A local CSV must be **comma separated** and saved as **UTF-8**.

| Column | Required | Value |
|---|---|---|
| `ID` | yes | Unique key. Never reused, never renamed (see §10). |
| `Type` | yes | `Bark`, `Conversation` or `Choice`. Exact spelling, capital first letter. |
| `Speaker` | yes | `Merchant`, `Sarah` or `Narrator`. Exact spelling. |
| `Next_ID` | no | Where the conversation goes next (see §4). |
| `EN` | yes | The English text. |
| `ES` | yes | The Spanish text. May be left empty - English is shown until you fill it in. |

Rules the importer enforces:

- The **first row is the header** and must have exactly these column names.
- **Any error stops the whole import**: an empty or repeated `ID`, a `Type` or `Speaker` that is not a
  valid name, an empty `EN`, or a `Next_ID` that points to a line that does not exist.
- Empty rows are ignored. Line breaks inside a cell are kept.
- Only in a local CSV: if your text contains a comma, **wrap the whole field in double quotes**:
  `"Back on your feet, Sarah?"`. Double quotes inside a quoted field are escaped by doubling
  them (`""`).

Example (from `test 1.csv`):

```
ID,Type,Speaker,Next_ID,EN,ES
BARK_LOBBY_WAKE_01,Bark,Merchant,,"Back on your feet, Sarah?","¿Ya estás en pie, Sarah?"
CONV_LOBBY_A_01,Conversation,Merchant,CONV_LOBBY_A_02,"You look pale, Sarah. Did the puppets give you trouble?","¿Te dieron problemas las marionetas?"
```

> `test.csv` in this folder is an **old, broken sample**: it uses `;` as the separator and
> `Conv` as the type, so the importer drops every row. Use `test 1.csv` as the template.

---

## 3. Line types

| Type | What it is | Sign | Max lines |
|---|---|---|---|
| `Bark` | A short ambient line that floats above an NPC when you walk near. No choices, no branching. | Small sign, world space | 2 |
| `Conversation` | A line of a longer exchange. Chains through `Next_ID`. | Big sign, screen space | 3 |
| `Choice` | One of the options offered to the player. | Shown as a list on Sarah's sign | 3 |

A `Bark` row normally has an empty `Next_ID` - barks are one-liners, they do not chain.

---

## 4. Linking lines: `Next_ID`

`Next_ID` is what makes a conversation flow. It takes three forms:

| Value | Meaning |
|---|---|
| *(empty)* | End of the conversation. The signs rise and the game goes back to Gameplay. |
| `CONV_LOBBY_A_02` | The next line is `CONV_LOBBY_A_02`. |
| `CHOICE_DEAL_ACCEPT\|CHOICE_DEAL_REFUSE` | The player picks between the two options. See §5. |

So a three-line conversation is three rows pointing at each other:

```
CONV_LOBBY_A_01,Conversation,Merchant,CONV_LOBBY_A_02,"You look pale, Sarah. Did the puppets give you trouble?",...
CONV_LOBBY_A_02,Conversation,Sarah,CONV_LOBBY_A_03,"They move faster once the stage lights dim.",...
CONV_LOBBY_A_03,Conversation,Merchant,,"Then stay in the spotlight. Talk to me if you need gear.",...
```

The last row has an empty `Next_ID`, so the conversation ends there.

---

## 5. Choices

A choice is a `Next_ID` that lists two or more IDs separated by `|`:

```
CONV_DEAL_01,Conversation,Merchant,CHOICE_DEAL_ACCEPT|CHOICE_DEAL_REFUSE,"A bold bargain: trade half your vitality for double power?",...
CHOICE_DEAL_ACCEPT,Choice,Sarah,CONV_DEAL_YES_01,"Deal. Cut the strings.","Trato hecho. Corta los hilos."
CHOICE_DEAL_REFUSE,Choice,Sarah,CONV_DEAL_NO_01,"No thanks. I'll keep my blood.","No, gracias. Prefiero mi sangre."
```

Rules:

- Each option must be its own `Choice` row in the same sheet.
- Each option's own `Next_ID` says where the conversation continues after that option
  (empty = end the conversation). Different options may lead to different places.
- The player navigates the options with the up/down keys and confirms. The selected option is
  frozen on screen before the conversation continues.
- **The choice list always belongs to Sarah.** She is hardcoded as the player character in the
  choice UI, so write options in her voice and give the `Choice` rows `Sarah` as the speaker.
- The player can **skip** by holding Tab, or East on a gamepad (1.5 s). A skip marks what it jumps
  over as seen and **stops at the next choice**: it never picks an option for the player.

---

## 6. Text limits and the overflow checker

Signs have a fixed size, so text that is too long overflows. The importer measures your text
against the real sign prefabs and warns you:

```
[Overflow] ID 'CONV_LORE_02' (EN) ocupa 4 líneas (máximo permitido: 3). Texto: "..."
```

Limits:

- `Bark`: **2 lines**.
- `Conversation` and `Choice`: **3 lines**.
- Sign font size should stay at **28 or more** (the importer warns below that).

The checker only runs if you fill in the two prefab slots in the importer window:

| Field in the importer window | Asset |
|---|---|
| Bark Sign Prefab | `Cube.prefab` (this folder) |
| Conversation UI Sign Prefab | `ConversationSign.prefab` (this folder) |

Both languages are measured separately, so a Spanish line that is longer than the English one
gets its own warning.

---

## 7. Languages

- `EN` is **mandatory**. If it is empty the game shows `[MISSING: <ID>]` on the sign.
- `ES` may be empty - the English text is shown as a fallback until you translate it.
- The language is a setting on the `GameManager` of `Manager_Dialogue.prefab` (`Current Language`).
- The `EN`/`ES` column order in the sheet is fixed. Do not reorder the columns.

---

## 8. Pools: barks and conversations

A `DialoguePool` is a list of line IDs. The `DialogueSpeaker` holds two of them:

- **Bark Pool** - the ambient one-liners. They are drawn at random, one per visit, and the
  player has to walk away and come back for the next one.
- **Conversation Pool** - the start points of the longer conversations. Each `Conversation`
  chain is played once before any of them repeat.

Both pools prefer lines the player has **not seen yet**. Once every line in a pool has been
seen, the pool starts repeating.

Existing pools to copy from: `Merchant Bark Pool.asset`, `Merchant Conv Pool.asset`.

What the player has already heard is kept in the save slot.

---

## 9. Putting a dialogue on an NPC

Add a **`DialogueSpeaker`** component to the NPC prefab:

| Field | What to do |
|---|---|
| **Speaker Type** | Who this NPC is. Must match the `Speaker` column in your CSV rows. |
| **Bark Pool** | The pool of ambient lines. Leave empty for an NPC with no barks. |
| **Conversation Bark Pool** | The pool of conversation start points. Empty = the NPC cannot be talked to. |
| **Bark Dialogue Position** | Where the small sign appears. Put it beside the NPC's head, clear of the "E" prompt. |
| **Conversation Position** | The point of the NPC the big sign hangs from. |
| **Bark Sign View Prefab** | `Cube.prefab` (this folder). |
| **Player Distance Threshold** | How close the player must be for the bark to trigger (default 5). |
| **Bark Hold Duration** | How long the bark stays on screen (default 4 s). |
| **Trigger On Proximity** | Turn off if the NPC should never bark by itself. |

The scene needs nothing else: `Manager_Dialogue.prefab` (`Prefabs/Managers/`) holds the
`GameManager`, the `DialogueManager`, the controls, the sound and the `ConversationCanvas`, and
`EssentialManagers` spawns it in every scene.

To start the talk from code, call `speaker.Interact(onFinished)`. It returns `false` if the talk could
not start. The folder that calls it lists `Spectracle.Dialogue` in its `.asmdef`.

**In the run's shop** (`ShopInteractable`) the first Interact of each visit talks and then opens the
shop. After that the place decides: by the merchant it talks, by the tent it buys.

**Controls:** Interact, Submit or a click advance; up / down and Interact or Submit choose, or click the
option; hold Tab / East to skip. The player cannot move or attack during a conversation.

---

## 10. Naming rules

The repo rule is `Category_Detail`, no spaces, English, spelled right. For dialogue IDs the
convention already in use is:

| Kind | Pattern | Example |
|---|---|---|
| Bark | `BARK_<WHERE>_<INTENT>_<NN>` | `BARK_LOBBY_WAKE_01` |
| Conversation | `CONV_<WHERE>_<VARIANT>_<NN>` | `CONV_LOBBY_A_01` |
| Choice | `CHOICE_<CONTEXT>_<INTENT>` | `CHOICE_DEAL_ACCEPT` |

Two IDs are more important than they look:

- **IDs are permanent.** Pools and every `Next_ID` point at them by name. Renaming an ID
  breaks the link. The importer catches a broken `Next_ID`, but not a pool that still lists the old ID.
- **The sheet is the source of truth.** The importer rewrites the whole database every time, so
  editing `DialogueDatabase.asset` by hand is pointless: the next import overwrites it. And a
  row you delete from the sheet is a line that no longer exists in the game.

---

## 11. Common mistakes

| Symptom | Cause |
|---|---|
| "Nothing was imported" | The sheet has errors. Fix the rows the window lists and sync again. |
| "Google refused access" | Share the sheet as "Anyone with the link: Viewer". |
| The sign shows `[MISSING: BARK_XXX]` | The ID is not in the database. |
| Spanish shows `¿Ya est?s?` | The CSV is not UTF-8. Re-save it as UTF-8. |
| The text is cut off at the bottom | Too many lines. Bark = 2 lines, Conversation = 3. The importer warns about this. |
| The NPC never talks | `Conversation Bark Pool` is empty, or the player is not in interaction range. |
| A line never plays | Its ID is not listed in the pool. The pool only plays IDs you put in it. |
| A choice does not appear | The `Next_ID` is not `A\|B`, or one of the two IDs is not a `Choice` row. |

---

## 12. Known gaps (ask a programmer)

These are not things you can fix in the sheet:

- **Only the merchant in the run's shop talks.** The lobby and kiosk lines are in the database, but no
  NPC uses them yet.
- **Choices only change what is said.** `CONV_DEAL_01` promises a trade that nothing applies, so it is
  not in the shop's pool.
- **There are no dialogue sounds yet.** `DialogueAudioPlayer` is ready, its sounds are not assigned.
- **The language has no option in the settings menu.** It is a field of `Manager_Dialogue.prefab`.
- **Adding a new speaker needs code:** one more value at the end of the enum in `Speaker.cs`.
- **The assets live in the wrong folder.** The prefabs, CSVs and `.asset` files sit in
  `Scripts/Dialogue/`; per the repo layout they belong in `Prefabs/` and `Data/`. Nothing
  should be moved without a programmer, because every `.meta` file has to travel with its asset.

---

## Folder rules

**What goes here:** the dialogue code, the CSV sources, the `DialogueDatabase`, the pools and
the sign prefabs.
**What doesn't:** the code that starts a conversation from somewhere else in the game (that is
a different feature's folder), and the sign art (that belongs in `Art/UI/`).
**Owner:** ask before editing - the dialogue system is still in progress.
**Naming:** scripts use normal C# naming, one class per file, file name = class name. Dialogue
IDs follow the `BARK_` / `CONV_` / `CHOICE_` pattern above.
**How to add one:** new line -> sheet -> Sync. New NPC -> `DialogueSpeaker` + a pool.
