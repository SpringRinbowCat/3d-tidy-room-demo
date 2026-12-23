using Godot;

namespace TidyRoom.App;

/// <summary>One short volley behind the result card, drawn in viewport coordinates.</summary>
internal sealed partial class VictoryFireworks : Control
{
    private const float Lifetime = 1.2f;
    private static readonly Color Gold = new("ffce6a");
    private static readonly Color Light = new("fff6cf");
    private static readonly (float Delay, Vector2 Center, float Radius, Color Tint)[] Bursts =
    [
        (0.04f, new(0.26f, 0.34f), 0.17f, Gold),
        (0.17f, new(0.74f, 0.32f), 0.16f, new("ff9f82")),
        (0.35f, new(0.50f, 0.23f), 0.15f, Gold),
        (0.60f, new(0.22f, 0.61f), 0.13f, new("8ce3cb")),
        (0.76f, new(0.79f, 0.58f), 0.15f, Gold)
    ];

    private float _elapsed;

    public override void _Ready() => Stop();

    public void Play()
    {
        _elapsed = 0f;
        Show();
        SetProcess(true);
        QueueRedraw();
    }

    public void Stop()
    {
        SetProcess(false);
        Hide();
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        if (_elapsed >= Bursts[^1].Delay + Lifetime)
        {
            Stop();
            return;
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var burst in Bursts)
        {
            float age = (_elapsed - burst.Delay) / Lifetime;
            if (age is > 0f and < 1f)
            {
                DrawBurst(Size * burst.Center, Mathf.Min(Size.X, Size.Y) * burst.Radius, burst.Tint, age);
            }
        }
    }

    private void DrawBurst(Vector2 center, float radius, Color tint, float age)
    {
        float flash = Mathf.Max(0f, 1f - age * 5f);
        if (flash > 0f)
        {
            DrawCircle(center, radius * 0.35f * (1f - flash), new Color(tint, flash * 0.45f));
            DrawCircle(center, radius * 0.09f * flash, Light);
        }

        // Alternating long and short sparks slow down radially and fall under gravity.
        for (int i = 0; i < 36; i++)
        {
            float phase = i * 2.4f;
            float reach = (i % 2 == 0 ? 1f : 0.64f) + 0.09f * Mathf.Sin(phase);
            Vector2 ray = Vector2.FromAngle(i * Mathf.Tau / 36 + 0.05f * Mathf.Cos(phase)) * radius * reach;
            Vector2 head = center + Offset(ray, radius, age);
            Vector2 tail = center + Offset(ray, radius, Mathf.Max(0f, age - 0.09f));
            float alpha = 1f - Mathf.SmoothStep(0.45f + 0.12f * Mathf.Sin(phase), 1f, age);
            float size = radius * (0.016f + 0.006f * Mathf.Cos(phase + age * 20f));
            Color color = i % 3 == 0 ? Light : tint;
            DrawLine(tail, head, new Color(color, alpha * 0.7f), size, true);
            DrawCircle(head, size * 2.1f, new Color(color, alpha * 0.22f));
            DrawCircle(head, size, new Color(color, alpha), true, -1f, true);
        }
    }

    private static Vector2 Offset(Vector2 ray, float radius, float t) =>
        ray * (1f - Mathf.Pow(1f - t, 4f)) + Vector2.Down * (radius * 0.57f * t * t);
}
