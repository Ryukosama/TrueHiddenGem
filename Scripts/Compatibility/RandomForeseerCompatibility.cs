using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Random;

namespace TrueHiddenGem.Scripts.Compatibility;

/// <summary>
/// 可选的 RandomForeseer（随机数预测）适配。
///
/// RandomForeseer 的预测器为原版 HiddenGem 写死了一个“只从抽牌堆选牌”的镜像方法
/// CardSelectionCardMirrors.HiddenGemOnPlay。本模组把实际效果改成三个牌堆 + 目标玩家 + 包含自己，
/// 如果不处理，RandomForeseer 会继续按原版方式显示错误预测。
///
/// 本类通过 Harmony 替换该镜像方法的执行：不引用 RandomForeseer 程序集，全部用反射访问它的
/// 内部模拟状态，因此 RandomForeseer 未安装或版本不匹配时不会影响本模组。
/// </summary>
internal static class RandomForeseerCompatibility
{
    private const string MirrorTypeName =
        "RandomForeseer.InCombat.Mirrors.Cards.OnPlay.CardSelectionCardMirrors";

    private const string MirrorMethodName = "HiddenGemOnPlay";

    private static bool _installed;
    private static bool _subscribed;
    private static int _loggedPredictions;

    private static MethodInfo? _getKeywords;
    private static Type? _predictedCardType;

    public static void Install(Harmony harmony)
    {
        TryPatch(harmony);
        if (_installed || _subscribed)
        {
            return;
        }

        _subscribed = true;
        AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
        Log.Info("[TrueHiddenGem] 未检测到 RandomForeseer；将在它加载后尝试适配。");
    }

    private static void OnAssemblyLoad(object? sender, AssemblyLoadEventArgs args)
    {
        try
        {
            if (_installed)
            {
                return;
            }

            Assembly assembly = args.LoadedAssembly;
            if (!string.Equals(assembly.GetName().Name, "RandomForeseer", StringComparison.Ordinal))
            {
                return;
            }

            TryPatch(Entry.Harmony);
        }
        catch (Exception ex)
        {
            Log.Error($"[TrueHiddenGem] RandomForeseer 延迟适配失败: {ex}");
        }
    }

