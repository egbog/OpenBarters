using EFT;
using Il2CppInterop.Runtime.Injection;

namespace OpenBarters.Controllers;

// handbook prices for PriceCalculator, from the snapshot when the flea has overwritten them
public class SnapshotPriceSource : Il2CppSystem.Object, IBasePriceSource {
    public SnapshotPriceSource(IntPtr ptr) : base(ptr) { }

    public SnapshotPriceSource() : base(ClassInjector.DerivedConstructorPointer<SnapshotPriceSource>()) {
        ClassInjector.DerivedConstructorBody(this);
    }
    public double GetBasePrice(MongoID itemId) {
        return OpenBarterController.CheckHandbookValue(itemId);
    }
}