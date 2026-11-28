# RapidOCR v1.5.0 GitHub Release 发布文档

> 用途：按本文档在 GitHub 创建并发布 `v1.5.0` Release。
> 仓库：<https://github.com/tengyuangangben/RapidOCR>
> 发布分支：`main`

---

## 一、发布信息

| 项目 | 内容 |
| --- | --- |
| Tag | `v1.5.0` |
| Release 标题 | `RapidOCR v1.5.0` |
| 目标分支 | `main` |
| 安装包文件 | `RapidOCR-v1.5.0-win-x64-Setup.exe` |
| 文件大小 | 约 77.3 MB（81,046,425 字节） |
| SHA-256 | `0726CF749B722FA0AF3B187C4E9E4C936088F83028FE30EE041C3ACF72A123D4` |
| 运行环境 | Windows 10/11 x64，需 .NET 8 Desktop Runtime |

安装包路径：`dist/RapidOCR-v1.5.0-win-x64-Setup.exe`

命名规范：`RapidOCR-v{主版本}.{次版本}.{修订号}-win-x64-Setup.exe`

---

## 二、GitHub 发布步骤

1. 打开 <https://github.com/tengyuangangben/RapidOCR/releases/new>。
2. **Choose a tag** 输入 `v1.5.0`，选择 **Create new tag: v1.5.0 on publish**，目标分支选 `main`。
3. **Release title** 填写：`RapidOCR v1.5.0`。
4. 将下方「三、Release 正文」整段复制到描述框。
5. 在 **Attach binaries** 上传：
   - `dist/RapidOCR-v1.5.0-win-x64-Setup.exe`
6. 勾选 **Set as the latest release**。
7. 点击 **Publish release**。

> 可选：也可以先在本地创建并推送 Tag：
>
> ```bash
> git tag v1.5.0
> git push origin v1.5.0
> ```
>
> 然后在 GitHub Release 页面直接选择该 Tag。

---

## 三、Release 正文（可直接复制）

```markdown
## RapidOCR v1.5.0

RapidOCR 是一款离线优先的 Windows 桌面 OCR 与翻译助手：截图识别、截图翻译、划词翻译、AI 解释，常驻托盘，按快捷键即可使用。

### 本次亮点

- **AI 解释双上下文**：有选中文字时优先解释选区，无选区时自动进入截图解释。
- **气泡式流式对话**：用户消息右侧强调色气泡、AI 回复左侧卡片气泡；回复通过 SSE 流式输出，支持中途停止、复制单条回复与清空对话。
- **增量 Markdown 渲染**：标题、列表、代码块随生成逐步成形，代码块使用独立底色。
- **截图取消立即结束**：系统截图按 Esc 取消后立即恢复，不再等待 25 秒超时，也不再清空原有剪贴板。
- **现代主题界面**：跟随系统 / 浅色 / 深色，设置、翻译浮窗、AI 窗口、悬浮球与托盘菜单统一换肤。
- **键侠专区**：所有全局快捷键集中在一个设置页管理，保存时自动校验冲突与重复。
- **多翻译平台**：默认模联平台，可切换百度翻译、腾讯云机器翻译 TMT。
- **支持作者页**：收款码、支持文案与联系邮箱，支持复制邮箱与邮件联系。

### 安装与升级

1. 下载 `RapidOCR-v1.5.0-win-x64-Setup.exe`。
2. 运行安装程序，按向导完成安装。
3. 若已安装旧版本，建议先退出旧版本再覆盖安装；升级前可备份 `settings.json`。
4. 需要 **.NET 8 Desktop Runtime**（Windows 10/11 x64）。

### 主要修复

- 修复 AI 气泡长回复底部内容被裁切、复制按钮与正文重叠。
- 修复 AI 流式回复不会自动滚动：新增内容自动跟随到底部；向上滚动时暂停，回到底部自动恢复。
- 修复从悬浮球打开设置时窗口只出现在任务栏、未置顶。
- 修复系统截图取消后长时间无响应。

### 校验

```text
SHA-256: 0726CF749B722FA0AF3B187C4E9E4C936088F83028FE30EE041C3ACF72A123D4
```

完整变更见仓库 `CHANGELOG.md`。
```

---

## 四、发布后检查

- [ ] Tag 为 `v1.5.0`，Release 标题为 `RapidOCR v1.5.0`
- [ ] 已上传 `RapidOCR-v1.5.0-win-x64-Setup.exe`
- [ ] 已勾选 Latest release
- [ ] Release 正文中的 SHA-256 与上传文件一致
- [ ] 下载安装包后可正常安装与启动

---

## 五、文件校验

本地校验命令：

```powershell
Get-FileHash dist\RapidOCR-v1.5.0-win-x64-Setup.exe -Algorithm SHA256
```

预期结果：

```text
0726CF749B722FA0AF3B187C4E9E4C936088F83028FE30EE041C3ACF72A123D4
```
