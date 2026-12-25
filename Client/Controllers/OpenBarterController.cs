using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.HandBook;
using EFT.InventoryLogic;
using EFT.Trading;
using EFT.UI;
using EFT.UI.DragAndDrop;
using SPTushonka.Reflection.Il2Cpp;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Grid = EFT.InventoryLogic.Grid;

namespace OpenBarters.Controllers;

public class OpenBarterController {
    public static OpenBarterController? Current { get; private set; }

    public static          TradingTable?              BarterTradingTable; // our clone of the sell-tab table
    public static          TradingTableGridView?      BarterTradingTableGridView; // the clone's grid view (drop target)
    public static          UpdatableToggle?           OpenBarterToggle; // grid switch
    public static          Assortment?                TraderAssortment; // the current trader's assortment, set on every panel Show
    public static          RectTransform?             BarterGridSlot; // layout placeholder holding the clone inside the buy window
    public static          LayoutElement?             SlotLayout; // reserves the slot's height in the window's layout
    public static          RectTransform?             MainViewport; // buy window's scroll viewport, used to center the grid
    public static          Transform?                 BarterValueRibbon; // required value ribbon, clone of ValidWarning
    public static          TextMeshProUGUI?           BarterValueLabelText;
    public static          Image?                     BackgroundRibbon;
    public static          Image?                     BackgroundGlow;
    public static          Sprite?                    GreenGlowSprite; // status_green_glow, used to indicate sufficient basket value
    public static          Sprite?                    RedGlowSprite;   // warning_glow
    public static          Tab?                       SellTab;
    public static          Handbook?                  HandbookCache;
    public static          Dictionary<string, float>? HandbookPrices;
    public static readonly SnapshotPriceSource        PriceSource = new();

    public ItemController TraderController; // owns the basket's fake stash, not the trader's own controller

    public Grid BarterTableGrid;

    public Dictionary<Item, Item> BarterItems = new(); // basket clone to original stash item
    public Trader                 CurrentTrader;

    private OpenBarterController(Trader trader) {
        CurrentTrader = trader;

        ItemFactory itemFactoryClass = Singleton<ItemFactory>.Instance;

        // fake stash + grid to hold basket clones
        Stash barterStash = itemFactoryClass.CreateFakeStash(null);
        BarterTableGrid = new Grid("barterTable", 7, 10, false, Array.Empty<ItemFilter>(), barterStash); // 7 columns fit buy window's viewport
        barterStash.Grids[0] = BarterTableGrid;
        TraderController = new ItemController(barterStash, trader.Id, trader.Settings.Nickname.Localized(null), true, EOwnerType.Profile);
    }

    // one basket per trader instance. rebuild when it changes (traders are recreated after a raid)
    public static void UseTrader(Trader traderToCheck) {
        if (Current == null || Current.CurrentTrader != traderToCheck) {
            Current = new OpenBarterController(traderToCheck);
        }
    }

