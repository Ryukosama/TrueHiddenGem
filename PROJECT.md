# 真正的未掘宝石 / TRUE Hidden Gem

- 模组 ID：`TrueHiddenGem`
- 作者：Ryukosama
- 目标游戏版本：0.114.0
- 项目类型：原生 C# 模组（Harmony 运行时补丁 + 本地化 PCK）
- 当前阶段：v1.0.0，功能完成，单人隔离环境已验证

## 目标

修改原版无色稀有技能牌“未掘宝石”（`HIDDEN_GEM`）：

- 基础：1 费，无色，稀有；卡面文案“目标的一张没有重放的随机牌获得 3 层重放。”实际随机范围为目标的 Hand/Draw/Discard 三堆。
- 升级：1 费，无色，稀有；卡面文案“目标的一张随机牌获得 3 层重放。”（取消“没有重放”限制）。
- 单人自动以自己为目标；多人可以指向自己或队友。
- 目标为自己时，正在打出的这张“未掘宝石”本身也可以被随机选中。
- 保留原版对不可打出、状态、诅咒的排除，以及优先攻击/技能/能力牌的倾向。

## 已完成

- Harmony 补丁替换 `HiddenGem` 的 `CanonicalVars`、`OnUpgrade`、`OnPlay`。
- 动态 `TargetType`：单人 `Self`，多人 `AnyAlly`；鼠标选目标时扩展为 `AnyPlayer`，允许选自己。
- `CanPlay` 补丁：队友全部死亡时仍允许对自己使用。
- 可选 RandomForeseer 兼容：接管其三牌堆之外的旧 `HiddenGem` 预测镜像。
- 中英文本地化覆盖，通过 `TrueHiddenGem.pck` 提供。
- 构建、部署、PCK 打包和单人隔离验证。

## 关键实现

| 文件 | 作用 |
|---|---|
| `Scripts/Entry.cs` | 模组入口；`Harmony.PatchAll`；尝试安装 RandomForeseer 适配 |
| `Scripts/Patches/HiddenGemPatches.cs` | 所有卡牌行为补丁 |
| `Scripts/Compatibility/RandomForeseerCompatibility.cs` | 可选 RandomForeseer 预测镜像替换（反射，无编译期依赖） |
| `TrueHiddenGem/localization/zhs/cards.json` | 中文描述覆盖 |
| `TrueHiddenGem/localization/eng/cards.json` | 英文描述覆盖 |
| `TrueHiddenGem.json` | 清单；`has_pck: true` |
| `Build/TrueHiddenGem.pck` | 构建产物（Git 忽略） |

补丁点：

- `HiddenGem.get_CanonicalVars` → 重放固定为 3。
- `HiddenGem.OnUpgrade` → 跳过原版 +1 重放。
- `HiddenGem.OnPlay` → 在目标玩家的 Hand/Draw/Discard 中随机；目标为自己时补入正在打出的本牌。
- `CardModel.get_TargetType` → 多人时 `AnyAlly`，否则保持 `Self`。
- `CardModel.CanPlay(out reason, out preventer)` → 仅清除 `NoLivingAllies`。
- `NMouseCardPlay.SingleCreatureTargeting` → 本卡目标类型临时改为 `AnyPlayer`。
- 可选：`RandomForeseer.InCombat.Mirrors.Cards.OnPlay.CardSelectionCardMirrors.HiddenGemOnPlay` → 用本模组的三牌堆/目标玩家/自己/升级过滤重新模拟预测；RandomForeseer 未安装时跳过。

证据依据：

- 当前游戏版本源码：本地 0.114.0 反编译快照（不随本仓库发布）
- `MegaCrit.Sts2.Core.Models.Cards\HiddenGem.cs`
- `MegaCrit.Sts2.Core.Models\CardModel.cs`
- `MegaCrit.Sts2.Core.Nodes.Combat\NMouseCardPlay.cs`
- `MegaCrit.Sts2.Core.Nodes.Combat\NTargetManager.cs`
- `MegaCrit.Sts2.Core.Localization\LocManager.cs`（mod 本地化覆盖合并）
- 0.114.0 本地化提取：本地证据，可重建（不随本仓库发布）
- RandomForeseer 0.18.0 反编译：本地证据，可重建（不随本仓库发布）

## 验证记录

编译：

- `dotnet build` 通过，0 警告 0 错误。
- 产物：`bin\Release\net9.0\TrueHiddenGem.dll`。

PCK：

