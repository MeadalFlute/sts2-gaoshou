using System.Collections.Generic;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Cards.DynamicVars;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using Gaoshou.Characters;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Relics;

// 自适应电容（普通）：回合结束时，若你剩余能量大于能量上限，能量上限 +1。
// 实现：玩家回合开始时检查（上一回合结束时的剩余能量 == 当前开局能量）。
//
// ⚠️ 2026-12-06 核对过，**这是设计，不要改**：MaxEnergy 含本遗物自身加成，所以每触发一次，
// 下一回合的开局能量与门槛同步 +1 —— 递增门槛是有意的。
// 曾试过改成"跟不含加成的上限比"：那样玩家只要不花掉加成，每回合都会被判成溢出，
// 完全不产能量也能每回合 +1（配合初始护符必触发），强度失控，已回退。
[RegisterRelic(typeof(GaoshouRelicPool))]
public sealed class AdaptiveCapacitor : ModRelicTemplate
{
    private int _bonusMaxEnergy;

    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ModCardVars.Energy("Energy", 1),
    ];

    public override RelicAssetProfile AssetProfile => new(
        IconPath: $"{Entry.ResPath}/images/relics/{GetType().Name}.png",
        IconOutlinePath: $"{Entry.ResPath}/images/relics/{GetType().Name}.png",
        BigIconPath: $"{Entry.ResPath}/images/relics/{GetType().Name}.png");

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, MegaCrit.Sts2.Core.Combat.CombatSide side, IEnumerable<MegaCrit.Sts2.Core.Entities.Creatures.Creature> participants)
    {
        if (side != MegaCrit.Sts2.Core.Combat.CombatSide.Player || !participants.Contains(Owner.Creature))
            return;
        var pcs = Owner.PlayerCombatState;
        if (pcs.Energy > pcs.MaxEnergy)
        {
            _bonusMaxEnergy++;
            Flash();
        }
        await Task.CompletedTask;
    }

    /// <summary>
    /// 战斗开始时清零累计加成。
    /// 遗物是**跨战斗存在**的对象，而 <see cref="_bonusMaxEnergy" /> 只是本场战斗内累加的状态
    /// （存档也不会保存它）—— 不重置就会出现"能量上限越打越高、SL 后才恢复正常"的 bug（玩家实测）。
    /// </summary>
    public override Task BeforeCombatStart()
    {
        _bonusMaxEnergy = 0;
        return Task.CompletedTask;
    }

    public override decimal ModifyMaxEnergy(Player player, decimal amount)
    {
        if (player != Owner)
            return amount;
        return amount + _bonusMaxEnergy;
    }
}
