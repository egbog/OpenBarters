using EFT.UI;
using System.Reflection;
using SPTushonka.Reflection.Patching;
using static OpenBarters.Controllers.OpenBarterController;

namespace OpenBarters.Patches.Submit;

public class DealButtonClickPatch : ModulePatch {
    protected override MethodBase GetTargetMethod() {
        return typeof(TraderDealScreen).GetMethod("OnDealButtonClick", BindingFlags.Instance | BindingFlags.Public);
    }

    // in barter mode, the deal button buys with the basket instead of vanilla's requisites (vanilla would also block on IsValidDeal)
    [PatchPrefix]
    private static bool Prefix(TraderDealScreen __instance) {
        if (ToggleActive() && __instance.TradeMode == ETradeMode.Purchase) {
            _ = Current!.PurchaseBarter();
            return false;
        }

        return true;
    }
}