# 0002 RandomForeseer 兼容方式

日期：2026-12-08

## 问题

RandomForeseer 0.18.0 在 `CardSelectionCardMirrors.HiddenGemOnPlay` 中为原版“未掘宝石”写死了预测逻辑：

- 只看抽牌堆；
- 总是要求目标牌没有重放；
- 不包含本牌自己。

本模组把实际效果改成三个牌堆、目标玩家、包含自己，并在升级后取消“没有重放”限制。若不处理，RandomForeseer 会显示错误的预测结果。

## 方案

采用**可选的运行时兼容补丁**：

- 本模组不引用 RandomForeseer 程序集，也不修改它的文件。
- 启动时尝试查找该类型；如果 RandomForeseer 尚未加载，监听 `AssemblyLoad`，在其真实程序集加载后补丁。
- 用 Harmony 替换 `HiddenGemOnPlay` 的执行；prefix 通过 `object[] __args` 和反射读取 RandomForeseer 的内部模拟状态。
- 按本模组的真实规则重新过滤、随机、写入预测的 `BaseReplayCount`，并记录 `CardsSelected`。
- RandomForeseer 未安装、版本不匹配或反射失败时：记录日志并退回原逻辑，不崩溃、不影响实际战斗。

## 被否决方案

- **修改 RandomForeseer 的 DLL**：侵犯第三方模组分发边界，Workshop 更新会覆盖，且用户未安装时无意义。
- **把 RandomForeseer 设为硬依赖**：本模组不需要它也能玩，硬依赖会让未安装者无法加载。
- **只禁用 HiddenGem 预测**：实现简单，但用户明确要求“适配”，仅关闭预测无法显示正确随机结果。

## 边界

- 兼容绑定 RandomForeseer 0.18.0 的内部方法名、上下文属性和模拟 API。该模组更新后需要重新对拍。
- 只在预测层工作，不改变实际卡牌效果；实际效果仍由 `HiddenGemPatches` 的 `OnPlay` 完成。
- 多人目标预测与双客户端一致性未实测。

## 证据

- RandomForeseer 0.18.0 反编译：`11-缓存文件存放区(定期清理\RandomForeseer-0.18-src\`
- 兼容验证记录：`测试记录\2026-12-08-RandomForeseer适配.md`
