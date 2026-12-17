# NekoPing

<p align="center">
  <strong>An ultra-lightweight (~245 KB), expressive, open-source AI Desktop Pet &amp; Coding Companion for Windows — bringing 17 live animated forms, lifelike chat &amp; circadian care, BongoCat keyboard rhythm with cozy key-tap audio, desktop physics, and a real-time Antigravity HUD right to your desktop.</strong>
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

## Meet NekoPing

**NekoPing** is a zero-SDK, zero-WebView native Windows WPF desktop pet built for developers and AI creators who want a genuinely alive, aesthetic, and unobtrusive companion while coding with **Google Antigravity**, Claude Code, Codex, or Cursor.

Instead of a heavy Electron widget, NekoPing packs a full desktop-pet engine, interactive companion brain, tactile typing accompaniment, and live AI agent dashboard into a single **~245 KB** executable (**~0% idle CPU**):

### Core Desktop Pet & Companion Highlights

- **17/17 Live Animated Forms & Shuffle-Bag Form Director** — Every single form (`Idle Sleep`, `AI Coding`, `Salute "Leave It To Me"`, `Good News Banner`, `"All Fine?" Error Meme`, `ID Portrait`, `Completed`, `Playful Done`, `Input Needed`, `Startled`, `Error / Angry`, `Idle Tea`, `Taskbar Roam`, `Drag Physics`, `Hair Brush`, `Summer Hat`, `Sleepy Yawn`) is a smooth `240px` transparent sprite-sheet animation with lazy 4-slot LRU caching and anti-repeat Shuffle-Bag scheduling so all 17 poses naturally rotate throughout your day.
- **Emotionally Continuous Brain & Starlight Sakura Glass Speech Balloon** — Click-through (`WS_EX_TRANSPARENT`) frosted porcelain-sakura balloon featuring a 60–165Hz VSync soft-ink reveal engine, twin four-point starlight crystal badge, short-term emotional memory (reacting to gentle pokes, double-taps, rapid combos, calming, dragging, and AI events), and local circadian reminders (breakfast, lunch, afternoon tea, dinner, bedtime, late-night care, and 48-minute hydration nudges).
- **5-Stage Interactive Petting State Machine & Ambient Particles** — Single-click, double-tap, or rapid-click to tease her across 5 expressive stages (`calm → portrait → cheerful → flustered → bristled angry → click again to calm right back`), accompanied by floating `Zzz`, code sparks, love hearts, stars, and anger marks.
- **VPet / Shimeji Physics & Autonomous Taskbar Roaming** — Pick her up to trigger the dangling drag animation with velocity-based pendulum tilt, toss or release with smooth inertia glide & soft edge snap, and watch her occasionally stroll along your taskbar (actively dodging your cursor!) or pause for cozy idle routines like sipping tea, combing her hair, or putting on her summer hat.
- **BongoCat Keyboard Rhythm + Cozy Key-Tap Sound** — Types and bounces alongside you as you code, paired with an optional ultra-low-latency synthesized soft wooden/creamy key-tap sound (toggleable with a smooth **0–100% volume slider** inside **Reminders & System**, softly tuned to 26% by default). **Strict privacy guarantee:** reads *only* key-down timestamps and never inspects, logs, or stores any virtual key codes or typed text.
- **Live Antigravity Bento HUD (Quota + Active Conversations + Frosted Context Ring)** — Stationary dwell hover (~420ms rest inside core hitbox so sweeping across never misfires) reveals an Obsidian/Porcelain Glass Bento card with live **Antigravity Dual-Group Quota** (via official `agy` CLI with disk cache + boot/VPN auto-recovery), subagent-filtered active conversations with real titles, one-click jump/approval actions, and a **frosted sakura-to-lavender gradient (`#F4B8E4 → #A78BFA`)** context-window ring.
- **Notification-Free Task Badges & Zero-Distraction Automation** — Still works seamlessly even when **Windows Notifications are completely turned OFF (`ToastEnabled = 0`)**: crisp white digits inside **Blue (`#2563EB`)** / **Purple (`#9333EA`)** badges on the mascot, Windows taskbar icon (`UIAutomation`, zero DLL injection), and tray icon, plus native WAV alerts, automatic stealth in fullscreen games/movies, optional **Follow Antigravity Lifecycle**, and single-click tray summon.
- **Open-Source Video-to-Skin Pipeline (`tools/video2skin.py`)** — Convert any green-screen clip from **Google Flow / Veo / Runway / Kling** into a zero-halo transparent NekoPing animated sprite sheet in one command.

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

