using EFT.InventoryLogic;
using EFT.Trading;
using EFT.UI;
using System.Reflection;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;
using static OpenBarters.Controllers.OpenBarterController;
using Object = UnityEngine.Object;

namespace OpenBarters.Patches.Pricing;

public class RequisitePriceLabelPatch : ModulePatch {
    protected override MethodBase GetTargetMethod() {
        return typeof(TradingRequisitePanel).GetMethod("UpdateValues", BindingFlags.Instance | BindingFlags.Public);
    }

    // show each requirement slot's prepared handbook value, what the exact items take off the required value
    [PatchPostfix]
    private static void Postfix(TradingRequisitePanel __instance) {
        if (Current == null) {
            return;
        }

        Transform?      existing = __instance.transform.Find("OpenBarterValue");
        TextMeshProUGUI valueText;

        // create value label if it doesn't exist yet
        if (!existing) {
            valueText       = Object.Instantiate(__instance._count, __instance.transform);
            valueText.name  = "OpenBarterValue";
            valueText.color = new Color(0.55f, 1.0f, 0.21f, 0.85f);
            RectTransform rt = valueText.GetComponent<RectTransform>();
            rt.anchorMax        = new Vector2(1f,  1f);
            rt.anchorMin        = new Vector2(1f,  1f);
            rt.pivot            = new Vector2(0f,  1f);
            rt.anchoredPosition = new Vector2(30f, 3f);
        }
        else {
            valueText = existing.GetComponent<TextMeshProUGUI>();
        }

        if (valueText != null) {
            double value = Current.GetUnitValue(__instance._requisite);
            valueText.gameObject.SetActive(ToggleActive() && __instance._requisite.PreparedItemsCount > 0 && value > 0);
            valueText.text = $"+{CurrencyUtil.GetCurrencyChar(Current.CurrentTrader.Settings.Currency)} {TraderDealScreen.FormatPrice(
                 (int)(value * Math.Min(__instance._requisite.PreparedItemsCount, __instance._requisite.RequiredItemsCount)))}";

            RectTransform rt = valueText.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(valueText.preferredWidth, valueText.preferredHeight);
        }
    }
}