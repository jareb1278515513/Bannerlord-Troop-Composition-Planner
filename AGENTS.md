# Project execution rules

- The target game is Bannerlord v1.4.8, not e1.4.8.
- Never launch the game, launcher, BLSE, Steam launch URI, or any game executable for testing. The user explicitly prohibits agent-operated game tests. Build tools and independent core test executables are permitted.
- When runtime validation is needed, provide manual steps and request the user's actual result. Never mark game integration or UI as passed from compilation alone.
- Treat the existing game installation and Modules as read-only. Do not deploy, patch, upgrade, remove, or change module load settings without explicit authorization for those changes.
- Keep the pure core and its tests free of TaleWorlds and UI framework references.
- Use local DLLs only as compile-time references. Never commit or redistribute game DLLs, prerequisite DLLs, or personal saves.
- Preserve unrelated user changes, including ignore rules.
- Use tools/Test-Core.ps1 for offline core verification and tools/Test-GameBridge.ps1 for compile-only integration verification. Neither script may start the game.
- Report unfinished UI, persistence and game validation honestly. Source requirements are in docs/requirements.md; the current plan and test matrix distinguish offline evidence from manual game acceptance.
