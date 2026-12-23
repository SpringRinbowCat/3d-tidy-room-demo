using Godot;

namespace TidyRoom.App;

internal enum Booster { Lens, Undo, Space }

internal readonly record struct Stock(int Lens, int Undo, int Space)
{
    public const int Cost = 50;
    internal static readonly Booster[] Kinds = Enum.GetValues<Booster>();
    public int this[Booster kind] => kind switch
    {
        Booster.Lens => Lens,
        Booster.Undo => Undo,
        Booster.Space => Space,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static Stock Unit(Booster kind) => kind switch
    {
        Booster.Lens => new(1, 0, 0),
        Booster.Undo => new(0, 1, 0),
        Booster.Space => new(0, 0, 1),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static Stock operator +(Stock a, Stock b) => new(a.Lens + b.Lens, a.Undo + b.Undo, a.Space + b.Space);
    public static Stock operator -(Stock a, Stock b) => new(a.Lens - b.Lens, a.Undo - b.Undo, a.Space - b.Space);
    public static Stock Reward(bool first) => first ? new(3, 3, 3) : Unit(Kinds[Random.Shared.Next(Kinds.Length)]);

    public static Texture2D Icon(Booster kind) =>
        GD.Load<Texture2D>($"res://assets/art/ui/boosters/{kind.ToString().ToLowerInvariant()}.svg");
}
