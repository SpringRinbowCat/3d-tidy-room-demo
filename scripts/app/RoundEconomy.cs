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
