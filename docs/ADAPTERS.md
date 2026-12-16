# AI Agent Adapters & Integration Protocol

NekoPing decouples **agent-specific hooks** from the **Windows desktop pet & notification daemon**. Any AI coding agent, IDE, or CLI tool can integrate in minutes.

## Supported Out-of-the-Box Adapters

| Agent | Folder | Capabilities |
| :--- | :--- | :--- |
| **Google Antigravity** | `adapters/antigravity/` | `SessionStart`, `PreInvocation` (`working` coding animation + multi-window tracking), `Stop` (`completed` / `error`), `PreToolUse` (`ask_question` -> `input`), live `agy` dual-group quota + pastel-pink context ring |
| **Claude Code** | `adapters/claude-code/` | `Stop` & `Notification` hooks (`completed`, `input`, `error`) |
| **Codex CLI** | `adapters/codex/` | `~/.codex/config.toml` `notify` hook |
| **Cursor** | `adapters/cursor/` | `.cursor/hooks.json` `stop` hook |
| **Any CLI / Webhook** | `adapters/generic/` | Direct `NekoPing.exe notify` CLI or JSON over `stdin` |

---

## Path A: Direct CLI Trigger (Zero Code)

```powershell
& "$env:LOCALAPPDATA\NekoPing\NekoPing.exe" notify `
  --agent "Codex" `
  --kind input `
  --project "my-repo" `
  --title "Input Needed" `
  --body "Waiting for your approval"
```

Supported `--kind` values:
- `completed` (or `done`) — Blue badge + celebration animation & star sparkles, silent by default
- `input` (or `ask`, `permission`) — Blue badge + waving attention animation + Windows system prompt sound
- `error` (or `failed`) — Purple badge + angry shake & marks + Windows system alert sound

Supported control commands:
- `NekoPing.exe --command clear` — Clear unread badges
- `NekoPing.exe --command hover` — Open the live quota & active conversations hover card
- `NekoPing.exe --command menu` — Toggle the Starlight Control Panel
- `NekoPing.exe --command reload` — Reload `config.json` & current skin live

---

## Path B: Stdin Hook Adapter (`NekoPing.exe hook <agent>`)

Pipe JSON matching the generic schema to `NekoPing.exe hook generic`:

```json
{
  "agent": "Cursor",
  "kind": "completed",
  "project": "web-app",
  "title": "Build Finished",
  "body": "All checks green"
}
```

Add your agent's Windows process name to `TargetProcesses` and taskbar button title prefix to `TaskbarButtonNames` in `%USERPROFILE%\.neko-ping\config.json` so click-to-focus, foreground silence, follow-app standby, and taskbar badge overlay work seamlessly.
