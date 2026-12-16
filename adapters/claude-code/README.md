# Claude Code Adapter

NekoPing ships with a built-in `claude-code` hook parser (`NekoPing.exe hook claude-code`).

1. Merge `settings.hooks.example.json` into `%USERPROFILE%\.claude\settings.json`.
2. Add your terminal/IDE process name (for example `"WindowsTerminal"` or `"Code"`) to `TargetProcesses` and `TaskbarButtonNames` in `%USERPROFILE%\.neko-ping\config.json`.
