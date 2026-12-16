# UI 重做版 0.1.1298 维护记录

2026-12-16（UTC+8）发布。上一版 UI 为 0.1.1288。本版基于上游 `867536e`，对照普通中文版 `39d02ab` 移植 0.1.1297 的功能。普通版仍为 0.1.1297，安装包和订阅条目均未改动。

## 发布凭据

| 项目 | 发布时的结果 |
| --- | --- |
| UI 源码与根目录安装包 | [a60dae3](https://github.com/MWangLF/SlappyGrabby/commit/a60dae37226aee90a6691a8f3c7d0664cb9fdad7) |
| 主分支订阅索引 | [c436334](https://github.com/MWangLF/SlappyGrabby/commit/c43633442fef6c0c3368aa0c2a388184c63eac9b)，仅修改 `repo.json` 中的 `GrabbySlappyUI` |
| 自动发布 | [publish-ui #49652487686](https://github.com/MWangLF/SlappyGrabby/actions/runs/49652487686) 成功 |
| 固定版本快照 | [本版 latest.zip](https://github.com/MWangLF/SlappyGrabby/blob/a60dae37226aee90a6691a8f3c7d0664cb9fdad7/latest.zip) · [本版更新说明](https://github.com/MWangLF/SlappyGrabby/blob/a60dae37226aee90a6691a8f3c7d0664cb9fdad7/.github/ui-release.md) |
| 滚动地址 | [UI Release](https://github.com/MWangLF/SlappyGrabby/releases/tag/ui-purple) · [卫月订阅](https://raw.githubusercontent.com/MWangLF/SlappyGrabby/main/repo.json) |
| 包规格 | `GrabbySlappyUI`，Dalamud API 15，10 个根目录文件，15,400,168 字节 |
| `latest.zip` SHA-256 | `61e75af59b080c6a6a4fc2da79b930398e691844bf7bbd507c7c30f9cc53c735` |
| `GrabbySlappyUI.dll` SHA-256 | `069a90b627e603d6fea3724edd50c5b9c5f0d9991f5755a85d910a63ee9742d1` |

发布后从公开订阅地址回读了 `repo.json`，确认正式版和测试版均为 `0.1.1298`，安装、测试、更新链接一致。通过该链接回下载的包与 UI 分支根目录包逐字节一致。发布时分支和同名标签都指向 `a60dae3`。后续源码提交可以领先标签。

## 后续同步时要保留的行为

| 范围 | 实现与回归要点 |
| --- | --- |
| 主题换色 | [UiReveal.cs](../source/UiReveal.cs) 在窗口绘制前推进动画，在 `EndFrameOverlays` 之后统一处理。圆心取点击位置，持续 0.98 秒。连续点击保留尚未完成的波纹，重叠处以较新的一圈为准。拖动或调整窗口大小时覆盖半径只增不减。 |
| 悬浮菜单 | [UiControls.cs](../source/UiControls.cs) 用 `OverlayScope` 记录下拉框、二级菜单交回提示的文字、提示和右键菜单的实际绘制范围。[UiRevealMesh.cs](../source/UiRevealMesh.cs) 按 128 边形切分圆弧经过的三角形。只改原有顶点颜色会让大块背景产生横向渐变。新增前景菜单时将阴影、底板、文字、边框都纳入范围，保护共享前景里的其他内容。 |
| 绘制限制 | 波纹超过 16 层、16 位索引空间不足或遇到不支持的绘制命令时，保留原索引布局。此时前景菜单按中心点选一套颜色，普通窗口按原顶点换色，圆弧精度会降低。 |
| 猫咪动画 | [UiMascots.cs](../source/UiMascots.cs) 让毛色、眼睛和装饰共用进度。每轮 660 毫秒，按波纹到达时间提前 250 毫秒启动，最多等待 345 毫秒。连点时继续转动并加速，停下后以最后选择的主题收尾。不要在每次点击时重置进场延时。 |
| 猫咪图集 | [build_mascots.py](../tests/WindowMotion/build_mascots.py) 从 `source/HeartUi/peach_violet.png` 生成含 64 档表情的 `mascots.png`。双猫亮色保留原眼睛，暗色短横线沿两张脸各自的倾角。单猫沿中线上下开合。猫身、装饰阴影各自绘制，Zzz 在猫身后。更改切片时同步核对图集尺寸、坐标和 `UiAtlas.cs` 的资源名。 |
| 拖动及菜单过渡 | `DragHandle` 由 ImGui 在下一帧布局前移动窗口。弹窗内容按目标宽度排版，保留内部列表的纵向滚动。提示和二级菜单双向过渡共用一层底板，打开独立窗口不参与变形。 |
| 安装图标 | `source/GrabbySlappy.csproj`、包内 `GrabbySlappyUI.json` 和 UI 索引条目的 `IconUrl` 都指向 UI 分支的 `images/peach-cat.png`。仅在索引填写图标会导致安装后丢失。[发布脚本](../.github/publish-ui.py) 已检查三处一致。 |

## 配置与协议

- 同步了嘴唇定位、抱姿三轴旋转、保持布娃娃、软态摆动与偏移、空装备保留染色、统计管理和 `/slappy cum`。统计清零会影响两个版本共用的数据。
- 共享设置增加 `LipsOffset`、`LipsOffsetSet`、`CarryTurns`、`PermaDangle`、`PenisSwingSides`、`PenisSoftOut`、`PenisSoftUp`、`StatsOn`。保留普通版设置、分角色同步码、配对、授权和统计。旧抱姿位置按每槽 9 个姿势读取，再迁移到 12 个，旋转按当前姿势数保存。
- [SharedConfigStore.cs](../source/SharedConfigStore.cs) 仅将 `PurpleTheme`、`CorruptionClimax`、`CorruptionBreed`、`CorruptionArousal`、`CorruptionExposure` 写入 `GrabbySlappyUI/ui-settings.json`。两个版本只启用一个。存档冲突由用户选择来源。
- `lpo` 传嘴唇偏移，`cyr` 独立传抱姿旋转，`cys` 格式不变。`pd` 只在原数组末尾追加左右范围、向外偏移、向上偏移。接收旧端数据时检查缺失字段回退，避免沿用上一条消息的偏移。
- Corruption 四项联动仍默认关闭。保持 Exposure v1 的发送方身份、授权、真实命中去重及与 Cummy 的互斥处理。测试仅用合成数据。

## 回归验证

在 UI 工作树根目录运行。Windows 使用 .NET 10、Dalamud API 15、Python 3 和 Git。下面的 `--no-restore` 假设已完成依赖还原。`WireExposure` 需要 Git 在 `PATH` 上且能读取脚本列出的历史提交。`RoundTrip` 使用相邻 `fork/source` 的普通版，`ExposureContract` 需要脚本指定的兼容版 `Corruption.Core` 源码。

```cmd
set "DALAMUD_HOME=%APPDATA%\XIVLauncherCN\addon\Hooks\dev"
dotnet run --project tests\WindowMotion --no-restore -c Release
python -I tests\CarryRotation\run.py
python -I tests\RoundTrip\run.py
python -I tests\WireExposure\run.py
python -I tests\ExposureContract\run.py
python -I tests\SkinExposure\run.py
python -I tests\Alignment\run.py
for %T in (Bridge CorruptionEvents Link SharedConfig Startup) do dotnet run --project tests\%T --no-restore -c Release
```

最后一行适用于交互式 CMD，写入批处理文件时用 `%%T`。普通构建直接嵌入已有图集。仅在修改图集时运行 `python -I tests\WindowMotion\build_mascots.py`，需要 Pillow、NumPy 和 OpenCV，该命令会重写 `mascots.png`。

| 发布前检查 | 实测结果 |
| --- | --- |
| Release 重建 | 0 错误，18 个已有警告。DLL、调试符号和依赖与发布包一致。构建清单为 `0.1.1298.0`，正式包内清单规范为 `0.1.1298`。 |
| 窗口与菜单 | 60 组拖动、40 组弹窗，共 7,120 帧。另有 128 组菜单过渡、50 组淡出检查。全部通过。 |
| 前景换色 | [OverlayReveal.cs](../tests/WindowMotion/OverlayReveal.cs) 双向检查提示、右键菜单、下拉框，共 108 帧圆弧穿过底板。覆盖共享前景前后内容隔离及 16 位索引分批。 |
| 多窗口与连点 | [ThemeReveal.cs](../tests/WindowMotion/ThemeReveal.cs) 覆盖 20、60、120 帧每秒，最多 10 圈重叠，含迷你条和设置横幅交替点击、窗口移动。 |
| 配置、授权和收发 | `RoundTrip` 69/69、`SharedConfig` 39/39、`Startup` 10/10、`Bridge` 25 项、`CorruptionEvents` 13/13、`Link` 69 项通过。`WireExposure` 覆盖 9 个版本、81 个有向组合、2,268 个数据包和 12 个边界场景。 |

离线检查不覆盖实际游戏帧率或真实多人联机。实机复核时可同时打开主页和设置，鼠标停在左上角猫咪上来回切换。观察提示底板和文字是否沿同一条弧线换色，再试快速连点、拖动窗口、展开染色面板和收回右下角菜单。

## 找回旧包

`ui-purple` 的发布附件会被下一版替换，URL 中的版本参数不能固定旧内容。需要复现本版时，在 Windows CMD 中从固定提交导出到新的空目录，并对照上表校验散列。

```cmd
git show a60dae37226aee90a6691a8f3c7d0664cb9fdad7:latest.zip > UI-0.1.1298.zip
certutil -hashfile UI-0.1.1298.zip SHA256
```

如需面向订阅用户修复已发布的内容，应提高版本号并重新走发布校验。不要覆盖同版本的不同构建或回退共享索引。参见 [UI 发布流程](../TRANSLATION.md#ui-重做版发布)。
