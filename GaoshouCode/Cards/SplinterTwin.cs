using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using Gaoshou.Characters;
using Gaoshou.Keywords;
using STS2RitsuLib.Cards.DynamicVars;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Cards;

// 分裂双身：技能（稀有）。耗 2(1) 能量。在你打出下一张牌时，额外结算一次该牌（任意类型）。
// 增幅 1：弃置最多 1 张牌，随后这张牌（能力附身）重放。
// 【2026-12-10 重做】额外结算的效果改为**跨回合保留**（不再于回合结束移除）；升级效果由「增幅 1->2」改为「费用 -1」。
[RegisterCard(typeof(GaoshouCardPool))]
public sealed class SplinterTwin : ModCardTemplate
{
    private const int BaseEnergyCost = 2;
    private const CardType CardKind = CardType.Skill;
    private const CardRarity CardRarityValue = CardRarity.Rare;
    private const TargetType CardTarget = TargetType.Self;
    private const bool ShowInCardLibrary = true;

    public GaoshouCardColor CardColor => GaoshouCardColor.Purple;

    // 悬浮释义：增幅。
    protected override IEnumerable<IHoverTip> AdditionalHoverTips =>
    [
        HoverTipFactory.FromKeyword(GaoshouKeyword.Amplify),
    ];

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/cards/SplinterTwin.png");

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        // 「下 1 张牌」里的张数走变量：目前恒为 1，但按用户口径文案不写死数字。
        ModCardVars.Int("NextCards", 1),
        ModCardVars.Int("AmplifyCount", 1),
    ];

    public SplinterTwin() : base(BaseEnergyCost, CardKind, CardRarityValue, CardTarget, ShowInCardLibrary)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 主体：让「下一张打出的牌」额外结算一次。
        await PlayApplyAsync(choiceContext);
        // 增幅：弃置最多 2(3) 张牌，重放本体效果（叠加层数）。
        await this.AmplifyAsync(choiceContext, (int)DynamicVars.GetRequired<IntVar>("AmplifyCount").BaseValue,
            _ => PlayApplyAsync(choiceContext));
    }

    private async Task PlayApplyAsync(PlayerChoiceContext choiceContext)
    {
        await PowerCmd.Apply<SplinterTwinPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        // 【2026-12-10 重做】升级改为费用 -1；增幅维持 1。
        EnergyCost.UpgradeBy(-1);   // 2 -> 1
    }
}

// 分裂双身（能力）：下一张由装备者打出的牌额外结算一次（任意卡牌类型）。
// 【2026-12-10 重做】不再于回合结束时移除 —— 效果跨回合保留，直到被一次出牌消耗掉。
// 【2026-12-14 文案同步】Buff 名字改为「额外出牌」（eng: Extra Play），
//   描述改为「你打出的下{Amount}张牌额外结算一次。」—— 旧文案还写着"回合结束时移除"，已不成立。
[RegisterPower]
public sealed class SplinterTwinPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override PowerAssetProfile AssetProfile => new(
        IconPath: $"{Entry.ResPath}/images/powers/splintertwin.png",
        BigIconPath: $"{Entry.ResPath}/images/powers/splintertwin.png");

    // 任意类型的牌都重复打出（爆发原版限制技能，此处去掉类型判断）。
    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card.Owner?.Creature != Owner)
            return playCount;
        return playCount + 1;
    }

    public override async Task AfterModifyingCardPlayCount(CardModel card)
    {
        await PowerCmd.Decrement(this);
    }

    // 原「回合结束时移除」已停用（2026-12-10 重做：效果跨回合保留），代码保留以便回调。
    // public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side,
    //     IEnumerable<Creature> participants)
    // {
    //     if (side != Owner.Side || !participants.Contains(Owner))
    //         return;
    //     await PowerCmd.Remove(this);
    // }
}