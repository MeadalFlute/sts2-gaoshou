using System.Collections.Generic;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Cards.DynamicVars;
using System.Linq;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using Gaoshou.Relics;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Powers;

// 临时敏捷（自定义）：等同于敏捷，但：
//  - 回合结束时：移除等量敏捷，然后本层数减半。
//  - 回合开始时：由 AfterSideTurnStart 把剩余层数对应的敏捷补回（per-owner，多人安全）。
// 与临时力量同构，调用侧统一走静态助手 GrantAsync（敏捷 + 临时敏捷一起授予）。
[RegisterPower]
public sealed class GaoshouTemporaryDexterityPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override PowerAssetProfile AssetProfile => new(
        IconPath: $"{Entry.ResPath}/images/powers/temp_dexterity.png",
        BigIconPath: $"{Entry.ResPath}/images/powers/temp_dexterity.png");

    /// <summary>
    /// 授予临时敏捷：必须同时授予等量敏捷（回合结束会移除等量敏捷）。
    /// </summary>
    public static async Task GrantAsync(PlayerChoiceContext choiceContext, Creature target, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (amount <= 0)
            return;

        // 遵循古道：持有该能力 → 改为 +1 基础敏捷（不获得临时敏捷）。
        // 【2026-12-10 增强】不再消耗辉星（原「且辉星>=1 / 消耗1辉星」的判定已停用，代码保留以便回调）。
        if (target.Player != null
            && target.Powers.OfType<OldWayPower>().FirstOrDefault() is { } oldWay
            /* 原判定（已停用，勿删）：
            && target.Player.PlayerCombatState!.Stars >= oldWay.DynamicVars.GetRequired<IntVar>("StarCost").IntValue
            */)
        {
            // 原实现（已停用，勿删）：
            // await PlayerCmd.LoseStars(oldWay.DynamicVars.GetRequired<IntVar>("StarCost").IntValue, target.Player);
            await PowerCmd.Apply<DexterityPower>(new ThrowingPlayerChoiceContext(), target,
                oldWay.DynamicVars.GetRequired<IntVar>("GainAmount").BaseValue, applier, cardSource, true);
            return;
        }

        await PowerCmd.Apply<DexterityPower>(new ThrowingPlayerChoiceContext(), target, amount, applier, cardSource, true);
        await PowerCmd.Apply<GaoshouTemporaryDexterityPower>(choiceContext, target, amount, applier, cardSource);
    }

    // 回合结束（本方回合）：移除等量敏捷，然后本层数减半。
    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side,
        IEnumerable<Creature> participants)
    {
        // ⚠️ 整体 try/catch：引擎回合钩子抛异常 = 回合推进停住 = 卡死 ✗（2026-09-30 实测同款）
        try
        {
            if (side != Owner.Side || !GaoshouTemporaryStrengthPower.ContainsParticipant(participants, Owner))
                return;

            // 神经超频器：持有且 >3 层 → 本回合授予的敏捷照常全额移除（回合开始会按剩余层数补回），
            // 只是层数只减 1（不再减半），代价是失去 1 点生命。
            // 注意这里必须用 -Amount：若只扣 1 点，下回合 AfterSideTurnStart 又会补回 Amount 点，敏捷会无限膨胀。
            // ⚠️ 原写法是 `Owner.Player?.Relics.Any(r => r is Sandevistan)` —— **闭包 lambda** ✗（会卡死的那类 IL ✗）
            //    ⇒ 改成**显式循环**（无 lambda / 无 LINQ / 无闭包 ✓）
            if (Amount > 3 && Owner.Player != null && GaoshouTemporaryStrengthPower.HasSandevistan(Owner.Player))
            {
                await PowerCmd.Apply<DexterityPower>(choiceContext, Owner, -Amount, Owner, null);
                Amount -= 1;
                InvokeDisplayAmountChanged();
                await CreatureCmd.Damage(choiceContext, Owner, 1m,
                    ValueProp.Unblockable | ValueProp.Unpowered | ValueProp.Move, Owner, null, null);
                return;
            }

            await PowerCmd.Apply<DexterityPower>(choiceContext, Owner, -Amount, Owner, null);
            var halved = (int)System.Math.Floor(Amount / 2m);
            if (halved <= 0)
            {
                await PowerCmd.Remove(this);
                return;
            }

            Amount = halved;
        }
        catch (System.Exception e)
        {
            Entry.WarnHookOnce(ref _turnEndWarned, "[TempDexterity] AfterSideTurnEnd skipped after an error", e);
        }
    }

    private static bool _turnEndWarned;

    // 回合开始（本方回合）：把剩余层数对应的敏捷补回（多人时只在自身回合开始补发）。
    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        try
        {
            if (side != Owner.Side || !GaoshouTemporaryStrengthPower.ContainsParticipant(participants, Owner))
                return;
            if (Amount <= 0)
                return;

            await PowerCmd.Apply<DexterityPower>(new ThrowingPlayerChoiceContext(), Owner, Amount, Owner, null);
        }
        catch (System.Exception e)
        {
            Entry.WarnHookOnce(ref _turnStartWarned, "[TempDexterity] AfterSideTurnStart skipped after an error", e);
        }
    }

    private static bool _turnStartWarned;
}