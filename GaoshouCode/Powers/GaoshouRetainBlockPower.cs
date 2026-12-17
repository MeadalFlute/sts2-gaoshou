using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;

namespace Gaoshou.Powers;

// 至多保留（能力）：你的回合开始时，最多保留与层数等量的格挡（超出部分失去）。
[RegisterPower]
public sealed class GaoshouRetainBlockPower : ModPowerTemplate
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override PowerAssetProfile AssetProfile => new(
        IconPath: $"{Entry.ResPath}/images/powers/fullyarmed.png",
        BigIconPath: $"{Entry.ResPath}/images/powers/fullyarmed.png");

    // 持有者不清除格挡。
    public override bool ShouldClearBlock(Creature creature) => creature != Owner;

    // 清除被阻止后：把格挡截断到「所有保留来源的额度之和」。
    //
    // ⚠️ 游戏的 ClearBlock 只会回调**第一个**阻止者（Hook.ShouldClearBlock 选出 preventer 后只调它），
    // 而 IterateHookListeners 的顺序是「生物能力 → 遗物」。所以本能力在场时，原版遗物「坚固钳子」
    // (SturdyClamp) 的 AfterPreventingBlockClear 永远不会跑 —— 它的 10 层额度被吞掉
    // （玩家实测：两者同时生效时钳子形同不存在）。这里改成自己把所有保留来源的额度加总：
    //   · 带 "Block" 额度变量的（坚固钳子 10 层）→ 额度累加（10 + 层数）；
    //   · 完全阻止清除但没有额度变量的（残影/壁垒/挖掘）→ 那是"全部保留"，直接不截断，交给它；
    //   · 都没有 → 上限就是本能力层数。
    public override Task AfterPreventingBlockClear(AbstractModel preventer, Creature creature)
    {
        if (this != preventer || creature != Owner)
            return Task.CompletedTask;

        decimal cap = Amount;

        foreach (var power in Owner.Powers)
        {
            if (ReferenceEquals(power, this) || power.ShouldClearBlock(Owner))
                continue;

            // 无额度变量的保留来源 = 无限保留，优先于任何上限。
            if (!TryGetRetainCap(power, out var extra))
                return Task.CompletedTask;

            cap += extra;
        }

        if (Owner.Player is { } player)
        {
            foreach (var relic in player.Relics)
            {
                if (relic.IsMelted || relic.ShouldClearBlock(Owner))
                    continue;

                if (!TryGetRetainCap(relic, out var extra))
                    return Task.CompletedTask;

                cap += extra;
            }
        }

        if (Owner.Block > cap)
            Owner.Block = (int)cap;

        return Task.CompletedTask;
    }

    /// <summary>
    /// 读取某个"保留格挡"模型的额度（它的 Block 动态变量）。
    /// 没有该变量 ⇒ 它不是"限次保留"（而是全保留），返回 false。
    /// </summary>
    private static bool TryGetRetainCap(AbstractModel model, out decimal cap)
    {
        cap = 0m;

        switch (model)
        {
            case PowerModel power when power.DynamicVars.TryGetValue("Block", out var powerVar):
                cap = powerVar.BaseValue;
                return true;
            case RelicModel relic when relic.DynamicVars.TryGetValue("Block", out var relicVar):
                cap = relicVar.BaseValue;
                return true;
            default:
                return false;
        }
    }
}
