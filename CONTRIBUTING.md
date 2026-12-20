# 参与开发

基线为 tModLoader `v2026.10.3.1`、.NET 8、`net8.0`。对应的 `tMLMod.targets` 定义 `TML_2026_10`。两台游戏主机和 CT 107 应使用同一版本。

首次克隆后在仓库根目录执行 `./scripts/install-hooks.sh`。它只设置当前仓库的 `core.hooksPath`。需要 Git、Python 3 和 POSIX shell，Windows 可用 Git Bash。以下命令可在 Fish 中执行。

## NixOS aarch64 开发机

本机工作目录是 `~/dev/fracturedrefrain`。参考资料放在同级的 `~/dev/tmod-ref/`，只在本机查阅，禁止复制进仓库。

- `sdk/` 保留原版 `tMLMod.targets`、`tModLoader.dll`、`tModLoader.xml` 和完整的 `Libraries/` 层级。用 `cat ../tmod-ref/sdk/RELEASE_TAG` 核对版本。
- `ExampleMod/` 是同 tag 的官方示例源码。可查 `Content/Items/Weapons/ExampleSword.cs` 或 `Common/Configs/`，注意区分历史示例。
- `decompiled/Terraria/` 是本机 ILSpy 反编译结果。先查 XML 的公开 API，再按需追踪 `ModLoader/` 下的调用顺序。反编译结果可能有误，编译仍引用 SDK。

```fish
python3 scripts/check_mod.py
dotnet build -p:BuildMod=false
rg 'ModifyWeaponDamage' ../tmod-ref/sdk/tModLoader.xml ../tmod-ref/decompiled/Terraria/ModLoader
```

若本机未将 .NET 8 加入默认环境，可改用 `nix-shell -p dotnet-sdk_8 --run "dotnet build -p:BuildMod=false"`。项目依次查找 `$TML_SDK_DIR/tMLMod.targets`、`../tmod-ref/sdk/tMLMod.targets`、`../tModLoader.targets`。若 SDK 在别处可先执行 `set -gx TML_SDK_DIR /path/to/sdk`。离线编译只产出 DLL，不能用它代替游戏打包或试载。

## 游戏主机

在 Windows、Linux 或 macOS 上先启动 tML，从开发模组界面打开实际的 `ModSources/` 目录。在这里执行以下命令。

```fish
git clone git@github.com:AlohaHenrySCD/fracturedrefrain.git FracturedRefrain
cd FracturedRefrain
./scripts/install-hooks.sh
```

**游戏主机和 CT 107 打包路径必须以 `ModSources/FracturedRefrain` 结尾。** tML 用源码目录名生成内部名，必须与程序集、命名空间和本地化键大小写一致。`ModSources/tModLoader.targets` 由游戏生成。使用 Steam 安装时，避免用离线 SDK 覆盖游戏的 targets。

用开发模组界面的 **Build + Reload** 编译、打包并重载，启用 DragonLens，在测试世界刷出物品、生成靶子、看伤害，再返回调整。目标约 15 秒一轮，取决于机器和启用的模组。只改回响之刃倍率可在 Mod 配置里直接保存，无需重载。配方和联机同步另做验证。

## 两人协作

- `main` 是自动部署分支，按双人互信轻量协作，不卡人工审批：
  - **小改动**（文档、数值微调、明确小修）可直接推送 `main`。
  - **多步功能、半成品开发，或改动 `Common/`、网络包、存盘结构**时，从最新 `main` 切 `feat/<人-功能>` 提 PR，写清改了什么、测过什么。
  - 仓库已配置 `.github/workflows/pr-check-and-merge.yml`：同仓协作者的非 Draft PR 通过静态检查（`check_mod.py` 与禁推文件检查）后会自动 Squash Merge 并删分支，60 秒后由 CT 107 自动编译试载上线。想先等人看时，把 PR 设为 **Draft** 或加 `do-not-merge` 标签即可暂停自动合入。
- `exp/<实验名>` 仅供本地或游戏主机尝试。确定采用后从 `main` 新建功能分支，整理改动再合入。禁止将实验分支推向 GitHub 或 `origin`。
- 点子放 `board/`，按 README 从讨论、拍板到归档。只有确认实施的内容才进入 `docs/features/<slug>.md`，随代码更新规则和验证方法。
- 动共享文件前查活跃 PR 和文件列表，先协调包号、公共 Buff、掉落和钩子的归属。大类按功能拆成同一命名空间下的 `partial class`，同一个 override 只保留一个入口。见 `docs/contracts/`。

### 把实验送到游戏主机

主机和目录只在当前环境指定。源码方式要求游戏主机有专用 Git 裸仓库，另有游戏使用的工作副本。先在开发机提交实验分支，再执行以下命令。将占位路径换为自己的地址。

```fish
set -gx PLAYBOX_GIT user@host:/path/to/playbox.git
./scripts/push_to_playbox.sh branch
```

在游戏主机的 `FracturedRefrain` 工作副本把该裸仓库设为 `playbox` remote，执行 `git fetch playbox` 和 `git switch --track playbox/exp/demo`（替换实际分支名）。已有分支用 `git merge --ff-only playbox/exp/demo`，再 Build + Reload。

已有完整游戏环境打出的包时，也可以先退出目标游戏，再传包到专用测试用的 Mods 目录。此操作会覆盖同名文件。

```fish
set -gx PLAYBOX_MODS user@host:/path/to/Mods
./scripts/push_to_playbox.sh mod /path/to/FracturedRefrain.tmod
```

`pre-push` 检查源、目标分支和待推提交，拦截危险文件及无效的 `build.txt`。本地钩子只能防手滑，推送前仍要检查 diff，不能把凭据存入提交。

## 四层测试

1. 在开发机跑静态检查和离线编译。静态脚本检查元数据、同名 PNG 偶数尺寸、HJSON 非空和括号、PacketType 编号。它不执行 HJSON 解析或游戏逻辑。
2. 在 CT 107 用完整 tML 无头打包，用隔离的测试世界试载候选包，确认加载日志、模组名和版本。合并前测试不得替换正式服文件。
3. 在游戏主机用 DragonLens 和实际合成分别验证，按对应功能文档复测中英文、伤害、音画与配置。
4. 正式部署后两人连接 `mc.alohahenry.top:2444`，核对版本、同步、重连及存档。留意重复掉落、状态漂移和服务端异常。

## CT 107 发布和回滚

部署由仓库外的 CT 107 运维流程负责。按约定每 60 秒检查 `main`，发现新提交先编译再隔离试载。任一步失败都保留当前进程和旧包，查构建与试载日志。

试载成功后用 `say` 通知玩家，执行 `exit` 等待存档并正常退服。自动备份旧 `.tmod` 和大世界的配套存档（`.wld`、`.twld`），再换包启动。记录对应提交和备份时间。

上线异常时先暂停自动更新，保留故障现场，正常退服并恢复最近可用的包。只有世界损坏或不兼容时才在两人确认进度损失后恢复同一批次的世界文件。复测通过后，用 revert 提交修正 `main` 再恢复轮询，防止再次部署故障版本。
