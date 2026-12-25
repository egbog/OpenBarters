using EFT.Trading;
using EFT.UI;
using System.Reflection;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using UnityEngine.EventSystems;
using static OpenBarters.Controllers.OpenBarterController;

namespace OpenBarters.Patches.ItemState;

public class RequisiteClickRemovePatch : ModulePatch {
    protected override MethodBase GetTargetMethod() {
        return typeof(TradingRequisitePanel).GetMethod("OnPointerClick", BindingFlags.Instance | BindingFlags.Public);
    }

    // allows ctrl-click to remove items from the requirement slots
    [PatchPostfix]
    private static void Postfix(TradingRequisitePanel __instance, PointerEventData eventData) {
        if (ToggleActive() && eventData.button == PointerEventData.InputButton.Left &&
            (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && __instance._requisite.PreparedItemsCount > 0) {
            __instance._requisite.RemoveItem(__instance._requisite.PreparedItems[^1].Item);
            TraderAssortment?.PreparedItemsChanged.Invoke(); // un-grey the removed item
            TraderAssortment?.PreparedSumChanged.Invoke();   // redraw price + ribbon
        }
    }
}