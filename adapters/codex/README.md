# Codex CLI Adapter for NekoPing

Integrate OpenAI **Codex CLI** (`codex`) with NekoPing using Codex's `notify` configuration in `~/.codex/config.toml`:

```toml
# ~/.codex/config.toml
notify = [
  "powershell",
  "-NoProfile",
  "-Command",
  "& \"$env:LOCALAPPDATA\\NekoPing\\NekoPing.exe\" notify --agent Codex --kind completed --title \"Codex Finished\" --body \"Task completed, click to switch back\""
]
```

Or pipe JSON payloads into `NekoPing.exe hook generic` for full `completed` / `input` / `error` badge & animation mapping.

Add your terminal process (e.g. `WindowsTerminal`) to `TargetProcesses` in `%USERPROFILE%\.neko-ping\config.json` if you want click-to-focus & foreground auto-clear to target your terminal window.
