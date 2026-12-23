namespace TidyRoom.App;

internal enum Unlock { DoubleReward }

internal interface IRewardedAds
{
    bool Watch(Unlock placement);
}

internal sealed class DemoRewardedAds : IRewardedAds
{
    public bool Watch(Unlock placement) => true;
}
