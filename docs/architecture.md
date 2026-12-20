# 模组结构

`FracturedRefrain.cs` 是 tML 的 Mod 入口。内容由 tML 自动发现，根类只把自定义包转给 `Common/Net/PacketHandler.cs`。

- `Content/` 按内容类型组织。每个内容类配同路径同名 PNG。物品在 `SetDefaults` 定义基值，在 `AddRecipes` 注册配方，在运行时钩子应用动态修正。
- `Common/Configs/` 存放配置。服务端设置走 tML 自带同步，不重复发自定义包。共享逻辑和网络约定见 [共享钩子](contracts/shared-hooks.md) 和 [包登记](contracts/packets.md)。
- `Localization/<语言>/Mods.FracturedRefrain.<模块>.hjson` 的文件名已经包含键前缀。文件内只写相对键，英文是模板，简中同步维护。
- `docs/`、`board/`、`scripts/`、`.githooks/` 同时由项目文件和 `build.txt` 排除。新增开发目录时检查两条构建路径。

[回响之刃](features/refrain-blade.md) 展示了物品、配置与本地视觉的边界。构建环境、分支和发布见 [参与开发](../CONTRIBUTING.md)。