    private static void TryPatch(Harmony harmony)
    {
        if (_installed)
        {
            return;
        }

        Type? mirrorType = AccessTools.TypeByName(MirrorTypeName);
        if (mirrorType == null)
        {
            return;
        }

        MethodInfo? target = mirrorType
            .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .FirstOrDefault(method => method.Name == MirrorMethodName
                && method.GetParameters().Length == 2);

        if (target == null)
        {
            Log.Warn($"[TrueHiddenGem] 找到 RandomForeseer 的 {MirrorTypeName}，但找不到 {MirrorMethodName}；跳过预测适配。");
            _installed = true;
            return;
        }

        MethodInfo prefix = typeof(RandomForeseerCompatibility).GetMethod(
            nameof(Prefix),
            BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new InvalidOperationException("Cannot find RandomForeseer compatibility prefix.");

        harmony.Patch(target, prefix: new HarmonyMethod(prefix));
        _predictedCardType = AccessTools.TypeByName("RandomForeseer.Common.PredictedCard");
        Type? extensionType = AccessTools.TypeByName(
            "RandomForeseer.InCombat.Simulation.CombatPredictedCardExtensions");
        _getKeywords = extensionType == null ? null : AccessTools.Method(extensionType, "GetKeywords");

        _installed = true;
        if (_subscribed)
        {
            AppDomain.CurrentDomain.AssemblyLoad -= OnAssemblyLoad;
            _subscribed = false;
        }

        Log.Info("[TrueHiddenGem] 已接管 RandomForeseer 的 HiddenGem 预测镜像。");
    }

    /// <summary>
    /// Harmony prefix。使用 object[] 参数是为了在编译期不依赖 RandomForeseer 的内部类型。
    /// 返回 false 表示跳过 RandomForeseer 原始的“只抽牌堆”预测。
    /// </summary>
    private static bool Prefix(object[] __args)
    {
        try
        {
            if (__args.Length < 2 || __args[0] is not HiddenGem card || __args[1] == null)
            {
                return true;
            }

            Simulate(card, __args[1]);
            return false;
        }
        catch (Exception ex)
        {
            // 预测失败不应影响战斗本身。退回 RandomForeseer 的原逻辑，避免完全不显示预测。
            Log.Error($"[TrueHiddenGem] RandomForeseer HiddenGem 预测适配失败: {ex}");
            return true;
        }
    }

    private static void Simulate(HiddenGem card, object context)
    {
        Type contextType = context.GetType();
        object? cardPlayObject = GetProperty(context, "CardPlay");
        if (cardPlayObject is not CardPlay cardPlay)
        {
            return;
        }

        // 预测时若还没有选中目标，RandomForeseer 会先解析第一个合法目标；
        // 单人模式下 target 为 null，此时目标就是出牌者自己。
        Player targetPlayer = cardPlay.Target?.Player ?? cardPlay.Player;

        object? simulator = GetProperty(context, "Simulator");
        object? state = GetProperty(context, "State");
        if (simulator == null || state == null)
        {
            return;
        }

        object? targetState = InvokeGetPlayerState(state, targetPlayer);
        if (targetState == null)
        {
            return;
        }

        var candidates = new List<object>();
        AddPileCards(candidates, targetState, "Hand");
        AddPileCards(candidates, targetState, "DrawPile");
        AddPileCards(candidates, targetState, "DiscardPile");

        object? selfCard = GetProperty(context, "Card");
        if (selfCard != null
            && ReferenceEquals(targetPlayer, card.Owner)
            && !candidates.Any(candidate => ReferenceEquals(candidate, selfCard)))
        {
            candidates.Add(selfCard);
        }

        if (_predictedCardType == null)
        {
            _predictedCardType = AccessTools.TypeByName("RandomForeseer.Common.PredictedCard");
        }

        if (_predictedCardType == null)
        {
            return;
        }

        List<object> eligible = candidates.Where(candidate => IsEligible(card, candidate, simulator)).ToList();
        if (eligible.Count == 0)
        {
            return;
        }

        List<object> preferred = eligible
            .Where(candidate => GetPreview(candidate)?.Type is CardType.Attack or CardType.Skill or CardType.Power)
            .ToList();
        List<object> pool = preferred.Count > 0 ? preferred : eligible;

        object? rngObject = GetProperty(GetProperty(context, "Rng"), "CombatCardSelection");
        if (rngObject is not Rng rng)
        {
            return;
        }

        int index = rng.NextInt(0, pool.Count);
        object chosen = pool[index];
        CardModel? mutablePreview = GetMutablePreview(chosen);
        if (mutablePreview == null)
        {
            return;
        }

        mutablePreview.BaseReplayCount += card.DynamicVars["Replay"].IntValue;
        RecordSelection(simulator, chosen);

        if (_loggedPredictions < 5)
        {
            _loggedPredictions++;
            Log.Info($"[TrueHiddenGem] RandomForeseer 预测 HiddenGem 选中 {mutablePreview.Id.Entry}"
                + $"（目标玩家 NetId={targetPlayer.NetId}，候选 {pool.Count}，升级={card.IsUpgraded}）。");
        }
    }

    private static bool IsEligible(HiddenGem card, object predictedCard, object simulator)
    {
        CardModel? preview = GetPreview(predictedCard);
        if (preview == null)
        {
            return false;
        }

        if (preview.Type is CardType.Status or CardType.Curse)
        {
            return false;
        }

        if (HasUnplayableKeyword(predictedCard, simulator, preview))
        {
            return false;
        }

        if (!card.IsUpgraded && preview.GetEnchantedReplayCount() > 0)
        {
            return false;
        }

        return true;
    }

    private static bool HasUnplayableKeyword(object predictedCard, object simulator, CardModel preview)
    {
        if (_getKeywords != null)
        {
            try
            {
                object? result = _getKeywords.Invoke(null, new[] { predictedCard, simulator });
                if (result is IReadOnlySet<CardKeyword> keywords)
                {
                    return keywords.Contains(CardKeyword.Unplayable);
                }
            }
            catch
            {
                // 忽略反射失败，退回真实卡面的关键字。
            }
        }

        return preview.Keywords.Contains(CardKeyword.Unplayable);
    }

    private static void RecordSelection(object simulator, object chosen)
    {
        object? history = GetProperty(simulator, "History");
        if (history == null || _predictedCardType == null)
        {
            return;
        }

        MethodInfo? cardsSelected = history.GetType().GetMethod("CardsSelected");
        if (cardsSelected == null)
        {
            return;
        }

        Array array = Array.CreateInstance(_predictedCardType, 1);
        array.SetValue(chosen, 0);
        cardsSelected.Invoke(history, new object[] { array });
    }

    private static void AddPileCards(List<object> cards, object playerState, string pilePropertyName)
    {
        object? pile = GetProperty(playerState, pilePropertyName);
        object? cardsObject = pile == null ? null : GetProperty(pile, "Cards");
        if (cardsObject is not IEnumerable enumerable)
        {
            return;
        }

        foreach (object? card in enumerable)
        {
            if (card != null)
            {
                cards.Add(card);
            }
        }
    }

    private static object? InvokeGetPlayerState(object state, Player player)
    {
        try
        {
            MethodInfo? method = state.GetType().GetMethod("GetPlayerCombatState");
            return method?.Invoke(state, new object[] { player });
        }
        catch
        {
            return null;
        }
    }

    private static CardModel? GetPreview(object predictedCard)
    {
        return GetProperty(predictedCard, "Preview") as CardModel;
    }

    private static CardModel? GetMutablePreview(object predictedCard)
    {
        return GetProperty(predictedCard, "MutablePreview") as CardModel;
    }

    private static object? GetProperty(object? instance, string propertyName)
    {
        if (instance == null)
        {
            return null;
        }

        PropertyInfo? property = instance.GetType().GetProperty(
            propertyName,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        return property?.GetValue(instance);
    }
}
