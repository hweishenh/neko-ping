# Creating Custom Animated & Static Skins

NekoPing automatically discovers skin packs inside:
- `%USERPROFILE%\.neko-ping\skins\<skin-id>\` (user skins)
- `skins\<skin-id>\` (bundled skins)

You can switch skins live from the right-click Starlight Control Panel without restarting!

---

## 1. Quickest Way: Turn Any Green-Screen Video into an Animated Skin (`tools/video2skin.py`)

Have a chroma-key green-screen (`#00FF00`) video generated with **Google Flow / Veo / Runway / Kling** (or exported from Live2D / Spine / Blender)? Convert it into a zero-halo transparent NekoPing sprite sheet in one command:

```bash
pip install opencv-python pillow numpy scipy

# Convert a green-screen video into a 16-frame 4x4 transparent sprite sheet + thumbnail
python tools/video2skin.py video \
  --input sleep.mp4 \
  --output skins/my-skin/sheets/sleep.sheet.png \
  --thumb skins/my-skin/expressions/sleep.png \
  --size 192 --frames 16 --fps 9 --cols 4 --start 0.3 --duration 2.4 --pingpong

# Or extract a single transparent 256x256 PNG sprite from a green-screen keyframe image
python tools/video2skin.py image \
  --input working.jpg \
  --output skins/my-skin/expressions/working.png \
  --size 256
```

**Tip for best AI video results (Live2D / VPet rule):** Ask the video model for **subtle, face-locked micro-motion** on a flat `#00FF00` background with a locked static camera (`breathing, blinking, swaying hair tips & tail`), rather than exaggerated limb or facial deformation. NekoPing's native WPF physics engine handles drag pendulum, bounce, shake, and walking locomotion cleanly!

---

## 2. Skin Folder Structure

```text
%USERPROFILE%\.neko-ping\skins\my-custom-neko\
├── skin.json
├── idle.png                  # Fallback static sprites (256x256 transparent PNG)
├── done.png
├── input.png
├── error.png
├── expressions/              # Static thumbnails & optional static-only expressions
│   ├── sleep.png
│   ├── working.png
│   ├── kawaii.png
│   ├── question.png
│   ├── angry.png
│   ├── walk.png
│   ├── drag.png
│   └── tea.png
└── sheets/                   # Optional animated PNG sprite sheets (grid layout)
    ├── sleep.sheet.png
    ├── working.sheet.png
    ├── kawaii.sheet.png
    ├── question.sheet.png
    ├── angry.sheet.png
    ├── walk.sheet.png
    ├── drag.sheet.png
    └── tea.sheet.png
```

---

## 3. `skin.json` Schema (v2 — Cross-Platform Standard)

Every expression can be **either static** (omit `sheet`) **or animated** (specify `sheet`, `frameCount`, `columns`, `fps`, and `loopMode`):

```json
{
  "id": "my-custom-neko",
  "name": "My Custom Neko",
  "displayNameZh": "我的自定义动态猫娘",
  "author": "YourName",
  "version": "2.0.0",
  "sprites": {
    "idle": "expressions/sleep.png",
    "working": "expressions/working.png",
    "done": "expressions/kawaii.png",
    "input": "expressions/question.png",
    "error": "expressions/angry.png"
  },
  "expressions": [
    {
      "id": "sleep",
      "label": "打盹待机",
      "role": "idle",
      "file": "expressions/sleep.png",
      "sheet": "sheets/sleep.sheet.png",
      "frameCount": 16,
      "columns": 4,
      "fps": 9,
      "loopMode": "pingpong"
    },
    {
      "id": "working",
      "label": "AI敲码打工",
      "role": "working",
      "file": "expressions/working.png",
      "sheet": "sheets/working.sheet.png",
      "frameCount": 16,
      "columns": 4,
      "fps": 12,
      "loopMode": "pingpong"
    }
  ]
}
```

### Special Built-In Expression IDs
NekoPing automatically hooks these IDs into desktop-pet behaviors when present:
- `sleep` — Default calm standby (`Zzz` ambient particles)
- `working` — Automatically activated when your AI agent starts a turn (`turn_start`) or during BongoCat typing rhythm (code spark particles)
- `walk` — Used during autonomous taskbar roaming (automatically horizontally flipped when walking left; draw native sprite facing right)
- `drag` — Used while dragging the mascot across the desktop (with pendulum tilt physics)
- `tea` — Used as a cozy random idle easter egg (curling steam particles)
- `kawaii` / `ok` / `tongue` / `question` / `panic` / `angry` — Hooked into completed/input/error scenes and the 5-stage left-click petting state machine
