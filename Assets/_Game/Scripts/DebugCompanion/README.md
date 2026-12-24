# Debug Companion (Build Web Panel)

External browser debug panel linked to a running **Development Build** (or Editor Play Mode via `Tools/Debug/Web Panel (Build Companion)`).

- **How to use in a Development Build:** the server starts automatically on `http://127.0.0.1:7777/` (no PIN needed on the same PC) and shows a permanent top banner with the LAN URL (`http://192.168.x.x:7777/`) and a random **4-digit PIN** for phones/tablets on the same Wi-Fi. Press **F11** to hide/show the banner, and **F12** to close or reopen the server. Optional CLI flags: `-debug-port 8080`, `-no-debug-web`.
- **Release Builds:** all server, UI, and gameplay debug hooks compile only under `UNITY_EDITOR || DEVELOPMENT_BUILD`, and `DebugCompanionEditorBridge` strips `Resources/DebugCompanionCatalog.asset` before Release Builds so nothing ships to players.
- **Features:** mirrors the four Editor windows (**Items**, **Enemies**, **Player**, **Rooms**) plus the shared **Time Bar** (`Pause`, `Step`, `x0.1`–`x2`), local browser item builds, live RAM tuning, and **Export JSON** for sharing tuned enemy/player numbers back into Unity assets.
