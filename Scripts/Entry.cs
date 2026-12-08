using System.Reflection;
using Godot.Bridge;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using TrueHiddenGem.Scripts.Compatibility;

namespace TrueHiddenGem.Scripts;

/// <summary>
/// 模组入口。游戏会扫描程序集里带 [ModInitializer] 特性的类型，
/// 并调用该特性参数中指定名字的静态初始化方法。
/// 本模组不新增卡牌，只通过 Harmony 修改原版“未掘宝石”的行为和文案。
/// </summary>
[ModInitializer(nameof(Init))]
public static class Entry
{
    /// <summary>模组 ID，必须与 TrueHiddenGem.json 里的 id 完全一致。</summary>
    public const string ModId = "TrueHiddenGem";

    /// <summary>Harmony 实例，供本程序集内的补丁类使用。</summary>
    public static readonly Harmony Harmony = new($"sts2.mod.{ModId}");

    /// <summary>初始化入口。会在游戏启动、模组被加载时调用一次。</summary>
    public static void Init()
    {
        try
        {
            // 补丁类都写在本程序集里，PatchAll 会自动收集。
            // 这里只改运行中的原版卡牌，不向卡池注册任何新内容。
            Harmony.PatchAll(Assembly.GetExecutingAssembly());

            // 可选：如果安装了 RandomForeseer，则替换它对 HiddenGem 的旧预测镜像。
            RandomForeseerCompatibility.Install(Harmony);

            // 纯 C# 模组也保留 Godot 脚本查找，避免以后添加场景时出现脚本类型不可见。
            ScriptManagerBridge.LookupScriptsInAssembly(typeof(Entry).Assembly);

            Log.Info($"[{ModId}] 初始化完成：未掘宝石补丁已注册。");
        }
        catch (Exception ex)
        {
            // 初始化失败不该拖垮整个游戏，但要把原因写进日志方便排查。
            Log.Error($"[{ModId}] 初始化失败: {ex}");
        }
    }
}
