using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Powers;

// 百货战神（能力）：**此后你生成的每张牌都获得等同于本能力层数的「重放」。**
//
// 【2026-12-10 重做】
//   * 旧效果（每回合前 N 次打出废品牌 → 1 力 1 敏）整体撤下。
//   * 新效果走原版钩子 AfterCardGeneratedForCombat（"玩家为战斗牌堆生成了一张牌之后"），
//     给生成出来的那张牌 BaseReplayCount += 层数 —— 引擎会在卡面自动追加「重放 N」并让它在打出时多结算 N 次。
//   * 不再依赖自有计数/战斗历史，逻辑只有一条：谁生成的、给谁加。
// 【2026-12-16 调整】允许叠加（PowerStackType.Counter）：每打出一次百货战神 +1 层，
//   此后生成的每张牌获得「层数」层重放（层数 2 → BaseReplayCount += 2）。
[RegisterPower]
public sealed class DepartmentStoreGodPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override PowerAssetProfile AssetProfile => new(
        IconPath: $"{Entry.ResPath}/images/powers/deptgod.png",
        BigIconPath: $"{Entry.ResPath}/images/powers/deptgod.png");

    // 你（本能力的拥有者）生成卡牌 → 该牌获得等同于本能力层数的重放。
    public override Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        var self = Owner.Player;
        if (self == null || creator == null || creator.NetId != self.NetId)
            return Task.CompletedTask;

        var stacks = (int)Amount;
        if (stacks <= 0)
            return Task.CompletedTask;

        card.BaseReplayCount += stacks;
        return Task.CompletedTask;
    }
}