    public static void ApplyToggle(bool useGrid, Transform requisitesContainer) {
        if (BarterGridSlot != null) {
            BarterGridSlot.gameObject.SetActive(useGrid);
        }

        if (BarterValueRibbon != null) {
            BarterValueRibbon.gameObject.SetActive(useGrid);
        }

        // rebuild window's content now
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)requisitesContainer.parent.parent);
    }

    // empty basket. modelled on Assortment.ClearSellItems
    public void ClearBarterItems() {
        foreach (OperationResult<DiscardResult> operationResult in
                 BarterItems.Select(kvp => ItemManipulator.Discard(kvp.Key, TraderController, false))) {
            ProcessDiscardResult(operationResult);
        }

        BarterItems.Clear();
        TraderAssortment?.PreparedItemsChanged.Invoke(); // tells stash item views to re-run IsBeingSold, so originals un-grey
        TraderAssortment?.PreparedSumChanged.Invoke();   // price display + ribbon redraw
    }

    // remove one clone from basket. modelled on Assortment.UnprepareSellItem
    public void UnprepareBarterItem(Item item) {
        OperationResult<DiscardResult> operationResult = ItemManipulator.Discard(item, TraderController, false);

        ProcessDiscardResult(operationResult);

        BarterItems.Remove(item);
        TraderAssortment?.PreparedItemsChanged.Invoke(); // tells stash item views to re-run IsBeingSold, so originals un-grey
        TraderAssortment?.PreparedSumChanged.Invoke();   // price display + ribbon redraw
    }

    // copy goes in the basket. original stays in stash until purchase is sent. modelled on PrepareToSell
    public void PrepareBarterItem(Item item, LocationInGrid location, int count) {
        // already in the basket, e.g. our drop and UIFixes' multi-select both placing the dragged item
        if (BarterItems.ContainsValue(item)) {
            return;
        }

        Item clone = item.CloneItemWithSameId();
        clone.OriginalAddress   = item.CurrentAddress;
        clone.StackObjectsCount = count;

        BarterItems.Add(clone, item);

        TraderController.AddAndRaiseEvents(clone, BarterTableGrid.CreateItemAddress(location));

        TraderAssortment?.PreparedItemsChanged.Invoke(); // grey out the original
        TraderAssortment?.PreparedSumChanged.Invoke();   // redraw price + ribbon
    }

    private bool ProcessDiscardResult(OperationResult<DiscardResult> operationResult) {
        if (operationResult.Succeeded) {
            // apply discard to the basket's view
            operationResult.Value.RaiseEvents(TraderController, CommandStatus.Begin);
            operationResult.Value.RaiseEvents(TraderController, CommandStatus.Succeed);
            return true;
        }

        const string text  = "Cannot discard barter item: ";
        Error        error = operationResult.Error;
        Plugin.LOG.LogWarning(text + error);
        return false;
    }

    // trader currency rate; supply data loads async, missing when entering from the hideout
    private bool TryGetCurrencyRate(out double rate) {
        if (CurrentTrader._supplyData != null) {
            rate = CurrentTrader.CurrencyCourses[CurrencyUtil.GetCurrencyId(CurrentTrader.Settings.Currency)];
            return true;
        }

        rate = 1.0;
        return false;
    }

    // handbook value of one required unit in trader currency, dogtags × level
    public double GetUnitValue(Requisite req) {
        // skip money reqs
        if (CurrencyUtil.TryGetCurrencyType(req.RequiredItem.TemplateId, out _)) {
            return 0;
        }

        if (!TryGetCurrencyRate(out double currencyRate)) {
            return 0;
        }

        double basePrice      = CheckHandbookValue(req.RequiredItem.TemplateId);
        // convert into trader currency
        double convertedPrice = basePrice / currencyRate;

        if (req.RequiredItem.TryGetItemComponent(out DogtagComponent _)) {
            convertedPrice *= Math.Max(1, req.Level);
        }

        return convertedPrice;
    }

    // handbook value of the reward in trader currency, × quantity bought
    public double GetRewardValue() {
        if (TraderAssortment?.SelectedItem == null) {
            return 0;
        }

        if (!TryGetCurrencyRate(out double currencyRate)) {
            return 0;
        }

        // handbook value of the reward incl. attachments/plates in trader currency, × quantity bought
        double handbookValue = PriceCalculator.CalculateBasePriceForAllItems(TraderAssortment.SelectedItem, 1, PriceSource, false) *
                               TraderAssortment.CurrentQuantity;

        return handbookValue / currencyRate;
    }

    // value the basket must reach. the selected barter's non-money requirements at handbook value, converted to trader currency
    // also applies minimum value through a floor scaled by the unmet share of the requirements, then the global markup
    public int GetRequiredValue() {
        if (TraderAssortment == null) {
            return 0;
        }

        // handbook value of the offered item in trader currency
        double rewardValue = GetRewardValue();
        double floor       = rewardValue * Plugin.MinimumValueFactor.Value;

        double totalValue = TraderAssortment.CurrentRequisites.Sum(req => GetUnitValue(req) * req.RequiredItemsCount);

        double remainingValue = TraderAssortment.CurrentRequisites.Sum(req => GetUnitValue(req) *
                                                                              Math.Max(0, req.RequiredItemsCount - req.PreparedItemsCount));

        // check if barter value is below the minimum fraction of the offered item's handbook value
        if (remainingValue > 0) {
            double unmetShare  = remainingValue / totalValue;
            double scaledFloor = floor          * unmetShare;
            remainingValue = Math.Max(remainingValue, scaledFloor);
        }

        // apply global multiplier
        return (int)(remainingValue * Plugin.SubstitutePriceMultiplier.Value);
    }

    // value of the basket at this trader's buy price
    public Trader.ItemPrice GetBasketValue() {
        return CurrentTrader.GetAssortmentPrice((Stash)TraderController.RootItem).GetValueOrDefault();
    }

    // value of the prepared requisites
    public int GetPreparedValue() {
        if (TraderAssortment == null) {
            return 0;
        }

        return TraderAssortment.CurrentRequisites.Sum(req => (int)(GetUnitValue(req) *
                                                                   Math.Min(req.PreparedItemsCount, req.RequiredItemsCount)));
    }

    // buy the selected item with the basket's original items. modelled on Assortment.Purchase
    public async Task PurchaseBarter() {
        Assortment? assortment = TraderAssortment; // local copy, static can change if trader switches mid request
        if (assortment == null) {
            return;
        }

        if (assortment.TransactionInProgress) {
            Plugin.LOG.LogError("Cannot purchase while transaction is in progress");
            return;
        }

        int basketValue   = GetBasketValue().Amount;
        int requiredValue = GetRequiredValue();

        // re check the deal gate
        if (!CanTrade(basketValue, requiredValue)) {
            Plugin.LOG.LogError("Insufficient basket value to complete the barter transaction");
            return;
        }

        // snapshot before await
        Item selectedItem = assortment.SelectedItem;
        int  quantity     = assortment.CurrentQuantity;

        if (selectedItem == null) {
            Plugin.LOG.LogError("No item selected for purchase");
            return;
        }

        // lock trade ui until finally
        assortment.TransactionInProgress = true;

        try {
            // pay with the originals
            TradingItemReference[] references = [
                .. BarterItems.Select(pair => new TradingItemReference { Count = pair.Key.StackObjectsCount, Item = pair.Value }),
                .. assortment.CurrentRequisites.SelectMany(req => req.PreparedItems)
            ];

            // buying last of the stack, deselect. clears basket so it must happen after references are created
            if (selectedItem.StackObjectsCount <= quantity) {
                assortment.SelectItem(null);
            }

            IResult result = await assortment._trading.ConfirmPurchase(CurrentTrader.Id, selectedItem.Id, quantity, 0, references)
                                             .AsManaged();

            if (result.Succeed) {
                selectedItem.BuyRestrictionCurrent += quantity;
                ClearBarterItems();
                assortment.ClearPreparedItems(); // empty the stash items vanilla set aside for its requisites (auto-fill)
                Singleton<GUISounds>.Instance.PlayUISound(EUISoundType.TradeOperationComplete);

                if (!CurrentTrader.AssortmentLoading) {
                    await assortment.UpdateAssortment(true).AsManaged();
                }
            }
            else {
                int errorCode = result.ErrorCode;

                // Assortment.Purchase keeps the selection for these error codes
                if (errorCode != 214 && errorCode != 1505) {
                    assortment.SelectItem(null);

                    if (EBackendErrorCode.PriceChanged.EqualsToInt(errorCode) && !CurrentTrader.AssortmentLoading) {
                        await assortment.UpdateAssortment(true).AsManaged();
                    }
                }

                Plugin.LOG.LogError($"{result.ErrorCode}: {result.Error}");
            }
        }
        catch (Exception e) {
            Plugin.LOG.LogError(e.ToString());
        }
        finally {
            assortment.TransactionInProgress = false;
        }
    }

    // barter mode is on and on screen. isOn stays true while the toggle is hidden for cash offers or the sell tab
    public static bool ToggleActive() {
        return OpenBarterToggle && OpenBarterToggle is { isOn: true, gameObject.activeInHierarchy: true };
    }

    // basket covers the required value; zero only counts when every requirement is filled with exact items
    public static bool CanTrade(int basketValue, int requiredValue) {
        bool allReqsMet = TraderAssortment?.CurrentRequisites.All(req => req.Enough) == true;
        return (requiredValue > 0 || allReqsMet) && basketValue >= requiredValue;
    }

    // open requirement slot this item can fill, null if none
    public static Requisite? FindOpenRequisite(Assortment assortment, Item item) {
        if (item.PinLockState == EItemPinLockState.Locked) {
            return null;
        }

        // check if the item is a requirement of the barter
        return assortment.CurrentRequisites.FirstOrDefault(req => !req.Enough && req.IsRequired(item) && item.IsExchangeable(true) &&
                                                                  !assortment.IsBeingSold(item));
    }

    // real handbook price: snapshot taken before the flea overwrote it, else live
    public static double CheckHandbookValue(string id) {
        if (HandbookPrices != null && HandbookCache == Singleton<Handbook>.Instance && HandbookPrices.TryGetValue(id, out float value)) {
            return value;
        }

        return Singleton<Handbook>.Instance.GetBasePrice(id);
    }
}