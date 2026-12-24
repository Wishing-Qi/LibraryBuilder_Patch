# OrCAD Library Builder 25.1 补丁集

面向 **Cadence OrCAD Library Builder 25.1**（`.NET 8.0 x86` WinForms）的可复现补丁与验证脚本。
> [吴川斌的博客](https://www.mr-wu.cn/cadence-orcad-allegro-resource-downloads/)
> https://pan.baidu.com/s/1Wb4vESm5JkEynvlP6PaxuA?pwd=y3tu 提取码: y3tu

## 已包含修复与优化

1. **多屏框选定位与悬停窗口兼容**：窗口本地 GDI XOR `ControlPaint` 垫片 + 中和主屏缩放（`T0295::M1C52`），避免选框漂移到主屏或被悬浮工具窗抢画布。
2. **PDF 视图交互与渲染加速**：取消缩放强制回中、对齐线框端点、将静态线框改为非 XOR 绘制（避免密线互抵消），并加入 `32bppRgb` 裁剪/分块渲染与缩放低清预览。
3. **PDF 自动表格优化**：修复 Foxit 路径变换矩阵缺失导致的矢量线丢失，增强逻辑行聚类，并仅在 `Define Boundary` 模式下画框自动切分。
4. **中文/Unicode 字符提取乱码修复**：移除 `PD0.dll` 中 `PDFExtractor::mapChar` 的 `conv.u1` 低字节截断，保留全部 CJK 汉字与标点（同时保留原有单字节控制符与横线映射）。
5. **ScratchPad 删除列修复**：支持多列降序删除、删除末列与唯一剩余列，并同步偏移 `CELLS_TO_NEGATE`。
6. **表格双缓冲**：仅对 `DataGridView` / `ListView` 选择性启用 `DoubleBuffered`，避免破坏自定义绘图控件。
7. **Footprint View 左侧面板布局修复（`FootprintLayoutPatch`）**：修正 `TabControl` 及 6 个标签页内层面板为 `Dock = Fill` 并规范 Z-Order，消除高 DPI / 最大化时的留白。
8. **三套自定义画布离屏双缓冲（`CanvasDoubleBufferPatch`）**：接管 Footprint 主画布、Symbol 编辑器及两处辅助预览窗体的 `Paint`，使用离屏 `32bppRgb` 缓冲一次性 `SourceCopy` 贴回，消除扫描线与闪烁。

## 目录结构

```text
├── src/
│   ├── PdfControlPaintShim.cs   # PDF.dll 垫片源码（TypeForwardedTo -> PD0.dll + 全部运行时补丁）
│   └── VerifyPatch.cs           # 14 项自动化验证测试（x86 .NET 8.0 运行）
├── build.ps1                    # 一键从 backup/ 生成 patched/ 并运行 VerifyPatch 测试
├── apply_patch.ps1              # 备份校验并部署 patched/ 到安装目录
├── restore.ps1                  # 从 backup/ 回滚安装目录并移除 PD0.dll
├── .gitignore
├── README.md
├── backup/                      # [Git 忽略] 原版未修改文件
└── patched/                     # [Git 忽略] 构建输出产物
```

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

> 说明：受版权与体积限制，原版二进制（`backup/`）、构建产物（`patched/`）以及测试规格书 PDF 均已通过 `.gitignore` 排除，不纳入 Git 跟踪。
