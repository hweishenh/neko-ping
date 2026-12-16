# NekoPing · 星空猫娘 AI 编程桌宠与角标提醒器

<p align="center">
  <strong>专为 Google Antigravity、Claude Code、Codex、Cursor 打造的轻量级开源 Windows 动态桌宠与未读角标伴侣——即使你彻底关闭了 Windows 全局系统通知，也绝不错过任何一条需要输入、审批或报错的 AI 任务。</strong>
</p>

<p align="center">
  <a href="README.md">English README</a> ·
  <a href="docs/SKINS.md">自制动态皮肤教程</a> ·
  <a href="docs/ADAPTERS.md">多 Agent 适配指南</a> ·
  <a href="CONTRIBUTING.md">参与贡献</a>
</p>

<p align="center">
  <img src="docs/screenshots/neko-animations-showcase.gif" alt="NekoPing 17 套全动态星光猫娘实机展示" width="780" />
</p>

---

## 为什么做 NekoPing？

很多开发者为了不被弹窗打扰，会把 **Windows 11 全局通知彻底关掉（`ToastEnabled = 0`）**；但这样在让 Antigravity / Claude Code / Codex 跑长任务时，经常不知道它什么时候完成、什么时候卡在权限审批，或者什么时候报错了。

**NekoPing** 用一个仅 **~230 KB、零 SDK、无 WebView 内存负担** 的原生 WPF 桌宠彻底解决这个问题，并融合 `VPet` / `Shimeji` / `BongoCat` 精髓与高定星光美学，让桌宠真正像一个鲜活有趣的伙伴陪在桌角：

- **关掉 Windows 通知照样稳收提醒** — 完全不依赖系统 Toast 通知；需要输入/报错时自动播放 Windows 原生系统提示音，任务完成默认安静提醒不打扰。
- **17/17 全员原创丝滑动态形态（240px 超清）** — 涵盖 `打盹待机`、`AI 敲码打工`、`敬礼交给我`、`举喜报横幅`、`一切正常？`、`证件照`、`超可爱完成`、`调皮搞定`、`问号待输入`、`慌张报错`、`炸毛报错`、`喝茶摸鱼`、`任务栏漫步`、`拎起晃悠`、`梳头陪伴`、`草帽度假`、`犯困哈欠` 共 17 套画风 100% 统一的透明帧动画精灵表，内置 4 槽位按需懒加载 LRU 缓存；隐藏/全屏/待机时自动停表，**空闲 CPU 接近 0%**。
- **星光樱璃气泡 + 拟真情感对话大脑 + 生物钟关怀** — 点击穿透式「星光樱璃」磨砂气泡，搭载跟随显示器原生刷新率（60~165Hz VSync）的柔墨逐字渐显引擎与幼圆圆润字体；具备短期情绪记忆（感知轻戳/双击突袭/三连炸毛/刚哄好又偷袭/正在干什么），并结合系统真实时间提供早午晚饭、下午茶、睡前、深夜护眼及 48 分钟喝水提醒。
- **桌面猫娘 + 底部任务栏图标 + 系统托盘三端数字角标** — 普通待处理为**蓝色圆圈 + 白色数字（`#2563EB`）**，有报错时自动切换为**紫色圆圈 + 白色数字（`#9333EA`）**；零注入 `UIAutomation` 精准叠加在底部任务栏 Antigravity 图标右上角。
- **VPet / Shimeji 级桌面物理与自主巡逻** — 拖拽时自动进入「拎起晃悠」动态并带鼠标速度钟摆倾斜，松手顺滑惯性滑行与柔和贴边；空闲时偶尔沿任务栏小步溜达（自动避让鼠标指针，绝不挡你操作）并触发喝茶摸鱼彩蛋，右键随时可开关。
- **隐私优先的 BongoCat 敲键盘节奏联动** — 你敲代码时猫娘跟着轻快节拍弹跳并一起哒哒哒打字！**严格隐私底线**：底层仅读取击键时间戳，**绝不读取、不记录、不上传任何按键内容或键码**（代码 100% 开源可审计）。
- **停稳防误触 Bento 悬停窗（双组真实配额 + 活跃对话 + 磨砂樱紫上下文环）** — 内缩核心命中区 + 速度感知停稳检测（约 0.42 秒，鼠标划过绝不误弹，点击看台词期间也不会打断）；直连官方 `agy` CLI 实时展示 **Gemini / Claude & GPT 双组每周与 5 小时剩余额度及重置倒计时**，自动过滤后台子智能体仅显示真实活跃对话，并配有**磨砂微透轨道 + 樱粉→薰衣草渐变（`#F4B8E4 → #A78BFA`）**的精致上下文环。
- **5 级左键摸头互动状态机 + 氛围粒子特效** — 单击/双击/三连点解锁 5 级情绪递进与玩梗台词（炸毛后再点即刻哄回无冷却等待），伴随 `Zzz` / 代码星屑 / 爱心 / 星光 / 怒气粒子特效。
- **零打扰智能守护** — 全屏游戏/看片自动隐身（默认开启，检测任务栏消失/独占全屏），支持**跟随反重力启停**（关闭反重力自动静默休眠、打开自动唤醒），以及**单击系统托盘图标一键召唤猫娘**。
- **自带开源视频转皮肤工具 (`tools/video2skin.py`)** — 任意 **Google Flow / Veo / Runway / Kling** 绿幕视频一条命令自动抠图、去绿边、防抖对齐，打包成 NekoPing 透明动态精灵表皮肤！

