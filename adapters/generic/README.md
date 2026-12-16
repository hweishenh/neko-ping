# Codex / Cursor / Custom AI Agents Adapter

Any AI coding agent or CLI that supports post-turn hooks or shell commands can talk to NekoPing directly through the unified CLI or `hook generic` stdin JSON protocol:

## Option 1: One-Line CLI Trigger

```powershell
"%LOCALAPPDATA%\NekoPing\NekoPing.exe" notify --agent "Codex" --kind completed --project "my-app" --title "Task Finished" --body "All unit tests passed."
```

Kinds supported:
- `completed` (blue badge, silent by default)
- `input` (blue badge, system prompt sound)
- `error` (purple badge, system alert sound)

## Option 2: Generic Stdin JSON (`hook generic`)

Pipe JSON matching the schema below into `NekoPing.exe hook generic`:

```json
{
  "agent": "Cursor",
  "kind": "input",
  "project": "my-app",
  "title": "Approval Needed",
  "body": "Waiting for command confirmation"
}
```
