# Enemy Debug Hooks

What goes here: editor-only runtime hooks for the Enemies debug window (`Tools/Debug/Enemies`) — freezing, anchoring, immortality, on-demand attack control, range rings, and the damage meter. Everything is compiled only under `#if UNITY_EDITOR` and never ships in player builds.

What doesn't: the editor window itself (`Assets/_Game/Scripts/Editor/DebugTools/`), enemy balance data (Data/Enemies/), or gameplay attack strategies (their runtime code stays in `Scripts/Enemies/`; each strategy's debug hook lives in its `*.Debug.cs` partial).

Owner: Dima + Mario (matches `Assets/_Game/Scripts/Enemies/`).

Naming: `EnemyDebug<Thing>.cs` for components and helpers; partial debug hooks use `<ClassName>.Debug.cs`.

How to add one: add an `#if UNITY_EDITOR` partial in a `*.Debug.cs` file next to the runtime class, or a new `EnemyDebug<Thing>.cs` helper here; keep it out of prefabs and scenes because the window adds it at runtime.
