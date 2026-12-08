# 真正的未掘宝石 / TRUE Hidden Gem

修改“未掘宝石”卡牌：1费，无色，稀有，目标的一张没有重放的随机牌获得3层重放。升级后：1费，无色，稀有，目标的一张随机牌获得3层重放。

具体修改：

1. 去除只能在抽牌堆生效的限制，使其可以在手牌、抽牌堆、弃牌堆中随机，包括这张牌自己。
2. 使这张牌在多人模式可以指向队友。
3. 升级后去除重放限制。

已适配随机数预测/RandomForeseer。

不新增卡牌，卡面、费用、类型、稀有度和立绘仍沿用原版。

## 效果

| | 费用 | 类型 | 稀有度 | 目标 | 效果 |
|---|---|---|---|---|---|
| 基础 | 1 | 技能 | 稀有 | 目标玩家 | 目标的一张**没有重放**的随机牌获得 **3 层重放** |
| 升级 | 1 | 技能 | 稀有 | 目标玩家 | 目标的一张随机牌获得 **3 层重放**（不再要求没有重放） |

卡面文案严格使用上述短句，不额外写出“手牌/抽牌堆/弃牌堆”；完整随机范围见下方说明。

- 随机范围包含目标玩家的手牌、抽牌堆、弃牌堆；目标是自己时，正在打出的“未掘宝石”本身也会进入随机池。
- 单人模式自动以自己为目标，不需要额外选目标。
- 多人模式下，鼠标/触屏可以选择自己或任一队友；卡牌目标类型会从原版 `Self` 动态切换为 `AnyAlly`，并在鼠标选目标时临时扩展为 `AnyPlayer`。
- 保留原版过滤：排除不可打出、状态、诅咒牌，并优先在攻击/技能/能力牌中随机；没有这类牌时才回退到其它可打出牌。
- 基础版与升级版的重放层数都是 3；升级只取消“没有重放”的限制。

## 与随机数预测 / RandomForeseer 的兼容

- 这是**可选兼容**，不安装 RandomForeseer 也能正常使用；本模组没有新增硬依赖。
- 检测到 RandomForeseer 后，本模组会接管它对原版 `HiddenGem` 的固定预测镜像，按**目标玩家的手牌/抽牌堆/弃牌堆 + 本牌自己**重新模拟随机结果，并遵守基础/升级的“没有重放”过滤。
- 不修改 RandomForeseer 的文件；通过反射访问其内部预测状态。RandomForeseer 更新导致方法不匹配时只记录警告，不会影响战斗和本牌效果。
- 已验证环境：RandomForeseer 0.18.0 + RitsuLib 0.6.17 + 游戏 0.114.0。

## 安装

1. 需要《杀戮尖塔 2》**0.114.0**（构建与验证版本）。
2. 把整个 `TrueHiddenGem` 文件夹放到：

   ```text
   <游戏目录>\mods\TrueHiddenGem\
   ```

3. 文件夹中应包含：

   ```text
   TrueHiddenGem.dll
   TrueHiddenGem.json
   TrueHiddenGem.pck
   ```

4. 启动游戏，在模组列表中启用“真正的未掘宝石 / TRUE Hidden Gem”。

没有其它模组依赖。若其它模组也修改 `HiddenGem` 的同一批方法，可能发生行为覆盖。RandomForeseer 兼容为可选的运行时适配，不要求安装。

## 构建

需要 .NET 9 SDK、游戏目录和 Godot 4.5.1 Mono（仅用于打包本地化 PCK）。

```powershell
# 1. 编译 DLL
dotnet build TrueHiddenGem.csproj -c Release -p:Sts2Dir="<游戏目录>"

# 2. 用 Godot 4.5.1 Mono 打开本目录，导出 "Windows Desktop" PCK
#    输出：Build\TrueHiddenGem.pck
#    export_presets.cfg 已包含 TrueHiddenGem/localization/*

# 3. 部署（或直接使用 Release 页提供的 DLL/JSON/PCK）
#    mods\TrueHiddenGem\TrueHiddenGem.dll
#    mods\TrueHiddenGem\TrueHiddenGem.json
#    mods\TrueHiddenGem\TrueHiddenGem.pck
```

`TrueHiddenGem.json` 中的 `has_pck` 必须为 `true`，游戏才会加载本地化覆盖。Release 页提供与当前源码对应的预构建版本。

## 已知限制

- **手柄/控制器**：多人模式下当前只能选队友，不能选自己；单人模式不受影响。鼠标/触屏可以选自己或队友。
- **RandomForeseer 兼容跟版本绑定**：当前按 0.18.0 的内部镜像方法适配；RandomForeseer 大版本更新后可能需要重新对拍。适配失败时原版预测可能回退，详见日志。
- **多人联机未做双客户端实测**：目标选择、随机池和重放写入使用的是同一条确定性战斗逻辑；代码路径已对照 0.114.0 反编译源码检查，但本次只在单人隔离环境实机验证。
- 基础版选到“未掘宝石”自己时，本回合不会立刻追加打出次数（打出次数在 `OnPlay` 之前已经生成）；它会带着 3 层重放进入弃牌堆，下次打出时生效。