---

## 界面预览

| 黑曜石高定控制面板（17 套全动态形态 · S/M/L/XL） | Bento 实时配额与磨砂樱紫上下文环浮窗 |
| :---: | :---: |
| ![控制面板](docs/screenshots/preview-panel.png) | ![悬停状态窗](docs/screenshots/preview-hover.png) |

| 待输入蓝色角标 · 星光樱璃气泡 | 报错紫色角标 · 「一切正常？」玩梗形态 |
| :---: | :---: |
| ![蓝色角标](docs/screenshots/preview-blue-input.png) | ![紫色角标](docs/screenshots/preview-purple-error.png) |

---

## 快速上手（Windows 10 / 11 · 零 SDK 一键编译）

无需安装 Visual Studio、.NET SDK 或 Node.js，直接调用 Windows 自带 `.NET Framework 4.x csc.exe` 一键编译运行：

```powershell
# 1. 克隆仓库
git clone https://github.com/hweishenh/neko-ping.git
cd neko-ping

# 2. 自动编译 NekoPing.exe (~200 KB) + 安装 Antigravity 插件钩子 + 启动后台守护
powershell -ExecutionPolicy Bypass -File .\scripts\install-antigravity.ps1
```

### 开启悬停窗真实额度显示（可选）

安装官方 Antigravity CLI（`agy`）后自动共享你当前 Antigravity 客户端登录态，无需再次登录：

```powershell
# PowerShell 5.1 兼容安全安装命令
curl.exe -fsSL https://antigravity.google/cli/install.ps1 -o "$env:TEMP\install-agy.ps1"
powershell -ExecutionPolicy Bypass -File "$env:TEMP\install-agy.ps1"
```

---

## 交互速查表

| 操作 | 效果 |
| :--- | :--- |
| **鼠标停稳在猫娘身上** | 停稳约 0.42 秒打开 Bento 浮窗：双组剩余额度 + 活跃对话列表 + 磨砂樱紫上下文环（划过不误弹） |
| **左键单击 / 连点猫娘** | 5 级摸头互动状态机 + 星光樱璃 VSync 柔墨气泡与短期情绪记忆（炸毛后再点立刻哄回） |
| **按住拖拽并轻甩猫娘** | 触发「拎起晃悠」动画 + 钟摆倾斜，松手带惯性回弹并柔顺吸附屏幕边缘 |
| **中键点击猫娘** | 快速轮换全部 17 种动态形态 |
| **右键猫娘 / 托盘图标** | 打开黑曜石高定控制面板（三段 Tab：17 形态与 S/M/L/XL 尺寸 · 互动体验 · 提醒与系统） |
| **左键单击 Windows 托盘图标** | 直接在桌面唤醒并召唤猫娘到最前 |

---

## 一键把 Google Flow 视频做成自己的动态皮肤

仓库自带开源工具 [tools/video2skin.py](tools/video2skin.py)，支持把任意绿幕（`#00FF00`）视频一键转换成无绿边透明精灵表：

```bash
pip install opencv-python pillow numpy scipy

python tools/video2skin.py video \
  --input my_sleep.mp4 \
  --output skins/my-skin/sheets/sleep.sheet.png \
  --thumb skins/my-skin/expressions/sleep.png \
  --size 192 --frames 16 --fps 9 --cols 4 --pingpong
```

完整皮肤规范与多 Agent 适配指南请参见 [docs/SKINS.md](docs/SKINS.md) 与 [docs/ADAPTERS.md](docs/ADAPTERS.md)。

---

## 开源协议

MIT License — 详见 [LICENSE](LICENSE)。
