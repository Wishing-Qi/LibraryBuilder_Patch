# OrCAD Library Builder 25.1 补丁集

面向 **Cadence OrCAD Library Builder 25.1**（`.NET 8.0 x86` WinForms）的可复现补丁与验证脚本。
> [吴川斌的博客](https://www.mr-wu.cn/cadence-orcad-allegro-resource-downloads/)
> https://pan.baidu.com/s/1Wb4vESm5JkEynvlP6PaxuA?pwd=y3tu 提取码: y3tu

## 已包含修复与优化

1. **多屏框选定位与悬停窗口兼容**：窗口本地 GDI XOR `ControlPaint` 垫片 + 中和主屏缩放（`T0295::M1C52`），避免选框漂移到主屏或被悬浮工具窗抢画布。
2. **PDF 视图交互与渲染加速**：取消缩放强制回中、对齐线框端点、将静态线框改为非 XOR 绘制（避免密线互抵消），并加入 `32bppRgb` 裁剪/分块渲染与缩放低清预览。
3. **PDF 自动表格优化**：修复 Foxit 路径变换矩阵缺失导致的矢量线丢失，增强逻辑行聚类，修改 `Define Boundary` 行为，在此模式下画框自动切分。
4. **中文/Unicode 字符提取乱码修复**：移除 `PD0.dll` 中 `PDFExtractor::mapChar` 的 `conv.u1` 低字节截断，保留全部 CJK 汉字与标点（同时保留原有单字节控制符与横线映射）。
5. **ScratchPad 与 Symbol View 表格修复**：支持多列降序删除、删除末列与唯一剩余列并同步偏移 `CellsToNegate` / `CELLS_TO_NEGATE` 与红字高亮；补齐缺失 `PDF_PinGroup` 等空列并按设计器列序对齐（修复 `Negate Pin` 等 18 项原生表操作下标错位），同时自动隐藏左侧空 `PDF_PinGroup` 列；首次绑定数据时对暂存表（`0x020001DD`）与符号视图（`0x020002B8`）按“只扩不缩”原则扩展过窄列宽（结合原生 `GetPreferredWidth` 与单行表头/文本测量，保留已有宽列与手动拖拽宽度）。
6. **表格双缓冲**：对 `DataGridView` / `ListView` 选择性启用 `DoubleBuffered`，避免破坏自定义绘图控件。
7. **Footprint View 左侧面板布局修复（`FootprintLayoutPatch`）**：修正 `TabControl` 及 6 个标签页内层面板为 `Dock = Fill` 并规范 Z-Order，消除高 DPI / 最大化时的留白。
8. **三套自定义画布离屏双缓冲（`CanvasDoubleBufferPatch`）**：接管 Footprint 主画布、Symbol 编辑器及两处辅助预览窗体的 `Paint`，使用离屏 `32bppRgb` 缓冲一次性 `SourceCopy` 贴回，消除扫描线与闪烁。
9. **中文界面汉化（`LocalizationPatch` + GNU gettext `.po`）**：通过标准 `zh-CN.po` 词典在运行时汉化显示类控件、菜单、工具提示与 MDI 窗口标题。

## 目录结构

```text
├── src/
│   ├── PdfControlPaintShim.cs   # PDF.dll 垫片源码（TypeForwardedTo -> PD0.dll + 全部运行时补丁）
│   └── VerifyPatch.cs           # 15 项自动化验证测试（x86 .NET 8.0 运行）
├── patch.config.json            # 11 项独立编译开关配置（Localization 默认关闭，其余默认开启）
├── zh-CN.po                     # 标准 GNU gettext 简体中文词典（可直导 CAT 工具）
├── build.ps1                    # 一键从 backup/ 生成 patched/ 并运行 VerifyPatch 测试
├── apply_patch.ps1              # 备份校验并部署 patched/ 到安装目录
├── restore.ps1                  # 从 backup/ 回滚安装目录并移除 PD0.dll / zh-CN.po
├── .gitignore
├── README.md
├── backup/                      # [Git 忽略] 原版未修改文件
└── patched/                     # [Git 忽略] 构建输出产物
```

## 编译与运行环境要求

- **操作系统**：Windows（目标程序为 32 位 x86 WinForms 应用）。
- **PowerShell 7+（`pwsh`）**：必须使用 `pwsh` 执行 `build.ps1`；脚本直接调用 `$PSHOME` 内置的 Roslyn（`Microsoft.CodeAnalysis.CSharp.dll`）与 `System.Reflection.Metadata`，**不支持** Windows 自带的 PowerShell 5.1（`powershell.exe`）。
- **.NET 8.0 Desktop Runtime（x86 / 32 位）**：
  - 需存在 `C:\Program Files (x86)\dotnet\shared\Microsoft.NETCore.App\8.0.*`、`Microsoft.WindowsDesktop.App\8.0.*` 及 `C:\Program Files (x86)\dotnet\dotnet.exe`（已安装 OrCAD Library Builder 25.1 的机器通常已包含，缺失时请安装 `.NET Desktop Runtime 8.0 (x86)`）。
  - 运行自动化测试（未加 `-SkipTest`）需在正常桌面会话下执行，部分测试会创建临时 WinForms 窗口。
- **无需安装 Visual Studio、.NET SDK 或联网下载 NuGet 包**：纯本地离线编译。
- **原版备份与权限**：编译前需将原版 5 个文件放入 `backup/`；若 `C:\Cadence\LibraryBuilder_25.1` 受目录权限保护，执行 `apply_patch.ps1` / `restore.ps1` 需管理员权限。

## 使用步骤

1. **准备原版备份**：将 `C:\Cadence\LibraryBuilder_25.1\` 下的以下 5 个原版文件放入 `backup/`（首次运行 `apply_patch.ps1` 也会自动备份主要文件）：
   - `PDF.dll`
   - `Base.dll`
   - `orcad_librarybuilder.dll`
   - `orcad_librarybuilder.deps.json`
   - `orcad_librarybuilder.runtimeconfig.json`
2. **构建并测试**：
   ```powershell
   pwsh -File .\build.ps1
   ```
   （跳过测试可加 `-SkipTest`。）
3. **部署补丁**：先完全关闭 `orcad_librarybuilder.exe`，然后运行：
   ```powershell
   pwsh -File .\apply_patch.ps1
   ```
4. **回滚原版**：关闭 `orcad_librarybuilder.exe`，运行：
   ```powershell
   pwsh -File .\restore.ps1
   ```

## 可选编译开关（patch.config.json）

编辑仓库根目录的 `patch.config.json` 后直接运行 `pwsh -File .\build.ps1` 即可按模块做**编译期裁剪**（未启用项会跳过对应字节补丁与 `#if PATCH_*` 代码，`VerifyPatch` 自动打印 `SKIP`）。配置采用**严格校验**：出现未知键、缺漏键或非布尔值时会直接报错退出。

| 开关名 | 作用说明 |
| :--- | :--- |
| `PdfMultiMonitor` | 多屏框选定位与悬停窗口兼容（`ControlPaint` 垫片 + `M1C52`） |
| `PdfRenderAndZoom` | PDF 视口裁剪/缩放预览/非 XOR 静态线框/端点对齐/取消缩放回中 |
| `PdfAutoTable` | PDF 自动表格优化（仅 `Define Boundary` 模式画框自动切分） |
| `PdfUnicodeExtract` | `PD0.dll` 中 `mapChar` 中文/Unicode 字符提取乱码修复 |
| `GridDoubleBuffer` | `DataGridView` / `ListView` 选择性双缓冲 |
| `ScratchPadDeleteCol` | ScratchPad 原版删除列功能修复（多列/末列/唯一列删除、表头与单元格左移、同步偏移 `CellsToNegate` 与红字高亮、保护 `PDF_PinGroup` 列） |
| `ScratchPadHideEmptyPinGroup` | 自动隐藏左侧空 `PDF_PinGroup` 列，并补齐缺失 `PDF_PinGroup`/空列对齐（修复 `Negate Pin` 等 18 项原生表操作下标错位） |
| `TableAutoColumnWidth` | ScratchPad 与 Symbol View 列宽“只扩不缩”自适应 |
| `FootprintLayout` | Footprint View 左侧面板 Dock / Z-Order 修复 |
| `CanvasDoubleBuffer` | Footprint / Symbol / Preview 三套画布离屏双缓冲 |
| `Localization` | `zh-CN.po` 界面汉化与词典复制（**默认关闭**；关闭时 `apply_patch.ps1` 会清理目标目录残留 `zh-CN.po`） |

构建会生成 `patched\patch.manifest.json`，`apply_patch.ps1` 严格按该清单部署并校验 SHA-256。

## 界面汉化与 CAT 工作流

- `zh-CN.po` 为标准 **GNU gettext `.po`** 格式（UTF-8 无 BOM），可直接导入 **Poedit、OmegaT、MemoQ、Trados、Crowdin、Weblate** 等 CAT 工具协作校对，Git diff 也清晰可读。
- 词典头部开关：
  - `X-OLB-Enabled: false`：关闭汉化（恢复英文界面）。
  - `X-OLB-Dump-Missing: true`：运行时把尚未翻译的界面文本自动导出到同目录 `zh-CN.missing.po`（无写权限时回退到 `%LOCALAPPDATA%\OrCAD_LibraryBuilder_Patch\`）。
- 环境变量临时覆盖：
  - `OLB_I18N=0`：本次启动临时禁用汉化。
  - `OLB_I18N_DUMP=1`：本次启动临时开启未翻译词条导出。
- 校验规则：`build.ps1` 会将 `zh-CN.po` 复制到 `patched\`，并由 `VerifyPatch` `PASS 15` 自动检查零重复 `msgid`、解析有效性及关键 EDA 译文。

> 说明：受版权与体积限制，原版二进制（`backup/`）、构建产物（`patched/`）以及测试规格书 PDF 均已通过 `.gitignore` 排除，不纳入 Git 跟踪。
