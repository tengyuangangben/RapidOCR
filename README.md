<!--
文件名: README.md
作 者: AI自动生成
创建时间: 2026-07-24（原始版本），2026-11-21 更新
功能描述: RapidOCR 轻量桌面 OCR 与翻译助手的项目主入口文档，说明项目简介、功能特性、
          技术架构、目录结构、启动使用、设置项、常见问题与维护规范
作用域: 指定项目（RapidOCR.Win）
依赖关系: .NET 8 SDK、Windows Forms、RapidOCR-json 离线引擎、模联平台网关、Inno Setup（打包）
-->

# RapidOCR 轻量桌面 OCR 与翻译助手

> 版本号：V1.6.1 &nbsp;|&nbsp; 作者：bobo &nbsp;|&nbsp; 平台：Windows 10/11（x64）

---

## 一、项目简介

RapidOCR 是一款**常驻系统托盘、离线优先**的轻量桌面工具。按下全局热键即可框选屏幕区域，调用本地 RapidOCR 引擎识别文字，并可将结果复制到剪贴板，或进一步完成**截图翻译、划词翻译、AI 解释**。

核心设计目标：

- **离线识别**：OCR 全程本地完成，无需上传图片。
- **轻量常驻**：无主窗口，仅托盘图标与右键菜单，资源占用低。
- **即截即用**：每个能力都有独立全局快捷键，互不干扰。
- **轻量 AI**：AI 问答只保存在内存，关闭窗口即清空，不写聊天记录。

### 功能特性

| 功能 | 默认快捷键 | 说明 |
| --- | --- | --- |
| 截图识别 | `Ctrl+Shift+A` | 框选屏幕区域 → 本地 OCR → 纯文本 + HTML 写入剪贴板 |
| 截图翻译 | `Ctrl+Shift+F` | 框选区域 → 本地 OCR → 平台翻译模型 → 翻译浮窗（可复制译文） |
| 划词翻译 | `Ctrl+Shift+D` | **先选中内容，再按快捷键**（或点击悬浮球「划」）直接翻译；优先读取真实选中文本，双击/三击/键盘选区均可 |
| AI 解释 | `Ctrl+Shift+E` | 有选中文字时解释选区，否则框选截图；图片或文字随问题发送，支持多轮追问 |
| AI 流式对话 | - | 气泡式对话界面，回复按 SSE 流式增量输出并实时渲染 Markdown，可中途停止 |
| 截图取消即停 | - | 系统截图按 Esc 取消后立即结束，不再等待超时，并保留原剪贴板内容 |
| 桌面悬浮球 | - | 默认仅显示圆形 R 球，悬停径向展开五个功能按钮；可拖动、位置记忆、可隐藏 |
| 翻译显示方式 | - | 支持「仅译文」与「原文对照」，原文对照按 OCR 行结构左右逐行对齐 |
| 翻译浮窗拖拽 | - | 浮窗可按住标题栏拖动，Esc、右上角 × 关闭 |
| 浮窗尺寸自适应 | - | 默认紧凑尺寸，结果返回后按内容自动调整宽高；支持拖动四边/四角手动缩放，内容未超出时隐藏滚动条 |
| AI Markdown 渲染 | - | 标题、粗体、列表、行内代码、代码块等以富文本展示，不再显示 Markdown 原文符号 |
| 排版保留 | - | 按识别框坐标聚类分行，输出纯文本 + HTML Format |
| 识别增强降级 | - | 识别行数不足时自动对原图/灰度增强图重试，取最优结果 |
| 独立快捷键 | - | 四个能力各自配置组合键，统一在「键侠专区」管理，保存时校验冲突与重复 |
| 键侠专区 | - | 集中配置所有功能的全局快捷键，后续新增功能统一扩展 |
| 翻译服务 | - | 默认模联平台 `POST /v1/translate`，可切换百度翻译、腾讯云机器翻译 TMT |
| 界面主题 | - | 支持跟随系统 / 浅色 / 深色，设置、翻译浮窗、AI 窗口、悬浮球与托盘菜单统一换肤 |
| 支持作者 | - | 独立页面展示收款码、支持文案与联系邮箱，支持复制邮箱与一键邮件联系 |
| AI 提供方 | - | 支持模联平台、自定义 OpenAI 兼容、自定义 Anthropic 兼容接口 |
| 多模态输入 | - | AI 解释会把截图以 base64 图片发送给支持视觉的模型 |
| 上下文控制 | - | 可配置单次会话上下文 token 上限，超出后自动裁剪最早追问 |
| 会话不落盘 | - | 聊天内容仅存内存，关闭 AI 窗口即清空 |
| 托盘常驻 | - | 右键菜单提供全部能力、设置与退出 |
| 缓存清理 / 开机自启 / 热键冲突校验 | - | 沿用原有能力 |

