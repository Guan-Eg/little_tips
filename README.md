# 快捷提示（LittleTips）

常驻桌面的 Windows 置顶小工具：把不同场景下的「功能名称 → 快捷指令」清单固定在一个轻量窗口里，需要时一眼可见、单击即复制，不打断当前工作。

- 技术栈：.NET 8 + WinUI 3（Windows App SDK 1.6），unpackaged（解压即用）、自包含发布
- 平台：Windows 10 1903+ / Windows 11（x64）
- 设计与需求文档：[docs/](docs)
- 下一版本（v2.0）需求草案与待确认清单：[docs/08-下一版本需求草案.md](docs/08-下一版本需求草案.md)

## 当前进度

| 里程碑 | 主题 | 状态 |
| --- | --- | --- |
| M0 | 文档与仓库准备 | 已完成 |
| M1 | 工程骨架与窗口 | 已完成 |
| M2 | 数据层 | 已完成（含单测） |
| M3 | 主界面与复制 | 已完成 |
| M4 | 外观与主题 | 已完成 |
| M5 | 导入（Excel/CSV/JSON） | 已完成（含单测与模板） |
| M6 | 系统集成（托盘、开机自启、全局快捷键、单实例） | 已完成 |
| M7 | 发布与验收 | 已完成（发布包 + 本机验收；干净机器验收需在目标环境复核） |

已实现能力：

- 自定义标题栏的圆角置顶窗口，可拖拽、可缩放（最小 320×240），位置尺寸重启后恢复
- 6 个内置场景（Git / Docker / PowerShell / VS Code / SQL / Linux），首次启动自动播种
- 两列列表：功能名称 + 快捷指令，单行截断；悬浮显示备注，备注为空时显示完整命令
- 单击条目复制快捷指令，行高亮 + 底部小弹窗（Toast）「已复制」反馈
- 分页：滚动翻页（默认）与按钮翻页，每页 10/20/50/100 条，状态栏显示计数
- 场景管理：新建、右键重命名 / 删除 / 左移 / 右移，设置中可「恢复内置场景」
- 条目管理：列表表头右侧「＋ 新增」按钮随时新增；每行行尾编辑 / 删除图标按钮，或右键菜单（编辑条目 / 删除条目）；对话框可视化填写功能名称、快捷指令（多行）、备注（可选）；空状态提供「手动新增」与「导入 Excel/CSV/JSON」
- 批量导入：Excel（.xlsx/.xls，只读首个非空 Sheet）、CSV（UTF-8/GB18030，逗号/分号/制表符）、JSON（数组或带 scenario 的对象）；表头别名映射、逐行校验、重复指令跳过、导入前预览并可选择当前/新建场景；模板位于 `docs/templates/`（随程序复制到 `Assets/templates/`）
- 外观增强：列表字号小 / 中 / 大；自定义文字颜色改为「预设色板 + 紧凑取色浮层」（按当前主题校验对比度、自定义 HSL/Hex、一键恢复跟随主题），设置窗口保持中性文字色；整体不透明度显示百分比并在 <70% 时给出可读性提示；材质在透明/背景图模式下自动置灰并说明原因
- 外观：跟随系统 / 浅色 / 深色主题，Mica / 亚克力 / 纯色材质，背景图（复制副本到数据目录，自动叠加固定遮罩保证文字可读）、整体不透明度（<1 时背景组半透明、真正透出底层窗口，文字内容保持不透明清晰）
- 设置写入 `%APPDATA%\LittleTips\settings.json`，场景数据写入 `scenarios.json`，原子写 + 自动备份
- 托盘常驻：关闭窗口默认隐藏到托盘（设置中可关闭该行为），托盘图标双击唤出/隐藏，右键菜单含「显示/隐藏」「设置」「退出」，首次隐藏气泡附带当前快捷键
- 设置窗口按 DPI 换算为 460×700 逻辑像素，高缩放下不再被压窄；其余界面细节延续圆角 4/6/8 三阶与 16px 统一边距
- 系统集成：开机自启（HKCU Run，程序目录移动后自动校正路径）、全局快捷键显示/隐藏（默认 `Ctrl+Alt+Space`，可开关与录制新组合键，被占用时给出提示并回滚）、单实例（重复启动唤起已运行窗口）

## 数据目录

```
%APPDATA%\LittleTips\
 ├─ settings.json      # 外观 / 窗口 / 行为 / 热键 / 状态
 ├─ scenarios.json     # 场景与条目（唯一数据源）
 ├─ backgrounds\       # 背景图副本
 ├─ backup\            # 覆盖写前的上一版副本（各保留最近 5 份）
 └─ logs\app.log       # 滚动日志（1 MB × 3）
```

删除该目录后重新启动，程序会从内置种子重建 6 个场景与默认设置。

## 构建与测试

先决条件：

- .NET 8 SDK
- Visual Studio 2022 或 Build Tools，并安装「Windows 应用程序开发」工作负载（WinUI 3 的 PRI/MSIX 打包任务 `Microsoft.Build.AppxPackage.dll`、`Microsoft.Build.Packaging.Pri.Tasks.dll` 由该工作负载提供，仅装 .NET SDK 无法生成 `resources.pri`）

说明：`dotnet build` 只在自身 SDK 目录下找打包任务，所以命令行打包时需要显式传入 `-p:AppxMSBuildToolsPath="<VS 安装路径>\MSBuild\Microsoft\VisualStudio\v17.0\AppxPackage/"`；`build/publish.ps1` 会用 `vswhere` 自动探测并传入，找不到时给出警告。

```powershell
# 编译主程序（C# 与 XAML，不含 PRI 生成）
dotnet build src/LittleTips/LittleTips.csproj -c Debug -p:Platform=x64

# 运行服务层单测
dotnet test tests/LittleTips.Tests/LittleTips.Tests.csproj -p:Platform=x64

# 自包含 unpackaged 发布 + 打包 zip
build/publish.ps1
build/package.ps1

# 更换图标后若任务栏 / 资源管理器仍显示旧图标（按 exe 路径缓存）
build/refresh-icon-cache.ps1
```

仓库内的 `NuGet.config` 固定使用 nuget.org 作为包源。

## 发布产物

`build/publish.ps1` 产出 `publish/LittleTips-win-x64/`，`build/package.ps1` 校验必需文件后生成 `LittleTips-win-x64-v{version}.zip` 并输出 SHA256。

分发方式：解压到任意可写目录后双击 `LittleTips.exe`。未签名程序首次运行可能被 SmartScreen 拦截，选择「更多信息 → 仍要运行」。

WinUI 3 不支持单文件发布（原生依赖与 `resources.pri` 必须落盘），因此分发形态是「文件夹 + zip」。

## 目录结构

```
little_tips/
├─ docs/                     # 需求与设计文档
├─ src/LittleTips/           # 主程序（WinUI 3）
├─ tests/LittleTips.Tests/   # 服务层单测
└─ build/                    # publish.ps1 / package.ps1
```

主程序内部按 MVVM 分层：`Views / Controls → ViewModels → Services → Models`，`Interop` 仅供 Service 调用。
