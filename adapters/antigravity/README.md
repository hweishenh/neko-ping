# Antigravity Adapter (Plugin)

This adapter packages NekoPing as a native **Google Antigravity** plugin (`plugin.json` + `hooks.json`).

## Triggered Events

| Antigravity Hook | Condition | NekoPing Event | Badge Color | Sound |
| :--- | :--- | :--- | :--- | :--- |
| `Stop` | `NO_TOOL_CALL` / normal finish | `completed` | Blue (`#2563EB`) | Silent (default) |
| `Stop` | `ERROR` or non-empty `error` | `error` | Purple (`#9333EA`) | Windows System Alert |
| `Stop` | `MAX_INVOCATIONS` / budget cap | `input` | Blue (`#2563EB`) | Windows System Prompt |
| `Stop` | `USER_CANCELED` | *(ignored)* | — | — |
| `PreToolUse` | `ask_question` | `input` | Blue (`#2563EB`) | Windows System Prompt |
| `PreToolUse` | `write_file` / `edit_file` with `ArtifactMetadata.RequestFeedback == true` | `input` | Blue (`#2563EB`) | Windows System Prompt |

## Installation

Run from the repository root:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\install-antigravity.ps1
```
