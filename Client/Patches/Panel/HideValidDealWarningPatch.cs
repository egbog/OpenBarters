using System.Reflection;
using EFT.UI;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using static OpenBarters.Controllers.OpenBarterController;

namespace OpenBarters.Patches.Panel;

public class HideValidDealWarningPatch : ModulePatch {
    protected override MethodBase GetTargetMethod() {
        return typeof(BarterSchemePanel).GetMethod("UpdateValidDealWarning", BindingFlags.Instance | BindingFlags.Public);
    }

    // vanilla reshows this ribbon on every selection or validity change
    [PatchPostfix]
    private static void Postfix(BarterSchemePanel __instance) {
        if (ToggleActive()) {
            __instance._validSchemeWarning.SetActive(false);
        }
    }
}