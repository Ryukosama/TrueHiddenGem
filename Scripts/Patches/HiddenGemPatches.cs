using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace TrueHiddenGem.Scripts.Patches;

/// <summary>
/// 原版“未掘宝石”的替换实现。
///
/// 改动范围（只针对 HIDDEN_GEM 这一张卡）：
///  1. 重放层数固定为 3；升级不再 +1，升级只取消“没有重放”的限制。
///  2. 随机范围从“你的抽牌堆”改为“目标玩家的手牌 + 抽牌堆 + 弃牌堆”。
///  3. 单人模式自动以自己为目标；多人模式可以指向自己或队友。
///  4. 目标是自己时，正在打出的这张“未掘宝石”本身也进入随机池。
///  5. 保留原版对不可打出、状态、诅咒的排除，以及优先攻击/技能/能力牌的选牌倾向。
/// </summary>
internal static class HiddenGemPatches
{
    private const int ReplayAmount = 3;

    private static readonly FieldInfo? OwnerField =
        AccessTools.Field(typeof(CardModel), "_owner");

    /// <summary>原版字段 <c>CardModel._owner</c> 不经过 AssertMutable，可在属性 getter 中安全读取。</summary>
    private static Player? GetOwner(CardModel card)
    {
        return OwnerField?.GetValue(card) as Player;
    }

    private static bool IsMultiplayer(CardModel card)
    {
        Player? owner = GetOwner(card);
        return owner != null && owner.RunState.Players.Count > 1;
    }

    /// <summary>重放层数固定为 3，基础版和升级版一致。</summary>
    [HarmonyPatch(typeof(HiddenGem), "get_CanonicalVars")]
    private static class CanonicalVarsPatch
    {
        private static bool Prefix(ref IEnumerable<DynamicVar> __result)
        {
            __result = new[] { new IntVar("Replay", ReplayAmount) };
            return false;
        }
    }

    /// <summary>升级不再增加重放层数；升级差异由描述里的 IfUpgraded 和目标过滤体现。</summary>
    [HarmonyPatch(typeof(HiddenGem), "OnUpgrade")]
    private static class OnUpgradePatch
    {
        private static bool Prefix()
        {
            return false;
        }
    }

    /// <summary>
    /// 单人模式保持 Self（无需选目标，自动作用于自己）；
    /// 多人模式改为 AnyAlly，使目标选择 UI 能指向队友。
    /// 鼠标/触屏下另外允许指向自己，见 <see cref="MouseSelfTargetPatch"/>。
    /// </summary>
    [HarmonyPatch(typeof(CardModel), "get_TargetType")]
    private static class TargetTypePatch
    {
        private static void Postfix(CardModel __instance, ref TargetType __result)
        {
            if (__instance is not HiddenGem)
            {
                return;
            }

            if (IsMultiplayer(__instance))
            {
                __result = TargetType.AnyAlly;
            }
        }
    }

