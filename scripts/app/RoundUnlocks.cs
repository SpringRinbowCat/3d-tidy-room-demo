using DTidyRoom.Tray;

namespace TidyRoom.App;

internal enum Unlock { Order, CoinTray, AdTray, Revive, DoubleReward, Booster }

internal interface IRewardedAds
{
    bool Watch(Unlock placement);
}

internal sealed class DemoRewardedAds : IRewardedAds
{
    public bool Watch(Unlock placement) => true;
}

// Opening a third order changes the order sequence, so replay it at the exact pickup boundary.
internal readonly record struct RoundUnlocks(int? OrderAt, bool CoinTray, bool AdTray)
{
    public const int OrderCost = 500;
    public const int TrayCost = 200;
    public int Capacity => TrayInventory.DefaultCapacity + (CoinTray ? 1 : 0) + (AdTray ? 1 : 0);

    public static bool RequiresAd(Unlock choice, long coins) => choice == Unlock.AdTray || coins < Price(choice);

    public static int Price(Unlock choice) => choice switch
    {
        Unlock.Order => OrderCost,
        Unlock.CoinTray => TrayCost,
        Unlock.AdTray => 0,
        _ => throw new ArgumentOutOfRangeException(nameof(choice))
    };

    public RoundUnlocks Grant(Unlock choice, int pickupCount) => choice switch
    {
        Unlock.Order => this with { OrderAt = pickupCount },
        Unlock.CoinTray => this with { CoinTray = true },
        Unlock.AdTray => this with { AdTray = true },
        _ => throw new ArgumentOutOfRangeException(nameof(choice))
    };
}