- PCK 生成并校验通过（2 个本地化条目）。
- 游戏日志出现 `Found loc table from mod: zhs cards.json. Merging with base loc table` 和 `eng cards.json`。
- 卡面文案改为“目标的一张没有重放的随机牌获得3层重放。/ 目标的一张随机牌获得3层重放。”后，重新打包 PCK 并二次实机确认基础/升级卡面。

单人隔离运行（仅启用本模组）：

- 卡面：费用 1、技能、标题“未掘宝石”；最终基础描述为“目标的一张没有重放的随机牌获得3层重放。”，升级描述为“目标的一张随机牌获得3层重放。”。
- 基础牌打出：日志 `STRIKE_IRONCLAD 获得重放：3（升级：False）`，预览卡显示“重放3”。
- 升级牌打出：日志 `DEFEND_IRONCLAD 获得重放：3（升级：True）`，升级卡面文本正确。
- 自选验证：牌组只保留 1 张 `HIDDEN_GEM` 和 1 张不可打出的“进阶之灾”，打出后日志 `HIDDEN_GEM 获得重放：3（升级：False）`，证明本牌可选中自己。

RandomForeseer 兼容（0.18.0 + RitsuLib 0.6.17）：

- 启动日志：`[TrueHiddenGem] 已接管 RandomForeseer 的 HiddenGem 预测镜像。`
- 基础牌悬停：预测选中 `DEFEND_IRONCLAD`，候选数 12（手牌 6 + 抽牌堆 5 + 本牌 1），与实际打出后的 `DEFEND_IRONCLAD 获得重放：3` 一致。
- 升级牌悬停：预测候选数 13，日志显示 `升级=True`，说明升级分支取消了“没有重放”的预测过滤。
- 预测覆盖层显示被选中卡牌及“重放3”。

未验证：

- 双客户端多人实机（目标选择、队友牌堆随机、预览可见性）。
- 手柄在多人模式选自己。
- 与其它同时修改 `HiddenGem` / 卡牌目标 UI 的模组的兼容性。

## 已知问题

- 手柄/控制器在多人模式下只能选队友；鼠标/触屏可选自己或队友。
- 本模组通过 Harmony 修改原版 `HiddenGem` 类型；其它模组若替换该卡或修改同一批方法，可能冲突。
- RandomForeseer 兼容绑定其 0.18.0 内部镜像方法；RandomForeseer 更新后若方法改名/改签名，适配会记录警告并可能回退旧预测，需要重新对拍。

## 项目专用约定

- 不新增卡牌、不进卡池；只修改原版 `HIDDEN_GEM`。
- 卡牌行为以当前游戏 `0.114.0` 程序集为准；升级版本时重新反编译并对拍方法签名。
- 本地化只覆盖 `HIDDEN_GEM.description`，标题保持原版。

## 常见指代

- 项目简称：真正的未掘宝石 / TRUE Hidden Gem / TrueHiddenGem
- 可复用实现关键词：原版卡牌 Harmony 替换、卡牌目标 AnyPlayer、`BaseReplayCount`、mod 本地化 PCK 覆盖

## 证据入口

- 源码：`Scripts\`
- 本地化与资源：`TrueHiddenGem\`
- 构建产物：`Build\`（Git 忽略）
- 任务、决策与测试记录：`任务记录\`、`决策记录\`、`测试记录\`

## 工具与数据位置

- 编译：`dotnet build TrueHiddenGem.csproj -c Release -p:Sts2Dir="<游戏目录>"`
- PCK：Godot 4.5.1 Mono 打开本目录，导出 "Windows Desktop" 到 `Build\TrueHiddenGem.pck`
- 反编译证据：本地 0.114.0 反编译快照（不随本仓库发布）
- 兼容依据：本地 RandomForeseer 0.18.0 反编译缓存（不随本仓库发布）

## Git

- 仓库：`https://github.com/Ryukosama/TrueHiddenGem`
- 分支：`main`；发布标签：`v1.0.0`
- 作者身份：`Ryukosama <Ryukosama@users.noreply.github.com>`
- 构建产物（DLL/PCK）通过 GitHub Release 发布，不进入源码提交。

## 发布

- GitHub Release：`https://github.com/Ryukosama/TrueHiddenGem/releases/tag/v1.0.0`
- Steam 创意工坊：`3852736868` — `https://steamcommunity.com/sharedfiles/filedetails/?id=3852736868`
- 创意工坊状态：公开设置，等待 Steam 审核（2026-12-08 上传）。
- 创意工坊语言：Simplified Chinese；标签：Cards。
- 更新时使用本地工作区 `Build\workshop\TrueHiddenGem\mod_id.txt`，或传 `-i 3852736868`。