---

## 二、技术架构

### 技术栈

- **运行时**：.NET 8（`net8.0-windows`）
- **UI 框架**：Windows Forms（`NotifyIcon` 托盘 + 设置/翻译/AI 窗口）
- **OCR 引擎**：[RapidOCR-json](https://github.com/hiroi-sora/RapidOCR-json)（PaddleOCR PP-OCRv3/v4 ONNX 模型的命令行程序）
- **系统交互**：Win32 API（`RegisterHotKey` 全局热键、`WH_MOUSE_LL` 鼠标钩子、剪贴板序列号、`TaskbarCreated` 消息、GDI 区域截图）
- **网络访问**：`HttpClient` 直连平台 REST 接口，协议与 `asr-sdk-python` 保持一致
- **截图来源**：Windows 系统截图 `ms-screenclip:`，失败时降级到 `snippingtool.exe`；划词翻译直接抓取拖选区域
- **打包**：Inno Setup（`installer/rapidocr.iss` → `dist/RapidOCR-v{版本}-win-x64-Setup.exe`）

> 说明：`asr-sdk-python` 是对平台 REST 的 Python 封装。本项目为 C# 桌面程序，直接按同一协议调用 `/v1/translate` 与 `/v1/chat/completions`，能力等价且无需捆绑 Python 运行时。

### 运行流程

**截图识别（原有能力，行为保持不变）**

```
按下全局热键 / 托盘菜单「截图识别」
        │
        ▼
清空剪贴板 → 拉起系统截图工具 → 轮询剪贴板序列号取图（最长 25s）
        │
        ▼
保存 PNG → 归一化缩放 → 调用 RapidOCR-json.exe
        │
        ▼
解析 JSON → 行数不足则增强重试取最优 → 按坐标聚类分行
        │
        ▼
写入纯文本 + HTML Format → 托盘气泡「文本已复制到剪贴板」
```

**截图翻译 / 划词翻译**

```
截图翻译：系统截图取图
划词翻译：先用鼠标拖选屏幕内容（≥8px），再按快捷键或点击悬浮球「划」
        │
        ▼
本地 OCR 得到按行文本
        │
        ▼
POST {平台地址}/v1/translate（按行批量，Bearer API Key）
        │
        ▼
翻译浮窗：仅译文 / 原文对照（左右逐行对齐），可拖动，Esc 或 × 关闭
```

**桌面悬浮球**

```
默认只显示圆形 R 球（可拖动，位置持久化）
        │ 鼠标悬停
        ▼
按主图标实际位置计算扇形方向（优先右侧，自动避让屏幕边缘）
        │
        ▼
展开「识 / 译 / 划 / AI / ⚙」五个圆形按钮
        │ 点击
        ▼
触发对应能力；鼠标移开约 0.8 秒后收起为 R
```

**AI 解释**

```
框选截图 → 打开 AI 解释窗口（图片缩略图）
        │
        ▼
用户输入问题（可留空，默认「请解释这张截图中的内容」）
        │
        ▼
ChatSession 组装首轮图片 + 历史问答，并按配置 token 上限裁剪
        │
        ▼
平台 / OpenAI 兼容 / Anthropic 兼容接口 → 答案追加到窗口
        │
        ▼
关闭窗口 → 取消在途请求 → 清空内存会话（不落盘）
```

### 关键模块

| 文件 | 职责 |
| --- | --- |
| `src/RapidOCR.Win/Program.cs` | 程序入口与高 DPI 初始化 |
| `src/RapidOCR.Win/ui/TrayForm.cs` | 托盘菜单、四个热键注册、设置入口、缓存清理与开机自启 |
| `src/RapidOCR.Win/ui/TrayForm.Actions.cs` | 截图识别、截图翻译、划词翻译、AI 解释的流程编排 |
| `src/RapidOCR.Win/ui/FloatingToolbarForm.cs` | 桌面悬浮球：悬停径向菜单、屏幕边缘自适应、拖动与位置记忆 |
| `src/RapidOCR.Win/ui/TranslationPopupForm.cs` | 翻译浮窗：可拖动、仅译文/原文对照、按行对齐 |
| `src/RapidOCR.Win/ui/AiExplainForm.cs` | AI 解释问答窗口 |
| `src/RapidOCR.Win/ui/MarkdownRenderer.cs` | AI 回答的轻量 Markdown 富文本渲染 |
| `src/RapidOCR.Win/core/TaskbarWatcher.cs` | 任务栏重建消息监听，恢复托盘图标 |
| `src/RapidOCR.Win/core/Config.cs` | 配置模型、`settings.json` 读写、旧配置兼容与默认值修正 |
| `src/RapidOCR.Win/core/HotkeyManager.cs` | 单窗口多热键注册与按 ID 分发 |
| `src/RapidOCR.Win/core/HotkeyUtils.cs` | 多快捷键重复/冲突校验 |
| `src/RapidOCR.Win/core/CaptureService.cs` | 系统截图取图、区域截图、像素格式归一化 |
| `src/RapidOCR.Win/core/OcrService.cs` | 引擎定位、OCR 调用、增强重试、排版重建 |
| `src/RapidOCR.Win/core/ClipboardService.cs` | 纯文本 + HTML Format 剪贴板写入 |
| `src/RapidOCR.Win/core/TranslateService.cs` | 翻译服务门面，按配置选择平台并处理行对齐与回退 |
| `src/RapidOCR.Win/core/translation/` | 模联、百度、腾讯云翻译实现与语言代码映射 |
| `src/RapidOCR.Win/ui/theme/` | 全局主题调色板、主题管理器与现代自绘控件 |
| `src/RapidOCR.Win/core/LlmService.cs` | OpenAI / Anthropic 协议适配、多模态图片、错误提示 |
| `src/RapidOCR.Win/core/ChatSession.cs` | 内存会话、token 估算与历史裁剪 |
| `src/RapidOCR.Win/core/SelectionWatcher.cs` | 全局鼠标拖选监听 |
| `src/RapidOCR.Win/ui/SettingsForm.cs` | 左侧导航、主题预览、保存校验与配置读写 |
| `src/RapidOCR.Win/ui/SettingsForm.Pages.cs` | 通用/翻译/AI/键侠专区/支持作者五个设置页面 |
| `src/RapidOCR.Win/ui/HotkeyInput.cs` | 快捷键捕获控件（含 Win 修饰键） |
| `src/RapidOCR.Win/ui/TranslationPopupForm.cs` | 翻译结果浮窗 |
| `src/RapidOCR.Win/ui/AiExplainForm.cs` | AI 解释问答窗口 |
| `scripts/tools/rapidocr/win7_x64_RapidOCR-json/` | RapidOCR-json 引擎完整包（含 `RapidOCR-json.exe` 与 `models/`） |

### 数据目录与引擎定位

- **数据目录（`PickDataRoot`）**：优先使用程序运行目录下 `data/`（可写时）；不可写时回退到 `%LocalAppData%\RapidOCR\data`。包含 `logs/`（错误日志、剪贴板调试输出）、`captures/`（截图缓存）、`settings.json`。
- **引擎定位（`FindEngine`）**：向上逐级查找 `scripts/tools/rapidocr/win7_x64_RapidOCR-json/RapidOCR-json.exe`（需同目录存在 `models/`），其次回退到 `scripts/tools/RapidOCR_json.exe` 或运行目录同名 exe。找不到时提示「缺少 RapidOCR 引擎」。

---

## 三、目录结构

```
OCRAPP/
├── README.md                      # 项目主入口文档（本文件）
├── CHANGELOG.md                   # 版本变更日志
├── .gitignore                     # Git 忽略规则
├── dist/                          # 打包产物（不纳入 Git）
│   └── RapidOCR-v1.5.0-win-x64-Setup.exe  # Inno Setup 生成的安装包
├── installer/
│   └── rapidocr.iss               # Inno Setup 打包脚本
├── scripts/
│   └── tools/
│       ├── RapidOCR_json.exe       # 引擎精简 exe（备用定位路径）
│       └── rapidocr/
│           └── win7_x64_RapidOCR-json/
│               ├── RapidOCR-json.exe   # OCR 引擎主程序
│               └── models/             # PP-OCRv3/v4 ONNX 模型与字典
├── asr-sdk-python/                # 模联平台 Python SDK（接口协议参考）
│   ├── asr_sdk/
│   └── examples/
└── src/
    ├── OCRlogo.ico                # 程序图标
    └── RapidOCR.Win/              # 主程序（.NET 8 WinForms）
        ├── Program.cs             # 程序入口
        ├── core/                  # 配置、热键、截图、OCR、翻译、LLM、会话、划词监听、托盘监听
        ├── ui/                    # 托盘主窗体、设置、快捷键控件、翻译浮窗、AI 窗口
        └── RapidOCR.Win.csproj    # 项目文件
```

> 说明：`src/RapidOCR.Win/bin`、`obj` 为编译产物目录，已被 `.gitignore` 屏蔽，可安全删除后重新构建。

> 说明：产品宣发官网已拆分为独立仓库 —— [tengyuangangben/rapidocr-website](https://github.com/tengyuangangben/rapidocr-website)。
> 本仓库不再跟踪 `website/` 目录内容。

---

## 四、启动和使用

### 方式零：本地预览宣发官网

官网为独立仓库，位于 [tengyuangangben/rapidocr-website](https://github.com/tengyuangangben/rapidocr-website)。
若本地已克隆到 `website/` 目录（嵌套仓库），可直接启动预览：

```bash
node website/serve.js 4321
```

浏览器打开 <http://localhost:4321> 查看产品宣发站点（含 46 秒可交互操作演示）。

### 方式一：安装包运行（终端用户）

1. 双击运行 `dist/RapidOCR-v{版本}-win-x64-Setup.exe`，按向导完成安装。
2. 安装完成后启动程序，任务栏托盘区出现 RapidOCR 图标。
3. 在托盘右键 →「设置」中填写平台接口地址与 API Key，按需调整快捷键。
4. 使用对应快捷键触发截图识别、截图翻译、划词翻译或 AI 解释。

### 方式二：源码构建（开发者）

**前置条件**：安装 [.NET 8 SDK](https://dotnet.microsoft.com/download)（Windows）。

```bash
# 1. 进入主程序目录
cd src/RapidOCR.Win

# 2. 还原并调试运行
dotnet run

# 3. 发布为 win-x64 可执行文件
dotnet publish -c Release -r win-x64 --self-contained false

# 发布产物位于：
# src/RapidOCR.Win/bin/Release/net8.0-windows/win-x64/publish/
```

> 运行前请确保引擎包 `scripts/tools/rapidocr/win7_x64_RapidOCR-json/`（含 `models/`）存在，否则识别时会提示缺少引擎。

### 方式三：重新打包安装程序

需安装 [Inno Setup](https://jrsoftware.org/isinfo.php)：

```bash
# 先完成上面的 dotnet publish，再编译打包脚本
iscc installer/rapidocr.iss
# 产物输出到 dist/RapidOCR-v{版本}-win-x64-Setup.exe
```

### 设置说明

托盘右键 →「设置」，界面采用左侧导航 + 卡片式布局，分为五个页面：

**通用设置**

- **主题**：跟随系统 / 浅色 / 深色，切换后即时应用；跟随系统会响应 Windows 明暗模式变化。
- **缓存与启动**：识别、截图翻译、划词翻译结束后会立即删除本次截图及缩放/增强临时图；勾选后还会在启动/退出时清扫历史缓存与识别输出。AI 解释的截图与对话仅保存在内存，关闭窗口即释放。
- **开机自启动**：写入注册表 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`。
- **显示桌面浮窗工具栏**：控制圆形 R 悬浮球的显示与隐藏。

**翻译服务**

- **服务提供方**：模联平台（默认）/ 百度翻译开放平台 / 腾讯云机器翻译 TMT。
- **模联平台**：填写接口地址（如 `http://192.168.1.10:8100`，也可填完整 `/v1/translate` 端点）、API Key 与模型（默认 `hymt2-translate`）。
- **百度翻译**：填写开放平台 AppID 与密钥；标准版免费额度即可满足日常使用。
- **腾讯云 TMT**：填写 SecretId、SecretKey 与地域（默认 `ap-guangzhou`）。
- **翻译参数**：源语言（默认「自动识别」）、目标语言（默认「中文」）；语言使用全称，程序会自动转换为各平台代码。
- **显示方式**：仅译文 / 原文对照（左侧原文、右侧译文，按行对齐）。

**AI 解释**

- **提供方**：模联平台（OpenAI 兼容）/ 自定义 OpenAI 兼容 / 自定义 Anthropic 兼容。
- 选择模联平台时，复用「翻译服务」页的平台地址与 API Key；自定义时填写各自的地址、Key 与模型。
- **上下文**：有选中文字时使用选区，否则截图；窗口顶部会显示当前上下文与缩略图/文字摘要。
- **流式回复**：气泡式对话，回复实时增量输出；生成中可点击「停止」，完成后可复制单条回复或清空对话。
- **上下文上限**：默认 8192 token，仅本次会话生效，关闭窗口即清空。
- **系统提示词**：可自定义 AI 解释的角色与回答风格。

**键侠专区**

- **全局快捷键**：集中配置 OCR 识别（默认 `Ctrl+Shift+A`）、截图翻译（`Ctrl+Shift+F`）、划词翻译（`Ctrl+Shift+D`）、AI 解释（`Ctrl+Shift+E`）。
- 点击输入框后按下组合键录入；Win 键需勾选右侧复选框。
- AI 解释会优先读取当前选中文字，无选区时进入截图解释。
- 保存时统一校验四个快捷键是否重复或冲突；后续新增功能会继续加入此页。

**支持作者**

- 展示收款码与支持文案，可扫码请作者喝杯奶茶。
- 联系邮箱 `syncmeet@outlook.com`，支持一键复制与 mailto 邮件联系。
- 显示当前版本与作者信息。

> 安全提示：API Key 与各平台密钥以明文保存在本机 `settings.json` 中，请勿把该文件或安装目录分享给他人。

配置持久化到数据目录下的 `settings.json`，示例：

```json
{
  "HotkeyCtrl": true,
  "HotkeyShift": true,
  "HotkeyAlt": false,
  "HotkeyWin": false,
  "HotkeyKeyName": "A",
  "CleanImagesOnStart": true,
  "CleanImagesOnExit": true,
  "CleanLogsOnStart": true,
  "CleanLogsOnExit": true,
  "AutoStart": false,
  "ScreenshotTranslateHotkey": { "Ctrl": true, "Shift": true, "Alt": false, "Win": false, "KeyName": "F" },
  "SelectionTranslateHotkey": { "Ctrl": true, "Shift": true, "Alt": false, "Win": false, "KeyName": "D" },
  "AiExplainHotkey": { "Ctrl": true, "Shift": true, "Alt": false, "Win": false, "KeyName": "E" },
  "Theme": "system",
  "TranslationProvider": "platform",
  "PlatformBaseUrl": "http://192.168.1.10:8100",
  "PlatformApiKey": "your-api-key",
  "TranslationModel": "hymt2-translate",
  "BaiduAppId": "",
  "BaiduSecretKey": "",
  "TencentSecretId": "",
  "TencentSecretKey": "",
  "TencentRegion": "ap-guangzhou",
  "TranslationSourceLang": "自动识别",
  "TranslationTargetLang": "中文",
  "TranslationDisplayMode": "bilingual",
  "ToolbarVisible": true,
  "ToolbarLeft": -1,
  "ToolbarTop": -1,
  "AiProvider": "platform",
  "AiBaseUrl": "",
  "AiApiKey": "",
  "AiModel": "qwen3.8-27b",
  "AiMaxContextTokens": 8192,
  "AiSystemPrompt": "你是一名严谨、友好的屏幕内容讲解助手……"
}
```

---

## 五、常见问题处理（FAQ）

**Q1. 热键无效 / 提示「热键注册失败」？**
- 组合键被系统或其他程序占用。打开「设置」更换组合键，保存时程序会自动检测四个快捷键的重复与冲突。
- 常见占用：微信截图（默认 `Alt+A`）、系统截图（`Win+Shift+S`）等，请避开。

**Q2. 提示「缺少 RapidOCR 引擎（RapidOCR_json.exe）」？**
- 确认 `scripts/tools/rapidocr/win7_x64_RapidOCR-json/` 目录存在，且同目录下有 `RapidOCR-json.exe` 与 `models/` 文件夹。
- 源码运行时，程序会从运行目录向上逐级查找 `scripts/tools/...`，请勿单独移动主程序而遗留引擎包。

**Q3. 提示「未检测到截图」？**
- 截图工具未在 25 秒内把图像写入剪贴板（超时）。请在热键触发后尽快完成框选。
- 系统截图 `ms-screenclip:` 不可用时程序会降级到 `snippingtool.exe`；若两者均异常，请检查系统截图功能是否被禁用。

**Q4. 提示「未识别到文字」？**
- 图片中无文字，或文字过小/模糊/对比度低。程序已内置「原图 + 灰度对比增强图」重试机制，仍失败时建议放大截图区域或提高源清晰度。

**Q5. 翻译失败怎么办？**
- 先在「翻译服务」页确认所选平台与对应凭据：模联填接口地址/API Key，百度填 AppID/密钥，腾讯云填 SecretId/SecretKey。
- 目标语言必须使用全称（如「中文」「英语」），程序会自动转换为各平台代码，无需填写 `zh` / `en`。
- 模联平台返回 401/403 多为 Key 无效；402 为积分不足；404 为模型不存在；429 为限流。
- 百度返回 54001 为签名错误（AppID 与密钥不匹配），54004 为余额不足；腾讯云返回 AuthFailure 通常为密钥错误。

**Q6. AI 解释失败怎么办？**
- 选择「模联平台」时，确认「翻译服务」页的平台地址与 Key 已填写。
- 自定义提供方需确认地址、Key、模型名与协议类型匹配（OpenAI 兼容或 Anthropic 兼容）。
- 模型必须支持图片输入，否则会返回参数错误。
- 上下文上限过小时，较早的追问会被自动裁剪，属正常现象。

**Q7. 划词翻译怎么用？**
- 先在任意应用中选中要翻译的内容（拖选、双击选词、三击选段或键盘选区均可），然后按 `Ctrl+Shift+D`，或悬停桌面悬浮球并点击「划」。
- 程序优先读取真实选中文本（会短暂使用剪贴板并自动恢复），读取失败时回退到最近一次拖选区域做 OCR。
- 不需要预先开启任何模式；最近拖选区域保留 120 秒。
- 悬浮球点击不会抢走前台焦点，选中的文字高亮可保持。

**Q7-1. 桌面悬浮球怎么用？**
- 默认在屏幕左侧竖直居中显示圆形 R 球；鼠标移上去会向右侧扇形展开功能按钮。
- 按住 R 可拖动位置，松开后自动记住；靠近屏幕边缘时菜单会自动换向，避免被裁切。
- 右键 R 可打开深色菜单（设置 / 隐藏悬浮球），点击菜单外部或按 Esc 可关闭。
- 也可在「设置 → 通用 → 显示桌面浮窗工具栏」中控制显示。

**Q7-2. 翻译浮窗如何切换仅译文/原文对照？**
- 在「设置 → 翻译 → 显示方式」中选择。原文对照模式左侧为原文、右侧为译文，并按 OCR 行逐行对齐。
- 浮窗可按住标题栏拖动；不会因为点击其他窗口自动关闭，需按 Esc 或点击 ×。

**Q8. AI 聊天记录会保存吗？**
- 不会。对话只存在于当前窗口的内存中，关闭窗口即清空；程序也不会把聊天内容或截图写入磁盘。
- AI 回答会按 Markdown 渲染（标题、列表、代码块等）；如出现个别未渲染的复杂语法，属轻量渲染器的支持范围限制。

**Q8-1. 截图和临时文件会占用磁盘吗？**
- 截图识别、截图翻译、划词翻译结束后会立即删除本次原图及缩放/增强临时图，不依赖清理开关。
- 勾选「清理截图缓存 / 清理识别输出」后，启动与退出时还会额外清扫历史缓存与最近识别输出。
- AI 解释的截图只保存在内存，关闭 AI 窗口即释放。

**Q9. 粘贴到 Word/邮件排版错乱？**
- 截图识别会写入 HTML Format 与纯文本两种格式。若目标应用对 HTML 支持不佳，可粘贴为纯文本。

**Q10. 托盘图标消失了？**
- 资源管理器（`explorer.exe`）重启会导致托盘图标丢失。程序内置 `TaskbarWatcher` 监听 `TaskbarCreated` 消息并自动重建图标。

**Q11. 数据/日志存在哪里？**
- 优先在程序运行目录 `data/` 下；若不可写（如安装到 `Program Files`），自动回退到 `%LocalAppData%\RapidOCR\data`。
- 错误日志：`logs/errors.log`；最近一次引擎原始输出：`rapidocr_last.txt`；截图缓存：`captures/`。

---

## 六、文档索引

- [CHANGELOG.md](CHANGELOG.md) —— 版本变更记录。
- [docs/release-v1.5.0.md](docs/release-v1.5.0.md) —— v1.5.0 GitHub Release 发布说明与安装包校验信息。
- [docs/ocr-engine-selection.md](docs/ocr-engine-selection.md) —— OCR 引擎选型对比与技术路线存档。
- [产品宣发官网（独立仓库）](https://github.com/tengyuangangben/rapidocr-website) —— 官网说明、部署与演示录屏维护要点。

---

## 七、维护说明

- 本文件与 `CHANGELOG.md` 必须随代码交付同步更新，并遵循语义化版本号（主版本.次版本.修订号）升级规则。
- 修改截图/识别/剪贴板主链路时，请同步核对「运行流程」与「常见问题」章节。
- 新增功能应放在 `core/` 或 `ui/` 下独立文件，单个源码文件建议不超过 500 行。
