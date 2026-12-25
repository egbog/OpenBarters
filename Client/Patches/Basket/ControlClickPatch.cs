using EFT.Communications;
using EFT.InventoryLogic;
using EFT.Trading;
using EFT.UI;
using EFT.UI.DragAndDrop;
using SPTushonka.Reflection.Patching;
using System.Reflection;
using static OpenBarters.Controllers.OpenBarterController;

namespace OpenBarters.Patches.Basket;

public class ControlClickPatch : ModulePatch {
    protected override MethodBase GetTargetMethod() {
        return typeof(Assortment).GetMethod("QuickFindTradingAppropriatePlace", BindingFlags.Instance | BindingFlags.Public);
    }

    // ctrl+click a stash item in barter mode: fill a matching requirement first, otherwise put it in the basket
    [PatchPrefix]
    private static bool Prefix(ref bool __result, Item item, Assortment __instance) {
        if (!ToggleActive()) {
            // sell tab or barter grid off. vanilla
            return true;
        }

        Requisite? requisite = FindOpenRequisite(__instance, item);

        // insert the item into the requirement UI element instead of the barter grid
        if (requisite != null) {
            requisite.PrepareItem(item);
            __result = true;
            return false;
        }

        // not accepted or already in the grid
        if (!__instance.CanPrepareItemToSell(item)) {
            __result = false;
            return false;
        }

        GridItemAddress? gridItemAddress = Current!.BarterTableGrid.FindLocationForItem(item);

        if (gridItemAddress != null) {
            Current.PrepareBarterItem(item, gridItemAddress.LocationInGrid, item.StackObjectsCount);

            __result = true;
            return false;
        }

        // grid full
        var noFreeSpaceError = new NoFreeSpaceError(item);
        NotificationManager.DisplayWarningNotification(noFreeSpaceError.GetLocalizedDescription(), ENotificationDurationType.Default);

        __result = false;
        return false;
    }
}

public class ChangeModePatch : ModulePatch {
    protected override MethodBase GetTargetMethod() {
        return typeof(TradingItemContext).GetMethod("ChangeMode", BindingFlags.Instance | BindingFlags.Public);
    }

    // ctrl+click switches to the sell tab first. skip that in barter mode
    [PatchPrefix]
    private static bool Prefix(ETradeMode mode) {
        if (ToggleActive() && mode == ETradeMode.Sale) {
            // stay on the buy tab so the item goes to the basket
            return false;
        }
        return true;
    }
}