# NekoPing · 星空猫娘 AI 互动桌宠与桌面伴侣

<p align="center">
  <strong>专为 Windows 开发者与 AI 创作者打造的轻量级开源动态桌宠（仅 ~245 KB，零 SDK / 无 WebView 负担）——集 17 套全动态星光猫娘形态、拟真情感对话与生物钟关怀、BongoCat 敲键盘节奏与柔和木质打字伴奏、桌面物理自主巡逻、Antigravity 实时配额与上下文浮窗，以及免系统通知的智能任务提醒于一身。</strong>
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

## 这是一个怎样的桌宠？

**NekoPing** 最初是为了在关闭 Windows 通知时不错过 AI 任务状态而诞生，如今已经成长为一个**兼具高定审美、鲜活灵性与超低资源占用（空闲 CPU 接近 0%）**的原生 Windows AI 互动桌宠与桌面伴侣，深度适配 **Google Antigravity**，同时支持扩展至 Claude Code、Codex、Cursor 等任意工具：

### 核心桌宠与互动体验

- **17/17 全动态形态 + 防重复 Shuffle-Bag 形态导演** — 内置 `打盹待机`、`AI 敲码打工`、`敬礼交给我`、`举喜报横幅`、`一切正常？`、`证件照`、`超可爱完成`、`调皮搞定`、`问号待输入`、`慌张报错`、`炸毛报错`、`喝茶摸鱼`、`任务栏漫步`、`拎起晃悠`、`梳头陪伴`、`草帽度假`、`犯困哈欠` 共 17 套 `240px` 透明帧动画精灵表；内置 4 槽位按需懒加载 LRU 缓存与「不重复洗牌袋」调度，让日常待机、哄好过渡、任务反馈与戳互动自然轮换全部形态，不再只反复停留在少数几个动作。
- **星光樱璃气泡 + 拟真情感大脑 + 生物钟关怀** — 点击穿透式「星光樱璃」磨砂气泡，搭载跟随显示器原生刷新率（60~165Hz VSync）的柔墨逐字渐显引擎与圆润幼圆字体；具备短期情绪记忆（感知轻戳/双击突袭/三连炸毛/刚哄好又偷袭/当前动作语境），并结合系统真实时间提供早午晚饭、下午茶、睡前、深夜护眼及 48 分钟喝水提醒。
- **5 级左键摸头互动状态机 + 氛围粒子特效** — 单击、双击或三连点解锁 5 级情绪递进与玩梗台词（炸毛后再点即刻哄回并自然衔接梳头/喝茶等顺毛动作），伴随 `Zzz`、代码星屑、爱心、星光与怒气粒子特效。
- **VPet / Shimeji 桌面物理与自主任务栏巡逻** — 按住拖拽进入「拎起晃悠」动态并带鼠标速度钟摆倾斜，松手带惯性滑行与柔和贴边；空闲时偶尔沿任务栏小步溜达（自动避让鼠标指针，绝不挡操作）并触发喝茶、梳头、草帽度假、犯困等日常彩蛋。
- **隐私优先的 BongoCat 敲键盘节奏 + 柔和打字伴奏音效** — 打字时猫娘跟着节拍轻快弹跳并一起哒哒哒敲码；支持可选的**低延迟柔和木质/奶油风打字伴奏音效**，可在右键「提醒与系统」中一键开关并支持 **0%~100% 音量条丝滑调节**（默认 26% 轻柔不吵）。**严格隐私底线**：底层仅读取击键时间戳，**绝不读取、不记录、不上传任何按键内容或键码**。
- **防误触 Bento 实时悬浮窗（双组配额 + 活跃对话 + 磨砂樱紫上下文环）** — 速度感知停稳检测（约 0.42 秒，鼠标划过绝不误弹，点击看台词期间也不会打断）；直连官方 `agy` CLI 实时展示 **Gemini / Claude & GPT 双组每周与 5 小时剩余额度及重置倒计时**（支持本地缓存与开机/切网自动重试恢复），自动过滤后台子智能体仅显示真实活跃对话，并配有**磨砂微透轨道 + 樱粉→薰衣草渐变（`#F4B8E4 → #A78BFA`）**的精致上下文环。
- **免系统通知的智能任务提醒与零打扰守护** — 即使彻底关闭 Windows 全局通知（`ToastEnabled = 0`），依然通过桌面猫娘 + 底部任务栏图标（零注入 `UIAutomation`）+ 托盘三端**蓝色/紫色未读角标**与原生提示音稳稳提醒；内置全屏游戏/看片自动隐身（默认开启）、可选**跟随反重力启停**及**单击托盘一键召唤**。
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

# 2. 自动编译 NekoPing.exe (~245 KB) + 安装 Antigravity 插件钩子 + 启动后台守护
powershell -ExecutionPolicy Bypass -File .\scripts\install-antigravity.ps1
```

### 开启悬停窗真实额度显示（可选）

安装官方 Antigravity CLI（`agy`）后自动共享你当前 Antigravity 客户端登录态（内置持久化缓存与开机/VPN 连接后自动恢复同步）：

```powershell
# PowerShell 5.1 兼容安全安装命令
curl.exe -fsSL https://antigravity.google/cli/install.ps1 -o "$env:TEMP\install-agy.ps1"
powershell -ExecutionPolicy Bypass -File "$env:TEMP\install-agy.ps1"
```

---

## 交互速查表

| 操作 | 效果 |
| :--- | :--- |
| **鼠标停稳在猫娘身上** | 停稳约 0.42 秒打开 Bento 浮窗：双组剩余额度 + 活跃对话列表 + 磨砂樱紫上下文环（划过不误弹，点击状态徽章可手动刷新） |
| **左键单击 / 连点猫娘** | 5 级摸头互动状态机 + 星光樱璃 VSync 柔墨气泡与短期情绪记忆（炸毛后再点立刻哄回） |
| **按住拖拽并轻甩猫娘** | 触发「拎起晃悠」动画 + 钟摆倾斜，松手带惯性回弹并柔顺吸附屏幕边缘 |
| **中键点击猫娘** | 快速轮换全部 17 种动态形态 |
| **右键猫娘 / 托盘图标** | 打开黑曜石高定控制面板（三段 Tab：17 形态与 S/M/L/XL 尺寸 · 互动体验 · 提醒与系统，含打字伴奏音效开关与音量调节） |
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

## 形象来源与致谢

- **原形象来源**：B 站 UP 主 **ZipzipPipe**
- **二创参考致谢**：**在喝奶茶**（已获允许用于非商业开源项目二创并按要求标注原形象来源）

> 本项目默认附带的 `skins/antigravity-neko/` 猫娘动画素材为基于上述创作者作品的非商业开源二创形态。二次分发或展示默认皮肤时请保留原形象来源标注（**B 站 ZipzipPipe**），也欢迎使用 `tools/video2skin.py` 替换为你的自定义皮肤。

---

## 开源协议

项目源代码采用 **MIT License** 开源（详见 [LICENSE](LICENSE)）；默认附带的猫娘二创形象素材归属与署名说明见上方[形象来源与致谢](#形象来源与致谢)。
