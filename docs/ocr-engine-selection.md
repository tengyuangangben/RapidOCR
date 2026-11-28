<!--
文件名: ocr-engine-selection.md
作 者: AI自动生成
创建时间: 2026-11-28
功能描述: RapidOCR 早期 OCR 引擎选型文档。横向对比 PaddleOCR、Tesseract、EasyOCR、
          云端 OCR 与商业 SDK 的准确度、排版能力与依赖成本，并给出最终的离线优先
          技术路线与分阶段实施步骤
作用域: 指定项目（RapidOCR.Win）——历史技术决策存档
依赖关系: 无
-->

## 目标与特性
- 全局热键截图、识别完成后将文本复制到剪贴板（保留排版）
- 常驻系统托盘：打开/退出、启动项设置
- 轻量、离线优先、可选云端增强

## OCR 方案对比（准确度与排版能力）
- PaddleOCR（PP-OCRv4/PP-Structure）
  - 优点：中文识别准确度高、支持倾斜/竖排、版面/表格检测（PP-Structure）、离线、可用 ONNX Runtime 加速
  - 缺点：模型体积较大、CPU 速度中等、打包与依赖配置复杂（需模型管理）
  - 适用：离线、中文为主、需较好版面保留
- Tesseract 5 + hOCR/ALTO
  - 优点：开源成熟、依赖少、可输出 hOCR/ALTO（便于按版面还原）、多语言（含简繁中文）
  - 缺点：中文/复杂版面准确度逊于 PaddleOCR，竖排/表格较弱、参数调优复杂
  - 适用：极简离线、体积小、对准确度要求一般
- EasyOCR
  - 优点：开箱即用、支持多语言、部署简单
  - 缺点：复杂版面与中文准确度不及 PaddleOCR，版面保留能力弱
  - 适用：快速原型、对排版保留要求不高
- 云端（Azure Read、Google Vision、AWS Textract、百度/腾讯/阿里 OCR）
  - 优点：高准确度、版面/表格/表单解析强、持续更新
  - 缺点：需联网与付费、延迟与隐私风险、配额限制
  - 适用：对准确度/表格保留有高要求、可接受云依赖
- 商业 SDK（ABBYY FineReader Engine）
  - 优点：企业级准确度、强版面与表格解析、离线许可
  - 缺点：费用高、集成与许可管理复杂
  - 适用：商用产品、合规与精度优先

## 推荐策略
- 离线优先：PaddleOCR（PP-OCRv4 + PP-Structure）主引擎；低功耗/小体积场景可提供 Tesseract 作为轻量备选
- 混合模式：离线识别低置信度或复杂表格时，按用户设置调用云端（如 Textract/百度 OCR）增强
- 排版保留：
  - 本地：使用 PP-Structure/检测框重建 HTML/RTF，按行/段落/表格结构生成
  - Tesseract：利用 hOCR/ALTO 输出转 HTML，复制到剪贴板的 HTML 格式

## 技术栈与架构（Windows）
- UI：C# WPF 或 WinUI 3（轻量原生）；备选：Tauri（Rust+Web）更轻但开发曲线更高
- 全局热键：`RegisterHotKey`；截图：Windows Graphics Capture 或 GDI/PrintWindow（多显示器与高 DPI）
- 托盘：`NotifyIcon`；自启动：写入 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`
- 剪贴板：同时写入 `text/plain` 与 `text/html`（保留换行、段落、表格样式）
- OCR 集成：
  - PaddleOCR：ONNX Runtime（CPU/可选 DirectML）+ 模型版本/语言包管理
  - Tesseract：tessdata（含 `chi_sim`/`chi_tra`）+ hOCR 输出
  - 云端：可插拔 Provider（Azure/Google/AWS/百度等），统一结果结构
- 识别管线：检测→识别→版面重建→置信度评估→剪贴板写入→系统通知
- 性能：异步队列、增量截图区域裁剪；模型懒加载；缓存最近结果

## 配置与体验
- 设置页：热键自定义、引擎选择、云端开关与密钥、启动项、OCR 语言、复制格式（纯文本/HTML）
- 通知：识别耗时与字数、失败重试、低置信度提示
- 隐私：本地处理默认关闭云端；云端调用前弹窗或需显式开启

## 交付与验证
- 基准集：中英文混排、票据/表格、竖排/倾斜、截图文本
- 指标：准确率（字符/词/段）、版面保真（行/段/表格）、耗时、内存占用
- 测试：单元（版面重建/剪贴板）、集成（多显示器截图）、性能（冷/热启动）

## 实施步骤
1. 创建 Windows 客户端骨架（托盘、热键、截图、剪贴板、设置）
2. 接入 PaddleOCR（ONNX Runtime），完成基础检测/识别
3. 版面重建为 HTML/RTF 并复制到剪贴板
4. 置信度与降级路径：接入 Tesseract 备选；可选云端 Provider
5. 设置页完成引擎切换、启动项、热键与语言配置
6. 性能与准确度基准测试，优化与打包

> 请确认偏好：
> - 技术栈（建议 WPF/WinUI 3）
> - OCR 模式：离线优先 或 离线+云端混合
> - 是否需要表格/票据版面高保真（影响是否启用 PP-Structure/云端）