    /// <summary>
    /// AnyAlly 在队友全部死亡时会令卡牌不可打出；本卡仍可对自己使用，
    /// 所以只清掉 NoLivingAllies 这一位，其它不可打出原因保持不变。
    /// </summary>
    [HarmonyPatch]
    private static class CanPlayPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(
                typeof(CardModel),
                "CanPlay",
                new[] { typeof(UnplayableReason).MakeByRefType(), typeof(AbstractModel).MakeByRefType() });
        }

        private static void Postfix(
            CardModel __instance,
            ref bool __result,
            ref UnplayableReason reason,
            ref AbstractModel? preventer)
        {
            if (__result || __instance is not HiddenGem)
            {
                return;
            }

            if ((reason & UnplayableReason.NoLivingAllies) == 0)
            {
                return;
            }

            reason &= ~UnplayableReason.NoLivingAllies;
            if (reason == UnplayableReason.None)
            {
                __result = true;
                preventer = null;
            }
        }
    }

    /// <summary>
    /// 原版卡牌目标 UI 只把 AnyEnemy / AnyAlly 当作单体目标。
    /// 多人模式下本卡声明为 AnyAlly，这里在鼠标/触屏选择目标时把实际目标类型
    /// 换成 AnyPlayer，从而同时允许选择自己和队友。
    /// </summary>
    [HarmonyPatch(typeof(NMouseCardPlay), "SingleCreatureTargeting")]
    private static class MouseSelfTargetPatch
    {
        private static void Prefix(NMouseCardPlay __instance, ref TargetType targetType)
        {
            if (targetType != TargetType.AnyAlly)
            {
                return;
            }

            if (__instance.Holder?.CardNode?.Model is HiddenGem)
            {
                targetType = TargetType.AnyPlayer;
            }
        }
    }

    /// <summary>替换原版 OnPlay，改为在目标玩家的三个牌堆中随机选牌。</summary>
    [HarmonyPatch(typeof(HiddenGem), "OnPlay")]
    private static class OnPlayPatch
    {
        private static bool Prefix(
            HiddenGem __instance,
            PlayerChoiceContext choiceContext,
            CardPlay cardPlay,
            ref Task __result)
        {
            __result = RunOnPlayAsync(__instance, cardPlay);
            return false;
        }

        private static async Task RunOnPlayAsync(HiddenGem gem, CardPlay cardPlay)
        {
            try
            {
                await CreatureCmd.TriggerAnim(
                    gem.Owner.Creature,
                    "Cast",
                    gem.Owner.Character.CastAnimDelay);

                // 单人模式没有目标，作用于自己；多人模式使用选中的玩家。
                Player targetPlayer = cardPlay.Target?.Player ?? cardPlay.Player;

                List<CardModel> cards = CardPile.GetCards(
                    targetPlayer,
                    PileType.Hand,
                    PileType.Draw,
                    PileType.Discard).ToList();

                // 正在打出的这张牌位于 Play 牌堆，不在上面三个牌堆中；
                // 只有目标就是自己时才把它补进随机池。
                if (ReferenceEquals(targetPlayer, gem.Owner) && !cards.Contains(gem))
                {
                    cards.Add(gem);
                }

                List<CardModel> eligible = cards.Where(card => IsEligible(gem, card)).ToList();
                if (eligible.Count == 0)
                {
                    return;
                }

                // 原版倾向在攻击/技能/能力中随机；没有这类牌时才退回其它可打出牌。
                List<CardModel> preferred = eligible
                    .Where(card => card.Type is CardType.Attack or CardType.Skill or CardType.Power)
                    .ToList();
                IEnumerable<CardModel> pool = preferred.Count > 0 ? preferred : eligible;

                CardModel? chosen = cardPlay.Player.RunState.Rng.CombatCardSelection.NextItem(pool);
                if (chosen == null)
                {
                    return;
                }

                chosen.BaseReplayCount += gem.DynamicVars["Replay"].IntValue;

                // 选到自己时不预览：这张牌正在打出，避免生成一张重复的悬浮卡面。
                if (!ReferenceEquals(chosen, gem))
                {
                    CardCmd.Preview(chosen);
                }

                Log.Info(
                    $"[TrueHiddenGem] {gem.Owner.NetId} 的未掘宝石使 "
                    + $"{targetPlayer.NetId} 的 {chosen.Id.Entry} 获得重放："
                    + $"{chosen.BaseReplayCount}（升级：{gem.IsUpgraded}）");
            }
            catch (Exception ex)
            {
                // 卡牌效果出错时只记录日志，不让异常中断战斗动作队列。
                Log.Error($"[TrueHiddenGem] OnPlay 执行失败: {ex}");
            }
        }

        /// <summary>原版过滤条件，作用范围扩展到三个牌堆和这张牌自己。</summary>
        private static bool IsEligible(HiddenGem gem, CardModel card)
        {
            if (card.Keywords.Contains(CardKeyword.Unplayable))
            {
                return false;
            }

            if (card.Type is CardType.Status or CardType.Curse)
            {
                return false;
            }

            // 基础版：目标必须没有重放；升级版取消这一限制。
            if (!gem.IsUpgraded && card.GetEnchantedReplayCount() > 0)
            {
                return false;
            }

            return true;
        }
    }
}
