# NekoPing

<p align="center">
  <strong>A lightweight, animated open-source Windows desktop pet &amp; unread-badge companion for Google Antigravity, Claude Code, Codex, and Cursor — works even when Windows global notifications are turned OFF.</strong>
</p>

<p align="center">
  <a href="README.zh-CN.md">简体中文文档</a> ·
  <a href="docs/SKINS.md">Custom Animated Skins</a> ·
  <a href="docs/ADAPTERS.md">Agent Adapters</a> ·
  <a href="CONTRIBUTING.md">Contributing</a>
</p>

<p align="center">
  <img src="docs/screenshots/neko-animations-showcase.gif" alt="NekoPing 17 Live Animated Starlight Neko Forms" width="780" />
</p>

---

## Why NekoPing?

Many developers keep **Windows Notifications turned completely off** (`ToastEnabled = 0`) to avoid constant desktop spam — which means you miss when your AI coding agent finishes a long task, waits for permission approval, or hits an error.

**NekoPing** solves this with a silky-smooth, zero-bloat (~230 KB) native Windows companion that bypasses Windows Notification Center completely while bringing your desktop to life with VPet / Shimeji / BongoCat-inspired animations, physics, and genuine lifelike personality:

- **Works with Windows Notifications OFF** — Never relies on Windows Toast notifications; plays native Windows system alert WAVs on Input/Error while keeping Completed quiet by default.
- **Native Animated Sprite-Sheet Engine (17/17 Live Forms)** — Every single one of the 17 forms (`Idle Sleep`, `AI Coding`, `Salute "Leave It To Me"`, `Good News Banner`, `"All Fine?" Error Meme`, `ID Portrait`, `Completed`, `Playful Done`, `Input Needed`, `Startled`, `Error / Angry`, `Idle Tea`, `Taskbar Roam`, `Drag Physics`, `Hair Brush`, `Summer Hat`, `Sleepy Yawn`) is a 100% original `240px` HD transparent sprite-sheet animation with lazy 4-slot LRU caching. Automatically suspends frame timers when hidden or in fullscreen (**~0% idle CPU**).
- **Lifelike Companion Brain & Starlight Sakura Glass Speech Balloon** — Click-through (`WS_EX_TRANSPARENT`) frosted porcelain-sakura speech bubble with a 60–165Hz VSync soft-ink reveal engine, twin four-point starlight crystal badge, real local circadian care (breakfast, lunch, afternoon tea, dinner, bedtime, late-night care, and 48-min hydration nudges), and short-term emotional memory reacting to single pokes, rapid combos, calming, dragging, and AI events.
- **Unread Circle Badges (Mascot + Taskbar + Tray)** — Crisp white digits inside a **Blue (`#2563EB`)** badge normally, automatically turning **Purple (`#9333EA`)** whenever any error needs attention. Zero DLL injection (`UIAutomation` overlay on the Windows taskbar button).
- **VPet / Shimeji Physics & Taskbar Roaming** — Pick up and drag her with live pendulum tilt + dangling animation, release with smooth inertia glide & soft edge bounce, enjoy click squash-and-stretch, and watch her gently stroll along your taskbar (actively avoiding your mouse cursor!).
- **Privacy-First BongoCat Keyboard Rhythm** — Optional ultra-lightweight beat listener makes her bounce & type alongside you as you code. **Strict privacy guarantee:** inspects *only* key-down timestamps and never reads, logs, or stores any virtual key codes or typed text.
- **Anti-Accidental Bento Hover Dashboard (Quota + Active Conversations + Frosted Context Ring)** — Velocity-aware stationary dwell detection (~420ms rest inside core hitbox so sweeping across never misfires!) opens an Obsidian/Porcelain Glass Bento card showing live **Antigravity Dual-Group Quota** (via official `agy` CLI: weekly + 5-hour remaining % & reset countdown), subagent-filtered active Antigravity conversations with real generated titles, one-click jump/approval actions, and a **frosted sakura-to-lavender gradient (`#F4B8E4 → #A78BFA`)** context usage ring.
- **5-Stage Interactive Petting State Machine** — Left-click or combo-click to pet & tease her across 5 escalating moods (calm → portrait → cheerful → flustered → bristled angry → click again to calm right back) with live speech reactions and ambient starlight particles (`Zzz`, code sparks, hearts, stars, anger marks).
- **Zero-Distraction Automation** — Automatically hides during fullscreen games, movies, or F11 (`AutoHideInFullscreen` ON by default), optional **Follow Antigravity Lifecycle** (sleeps into silent standby when Antigravity closes, wakes automatically when it opens), and **single-click tray icon summon**.
- **Built-In Open-Source Skin Creator (`tools/video2skin.py`)** — Turn any green-screen video from **Google Flow / Veo / Runway / Kling** into a zero-halo transparent NekoPing sprite sheet in one command!

---

## Screenshots