# 2. Build NekoPing.exe (~245 KB) + install Antigravity plugin hooks + start daemon
powershell -ExecutionPolicy Bypass -File .\scripts\install-antigravity.ps1
```

### Enable Live Antigravity Quota in Hover Card (Optional)

Install the official Antigravity CLI (`agy`) so NekoPing can display your real weekly & 5-hour quota buckets (shares your existing Antigravity Desktop login automatically, with built-in disk caching & boot/VPN network auto-recovery):

```powershell
# PowerShell 5.1+ safe official install
curl.exe -fsSL https://antigravity.google/cli/install.ps1 -o "$env:TEMP\install-agy.ps1"
powershell -ExecutionPolicy Bypass -File "$env:TEMP\install-agy.ps1"
```

---

## Controls Cheat Sheet

| Action | Behavior |
| :--- | :--- |
| **Hover & pause on catgirl** | Opens Obsidian Glass Bento HUD (dual-group quota + active conversations + sakura-lavender context ring); drive-by cursor sweeps won't misfire |
| **Left-click / rapid-click** | 5-stage petting & teasing state machine with VSync Starlight Sakura Glass speech bubbles & emotional memory |
| **Drag & release catgirl** | Dangle animation + pendulum tilt + inertia coasting & soft edge snap |
| **Middle-click catgirl** | Cycle through all 17 animated forms |
| **Right-click catgirl / tray** | Open Obsidian Glass Control Panel (3 tabs: 17 Forms & S/M/L/XL Size, Interactions, Reminders & System incl. typing sound toggle & volume slider) |
| **Left-click Windows tray icon** | Immediately wake & summon the catgirl on screen |

---

## Architecture

```text
neko-ping/
├── src/NekoPing/               # Zero-SDK C# 5 / WPF native Windows app (~245 KB)
│   ├── SpriteAnimator.cs       # Pre-sliced CroppedBitmap sprite-sheet player (loop / pingpong)
│   ├── ParticleOverlay.cs      # Zero-HWND vector particle canvas (Zzz, sparks, hearts, stars)
│   ├── PhysicsController.cs    # Drag pendulum, inertia bounce & cursor-avoiding taskbar roam
│   ├── KeyboardRhythmHook.cs   # Privacy-first BongoCat beat listener (timestamps only)
│   ├── SoundPlayerService.cs   # Native alert WAVs + polyphonic low-latency cozy key-tap synth
│   ├── SpeechBalloonWindow.cs  # Click-through VSync soft-ink Starlight Sakura Glass balloon
│   ├── DialogueBrain.cs        # Emotionally continuous chat & circadian life-clock engine
│   ├── MascotWindow.cs         # Frameless WS_EX_NOACTIVATE desktop pet + unread badge
│   ├── HoverStatusWindow.cs    # Obsidian Glass Bento quota + active conversations + context ring
│   ├── MenuPopupWindow.cs      # Obsidian/Porcelain Glass 3-tab control panel + volume slider
│   ├── TaskbarBadgeOverlay.cs  # Zero-injection UIAutomation taskbar button badge overlay
│   ├── AntigravityClient.cs    # Official agy CLI quota (cached + auto-recovery) & live sessions
│   └── AppController.cs        # Shuffle-Bag form director, IPC server, fullscreen & lifecycle
├── skins/antigravity-neko/     # Bundled Starlight Neko animated skin (17 HD sprite sheets)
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

## Credits & Character Attribution

- **Original Character Design Source:** Bilibili creator **ZipzipPipe** (`B站 ZipzipPipe`)
- **Derivative Fan-Art Inspiration:** **在喝奶茶** (who kindly granted permission for non-commercial open-source adaptation with attribution to the original creator `ZipzipPipe`)

> The bundled `skins/antigravity-neko/` animated sprite assets are non-commercial fan-art / derivative adaptations inspired by the above creators. Please keep original creator attribution (`B站 ZipzipPipe`) when redistributing or showcasing the bundled skin, or swap in your own custom skin via `skins/`.

---

## License

Source code is licensed under the **MIT License** — see [LICENSE](LICENSE). Bundled character fan-art assets remain attributed to their original creator as noted in [Credits & Character Attribution](#credits--character-attribution).
