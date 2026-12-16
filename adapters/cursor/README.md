# Cursor Adapter for NekoPing

Connect **Cursor** hooks (`.cursor/hooks.json` or user hooks) to NekoPing so your desktop catgirl animates when Cursor is coding, needs approval, or finishes a turn:

```json
{
  "version": 1,
  "hooks": {
    "stop": [
      {
        "command": "\"%LOCALAPPDATA%\\NekoPing\\NekoPing.exe\" notify --agent Cursor --kind completed --title \"Cursor Finished\" --body \"Ready for your review\""
      }
    ]
  }
}
```

To enable taskbar badge overlay & auto-clear when returning to Cursor, add `"Cursor"` to `TargetProcesses` and `TaskbarButtonNames` in `%USERPROFILE%\.neko-ping\config.json`.