| Obsidian Glass Control Panel (17 Live Forms + S/M/L/XL) | Bento Quota & Frosted Sakura-Lavender Context Ring |
| :---: | :---: |
| ![Control Panel](docs/screenshots/preview-panel.png) | ![Hover Status Card](docs/screenshots/preview-hover.png) |

| Blue Input Badge + Starlight Sakura Balloon | Purple Error Badge + "All Fine?" Meme Pose |
| :---: | :---: |
| ![Blue Input Badge](docs/screenshots/preview-blue-input.png) | ![Purple Error Badge](docs/screenshots/preview-purple-error.png) |

---

## Quick Start (Windows 10 / 11 — Zero SDK Required)

NekoPing compiles directly using Windows' built-in `.NET Framework 4.x csc.exe` — no Visual Studio, no .NET SDK, no Node.js, no WebView2 bloat!

```powershell
# 1. Clone the repository
git clone https://github.com/hweishenh/neko-ping.git
cd neko-ping

# 2. Build NekoPing.exe (~200 KB) + install Antigravity plugin hooks + start daemon
powershell -ExecutionPolicy Bypass -File .\scripts\install-antigravity.ps1
```

### Enable Live Antigravity Quota in Hover Card (Optional)

Install the official Antigravity CLI (`agy`) so NekoPing can display your real weekly & 5-hour quota buckets (shares your existing Antigravity Desktop login automatically):

```powershell
# PowerShell 5.1+ safe official install
curl.exe -fsSL https://antigravity.google/cli/install.ps1 -o "$env:TEMP\install-agy.ps1"
powershell -ExecutionPolicy Bypass -File "$env:TEMP\install-agy.ps1"
```

---

## Controls Cheat Sheet

| Action | Behavior |
| :--- | :--- |
| **Hover & pause on catgirl** | Opens Obsidian Glass Bento dashboard (dual-group quota + active conversations + sakura-lavender context ring); drive-by cursor sweeps won't misfire |
| **Left-click / rapid-click** | 5-stage petting & teasing state machine with VSync Starlight Sakura Glass speech bubbles & emotional memory |
| **Drag & release catgirl** | Dangle animation + pendulum tilt + inertia coasting & soft edge snap |
| **Middle-click catgirl** | Cycle through all 17 animated expressions |
| **Right-click catgirl / tray** | Open Obsidian Glass Control Panel (3 tabs: 17 Forms & S/M/L/XL Size, Interactions, Reminders & System) |
| **Left-click Windows tray icon** | Immediately wake & summon the catgirl on screen |

---

## Architecture

```text
neko-ping/
├── src/NekoPing/               # Zero-SDK C# 5 / WPF native Windows app (~230 KB)
│   ├── SpriteAnimator.cs       # Pre-sliced CroppedBitmap sprite-sheet player (loop / pingpong)
│   ├── ParticleOverlay.cs      # Zero-HWND vector particle canvas (Zzz, sparks, hearts, stars)
│   ├── PhysicsController.cs    # Drag pendulum, inertia bounce & cursor-avoiding taskbar roam
│   ├── KeyboardRhythmHook.cs   # Privacy-first BongoCat beat listener (timestamps only)
│   ├── SpeechBalloonWindow.cs  # Click-through VSync soft-ink Starlight Sakura Glass balloon
│   ├── DialogueBrain.cs        # Emotionally continuous chat & circadian life-clock engine
│   ├── MascotWindow.cs         # Frameless WS_EX_NOACTIVATE desktop pet + unread badge
│   ├── HoverStatusWindow.cs    # Obsidian Glass Bento quota + active conversations + context ring
│   ├── MenuPopupWindow.cs      # Obsidian/Porcelain Glass 3-tab control panel
│   ├── TaskbarBadgeOverlay.cs  # Zero-injection UIAutomation taskbar button badge overlay
│   ├── AntigravityClient.cs    # Official agy CLI quota + subagent-filtered sessions + context
│   └── AppController.cs        # State machine, IPC server, fullscreen & lifecycle watchers
├── skins/antigravity-neko/     # 100% original Starlight Neko skin (17 HD animated sheets)
├── tools/video2skin.py         # Open-source chroma-key video/image -> transparent sprite sheet CLI
├── adapters/                   # Ready-to-use adapters for Antigravity, Claude Code, Codex, Cursor, Generic
└── scripts/                    # Zero-SDK build, install, and uninstall PowerShell scripts
```

---

## Create Your Own Animated Skin

Generate any green-screen character video (e.g. with Google Flow / Veo / Runway / Kling) and convert it into a NekoPing sprite sheet with `tools/video2skin.py`:

```bash
python tools/video2skin.py video -i my_idle.mp4 -o my_skin/sheets/sleep.sheet.png --size 192 --frames 16 --fps 10 --cols 4 --pingpong
```

See [docs/SKINS.md](docs/SKINS.md) for the full `skin.json` v2 specification.

---

## License

MIT License — see [LICENSE](LICENSE).
