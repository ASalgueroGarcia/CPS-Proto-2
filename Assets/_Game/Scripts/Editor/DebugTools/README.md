# Debug Tools

Editor-only UI Toolkit windows under `Tools/Debug/` (`Spectracle.DebugTools.asmdef`, `includePlatforms: ["Editor"]`). Nothing in this folder ships in builds.

- **Items (`Tools/Debug/Items`)**: toggles `PowerUpData` items on/off in Play Mode without spending coins, filters by family or search text, compares base vs current stats, and stores local builds (`ItemBuildStore`).
- **Enemigos (`Tools/Debug/Enemigos`)**: spawns any enemy prefab in front of the player without counting toward room completion or dropping loot; supports Statue, Anchored, and Normal modes, immortality, range rings, on-demand attacks, damage meter, and live tuning with prefab saving.
- **Jugador (`Tools/Debug/Jugador`)**: live-syncs edits to `PlayerConfig`, `PlayerData`, and `ScissorsWeaponData` onto the running player (keeping active item modifiers on top), supports session undo, and provides health, invincibility, no-cooldown, button, and ticket cheats.
- **Salas (`Tools/Debug/Salas`)**: enters Play Mode on `_MapScene` without touching save slots, jumps to any node type, layout, or an empty test room, kills the current wave without removing test enemies, and returns to the map.
- **Time bar**: shared header in every window with pause, frame step, and time-scale presets (`0.1x`–`2x`) that survive game unpauses.
