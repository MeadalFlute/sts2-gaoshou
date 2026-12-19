using Gaoshou.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.addons.mega_text;
using STS2RitsuLib.Patching.Models;

namespace Gaoshou.Patches;

/// <summary>
/// 武学宗师能力图标上的计数器显示为「剩余/层数」（如 2/3）。
/// 原版 <see cref="NPower.RefreshAmount" /> 只把 Model.DisplayAmount（int）写进 %AmountLabel；
/// 这里在后置里仅对 <see cref="GrandMasterPower" /> 追加 "/层数"（其余能力保持原版显示）。
/// </summary>
public sealed class PowerAmountFractionPatch : IPatchMethod
{
    public static string PatchId => "gaoshou_grandmaster_power_amount_fraction";
    public static string Description => "show GrandMasterPower counter as remaining/stacks";
    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
    [
        new(typeof(NPower), "RefreshAmount"),
    ];

    public static void Postfix(MegaLabel? ____amountLabel, PowerModel? ____model)
    {
        if (____amountLabel == null)
            return;
        // 原版 RefreshAmount 在 _model == null 时会清空文本并正常返回，此时 Model getter 会抛异常；
        // 直接读注入的可空字段，保留原版的空值行为。
        if (____model is not GrandMasterPower power)
            return;
        ____amountLabel.SetTextAutoSize($"{power.DisplayAmount}/{(int)power.Amount}");
    }
}
