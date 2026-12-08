# 2026-12-08 RandomForeseer 兼容验证

## 环境

- 游戏：0.114.0
- 本模组：TrueHiddenGem 1.0.0（DLL 19456 字节，含兼容补丁）
- RandomForeseer：0.18.0，Workshop `3747531952`
- RitsuLib：0.6.17，Workshop `3747602295`
- 仅启用以上三个模组；语言 zhs

## 加载

```text
[INFO] [TrueHiddenGem] 未检测到 RandomForeseer；将在它加载后尝试适配。
[INFO] [TrueHiddenGem] 初始化完成：未掘宝石补丁已注册。
[INFO] [RandomForeseer.Loader] Host version v0.114.0; selected Mod variant 0.18.0 ...
[INFO] [TrueHiddenGem] 已接管 RandomForeseer 的 HiddenGem 预测镜像。
[INFO] [RandomForeseer] RandomForeseer initialized.
```

## 基础牌预测

悬停“未掘宝石”：

```text
[INFO] [TrueHiddenGem] RandomForeseer 预测 HiddenGem 选中 DEFEND_IRONCLAD（目标玩家 NetId=1，候选 12，升级=False）。
```

- 候选 12 = 手牌 6 + 抽牌堆 5 + 本牌自己 1。
- 预测覆盖层显示一张“防御”，并标注重放 3。
- 实际打出后：

```text
[INFO] [TrueHiddenGem] 1 的未掘宝石使 1 的 DEFEND_IRONCLAD 获得重放：3（升级：False）
```

预测与实际卡牌 ID 一致。

## 升级牌预测

控制台 `card HIDDEN_GEM` + `upgrade 5` 后悬停：

```text
[INFO] [TrueHiddenGem] RandomForeseer 预测 HiddenGem 选中 STRIKE_IRONCLAD（目标玩家 NetId=1，候选 13，升级=True）。
```

- 候选 13 = 当前手牌/抽牌堆/弃牌堆可用牌 + 本牌自己。
- 覆盖层显示“打击”，并标注重放 3。
- 说明兼容补丁走了升级分支（不再按“没有重放”过滤）。

## 结论

- RandomForeseer 不再使用其旧的原版“只抽牌堆”预测，改由本模组的三牌堆 + 目标玩家 + 自己 + 升级过滤逻辑生成预测。
- 预测在单人模式下与实际结果一致。
- 多人模式目标玩家预测、双客户端一致性未实测。
- 兼容绑定 RandomForeseer 0.18.0 的内部方法；该模组更新后需要重新对拍。

## 清理

- 关闭游戏后删除测试 `current_run.save`。
- 恢复测试前 `settings.save` 备份。
- 正式游戏目录中的本模组 DLL/PCK/清单保留。
