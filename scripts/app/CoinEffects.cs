using Godot;

namespace TidyRoom.App;

internal static class CoinEffects
{
    private static TextureRect Sprite(string name, float size) => new()
    {
        Texture = GD.Load<Texture2D>($"res://assets/art/ui/{name}.svg"),
        TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Size = Vector2.One * size,
        PivotOffset = Vector2.One * (size / 2), MouseFilter = Control.MouseFilterEnum.Ignore
    };

    public static void FlyReward(Control layer, CoinLabel badge, CoinLabel wallet, int reward,
        Action<int> onArrival, double delay = .82)
    {
        int count = reward == StudyProgress.TutorialReward ? 12 : 8;
        var panel = wallet.GetParent<Control>();
        for (int i = 0; i < count; i++)
        {
            int index = i;
            float curve = Mathf.Sin(i * 2.19f) * 56;
            var coin = Sprite("coin", 48);
            coin.Visible = false;
            layer.AddChild(coin);
            var spark = Sprite("spark", 15);
            spark.Visible = false;
            layer.AddChild(spark);
            var flight = coin.CreateTween();
            flight.TweenInterval(delay + i * .074);
            flight.TweenMethod(Callable.From<float>(t =>
            {
                coin.Visible = spark.Visible = true;
                Vector2 start = badge.GetGlobalRect().GetCenter() + Vector2.Right * (badge.Size.X / 2 - 7);
                Vector2 end = wallet.CoinCenter;
                float arc = 4 * t * (1 - t);
                Vector2 center = start.Lerp(end, t * t * (1.6f - .6f * t))
                    + new Vector2(12 + .46f * curve, 27 + curve * .75f) * arc;
                coin.GlobalPosition = center - coin.PivotOffset;
                coin.Rotation = .48f * Mathf.Sin(index * 1.9f + t * 5);
                coin.Scale = new Vector2(.64f + .36f * Mathf.Cos(t * 12 + index * 2.8f), 1)
                    * (.95f + .23f * arc - t * .24f) * Mathf.Min(1, .45f + t * 3.3f);
                spark.GlobalPosition = center - spark.PivotOffset + new Vector2(-22, 18 * Mathf.Sin(index));
                spark.Scale = Vector2.One * arc;
            }), 0f, 1f, .86);
            flight.TweenCallback(Callable.From(() =>
            {
                // Base and bonus coins can be airborne together. Credit each arrival only once.
                onArrival((index + 1) * reward / count - index * reward / count);
                panel.PivotOffset = panel.Size / 2;
                panel.Scale = Vector2.One * 1.065f;
                if (index == count - 1)
                    panel.CreateTween().TweenProperty(panel, "scale", Vector2.One, .15);
                spark.QueueFree();
                coin.QueueFree();
            }));
        }
    }
}
