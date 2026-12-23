namespace TidyRoom.App;

internal sealed class RoundEconomy(StudyProgress progress, IRewardedAds ads, Func<bool> save)
{
    public bool Revive() => ads.Watch(Unlock.Revive);

    public bool TryPurchase(Unlock kind, bool ad, RoundCheckpoint next)
    {
        if (ad && !ads.Watch(kind)) return false;
        int cost = ad ? 0 : RoundUnlocks.Price(kind);
        if (progress.Coins < cost) return false;

        var previous = progress.Checkpoint;
        progress.Coins -= cost;
        progress.Checkpoint = next;
        if (save()) return true;
        progress.Coins += cost;
        progress.Checkpoint = previous;
        return false;
    }

    public bool Use(Booster kind, RoundCheckpoint? next)
    {
        bool owned = progress.Tools[kind] > 0;
        bool ad = progress.Tools.RequiresAd(kind, progress.Coins);
        if (ad && !ads.Watch(Unlock.Booster)) return false;
        var previous = progress.Checkpoint;
        var tools = progress.Tools;
        long coins = progress.Coins;
        if (owned) progress.Tools -= Stock.Unit(kind);
        else if (!ad) progress.Coins -= Stock.Cost;
        progress.Checkpoint = next;
        if (save()) return true;
        progress.Tools = tools;
        progress.Coins = coins;
        progress.Checkpoint = previous;
        return false;
    }

    public bool DoubleReward(Stock tools)
    {
        if (!ads.Watch(Unlock.DoubleReward)) return false;
        progress.Tools += tools;
        progress.Coins += StudyProgress.LevelReward;
        if (save()) return true;
        progress.Tools -= tools;
        progress.Coins -= StudyProgress.LevelReward;
        return false;
    }
}
