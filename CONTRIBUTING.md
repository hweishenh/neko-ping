# Contributing to NekoPing

Contributions are warmly welcome! Especially:

- **New AI Agent Adapters** (`adapters/<agent>/` + optional parser in `src/NekoPing/HookParser.cs`)
- **Original / CC0 / MIT Mascot Skin Packs** (`skins/<skin-id>/`)
- **Windows multi-monitor / taskbar edge-case improvements**

## Local Development (Zero SDK Needed)

On any Windows 10/11 machine:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1
```

Please keep C# source files compatible with the built-in Windows `.NET Framework 4.x csc.exe` compiler (C# 5 syntax) so anyone can build from source in 1 second without installing Visual Studio or a .NET SDK.
