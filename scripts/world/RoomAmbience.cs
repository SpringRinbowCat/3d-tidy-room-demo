using Godot;

namespace TidyRoom.World;

/// <summary>Local, cosmetic reactions on the authored interior. No physics or pickup layers.</summary>
public partial class RoomAmbience : Node3D
{
    private sealed record Surface(GeometryInstance3D Part, Action? Tap, Aabb Bounds);
    private readonly List<Surface> _surfaces = [];
    private readonly Dictionary<Mesh, TriangleMesh> _triangles = [];
    private readonly List<Action<float>> _wind = [];
    private readonly List<Reaction> _reactions = [];
    private float _time;
    private OmniLight3D _lamp = null!;
    private ShaderMaterial _shade = null!;
    private float _energy;
    private float _warmth = 1;
    private bool _lit = true;

    // Always sample the original pose, even if the player taps again before settling.
    private sealed class Reaction(float duration, Action<float> pose)
    {
        private float _progress = 1;
        public void Start() => _progress = 0;
        public void Update(float delta)
        {
            if (_progress >= 1) return;
            _progress = Math.Min(1, _progress + delta / duration);
            pose(_progress);
        }
    }

    public override void _Ready()
    {
        var frame = GetNode<Node3D>("WallArt");
        var rest = frame.Transform;
        float height = frame.GetNode<MeshInstance3D>("Frame").GetAabb().Size.Y;
        Vector3 pivot = rest.Basis.Y * (height * .5f);
        Bind(frame, React(1.15f, t =>
        {
            var swing = new Basis(Vector3.Back, .115f * Oscillation(t));
            frame.Transform = new Transform3D(swing * rest.Basis, rest.Origin + pivot - swing * pivot);
        }));

        var linen = GetNode<Node3D>("Linen");
        var cloth = (ShaderMaterial)linen.GetNode<CsgPolygon3D>("Skirt").Material;
        var tie = linen.GetNode<Node3D>("Tie");
        var origin = tie.Position;
        var breeze = React(1.45f, t =>
        {
            float gust = Pulse(t) * (.76f + .24f * Mathf.Sin(14 * t));
            cloth.SetShaderParameter("gust", gust);
            tie.Position = origin + Vector3.Right * (.072f * gust);
        });
        foreach (var fold in linen.GetChildren().OfType<CsgPolygon3D>()) Bind(fold, breeze);
        Bind(tie, breeze);

        if (GetNodeOrNull<Node3D>("FloorLamp") is { } floorLamp)
        {
            BindLamp(floorLamp, "FloorLampLight", "FloorLampShade");
            var shelf = GetNode<Node3D>("Bookcase");
            Bind(shelf.GetNode("LeftSide"), null);
            Bind(shelf.GetNode("RightSide"), null);
            Bind(shelf.GetNode("Top"), null);
            Bind(GetNode("WritingDesk/Top"), null);
            foreach (Node row in shelf.FindChildren("Shelf*", recursive: false, owned: false))
            {
                Bind(row.GetNode("Board"), null);
                foreach (var book in row.FindChildren("Book*", recursive: false, owned: false).OfType<Node3D>())
                {
                    var spine = book.Position;
                    Bind(book, React(.58f, t => book.Position = spine + Vector3.Back * (.20f * Pulse(t))));
                }
            }

            var stir = Foliage(shelf, ["Sprig", "YoungLeaf", "TrailingLeaf", "Pothos", "Runner", "TopLeaf"]);
            Bind(shelf.GetNode("Terracotta"), stir);
            var vase = GetNode<Node3D>("Sideboard/Vase");
            var upright = vase.Basis;
            var flutter = Foliage(vase, ["Twig", "Shoot", "Stem"], bind: false);
            var rock = React(.81f, t => vase.Basis = new Basis(Vector3.Back, .078f * Oscillation(t)) * upright);
            Bind(vase, () => { rock(); flutter(); });
        }
        else
        {
            BindLamp(GetNode<Node3D>("Dresser/TableLamp"), "ReadingLight", "Shade");
            Bind(GetNode("Dresser/Top"), null);
            Bind(GetNode("Dresser/Cabinet"), null);
            var plant = GetNode<Node3D>("Plant");
            var stir = Foliage(plant, ["WestBranch", "Lead", "EastBranch", "SouthBranch", "Leader", "Sprig", "LowerBough"], bind: false);
            Bind(plant, stir);
            BindCushion(GetNode<Node3D>("Bed/WestSham"));
            BindCushion(GetNode<Node3D>("Bed/EastSham"));
        }
    }

    private static float Oscillation(float t) => Mathf.Sin(17 * t) * (1 - t) * (1 - t);
    private static float Pulse(float t) => 6.75f * t * (1 - t) * (1 - t);

    private Action React(float duration, Action<float> pose)
    {
        var reaction = new Reaction(duration, pose);
        _reactions.Add(reaction);
        return reaction.Start;
    }

    private Action Foliage(Node plant, string[] branches, bool bind = true)
    {
        float flutter = 0;
        var stir = React(1.32f, t => flutter = Oscillation(t));
        foreach (string name in branches)
        {
            var stem = plant.GetNode<Node3D>(name);
            if (bind) Bind(stem, stir);
            var rest = stem.Basis;
            float phase = _wind.Count * 1.71f;
            _wind.Add(time =>
            {
                float sway = .032f * Mathf.Sin(time * 1.39f + phase) + .014f * Mathf.Sin(time * 2.31f + phase * .5f);
                float angle = sway + flutter * (.16f + .06f * Mathf.Cos(phase));
                stem.Basis = new Basis(Vector3.Back, angle) * new Basis(Vector3.Right, angle * .62f) * rest;
            });
        }
        return stir;
    }

    private void BindCushion(Node3D cushion)
    {
        var rest = cushion.Transform;
        Bind(cushion, React(.52f, t =>
        {
            float dent = Pulse(t) * Mathf.Cos(5.8f * t);
            var stretch = new Vector3(1 + .055f * dent, 1 - .22f * dent, 1 - .13f * dent);
            cushion.Transform = new Transform3D(rest.Basis.ScaledLocal(stretch), rest.Origin + Vector3.Down * (.045f * dent));
        }));
    }

    private void BindLamp(Node lamp, string light, string shade)
    {
        _lamp = lamp.GetNode<OmniLight3D>(light);
        _energy = _lamp.LightEnergy;
        _shade = (ShaderMaterial)lamp.GetNode<MeshInstance3D>(shade).MaterialOverride;
        Bind(lamp, () => _lit = !_lit);
    }

    private void SetWarmth(float amount)
    {
        if (_warmth == amount) return;
        _warmth = amount;
        _lamp.LightEnergy = _energy * amount;
        _shade.SetShaderParameter("warmth", amount);
    }

    internal void ResetInteractions()
    {
        _lit = true;
        SetWarmth(1);
        foreach (var reaction in _reactions) reaction.Update(float.MaxValue);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        SetWarmth(Mathf.MoveToward(_warmth, _lit ? 1 : 0, dt * 6));
        foreach (var reaction in _reactions) reaction.Update(dt);
        foreach (var sway in _wind) sway(_time);
    }

    // A null reaction blocks scenery behind a solid surface, never a pickup.
    private void Bind(Node root, Action? tap)
    {
        if (root is MeshInstance3D or CsgPolygon3D)
        {
            var part = (GeometryInstance3D)root;
            if (part.Name != "Contact") _surfaces.Add(new(part, tap, part.GetAabb()));
        }
        foreach (Node child in root.GetChildren()) Bind(child, tap);
    }

    // Called only after a pickup miss. Use the moving mesh, never a physics body
    // that could prevent selecting an exposed pickup through the furniture.
    internal Action? PickDecoration(Camera3D camera, Vector2 point)
    {
        Vector3 start = camera.ProjectRayOrigin(point);
        Vector3 end = start + camera.ProjectRayNormal(point) * camera.Far;
        float nearest = float.PositiveInfinity;
        Action? chosen = null;
        foreach (var (part, tap, restBounds) in _surfaces)
        {
            // CSG finishes meshing after _Ready. Its hem can move beyond the rest pose.
            var bounds = part is CsgPolygon3D ? part.GetAabb().Grow(.045f) : restBounds;
            var world = part.GlobalTransform;
            var inverse = world.AffineInverse();
            Vector3 a = inverse * start, b = inverse * end;
            if (!bounds.IntersectsSegment(a, b) || !part.IsVisibleInTree()) continue;
            Vector3 local = bounds.GetCenter();
            if (part is MeshInstance3D instance)
            {
                var mesh = instance.Mesh;
                if (!_triangles.TryGetValue(mesh, out var surface))
                    _triangles.Add(mesh, surface = mesh.GenerateTriangleMesh());
                using var hit = surface.IntersectSegment(a, b);
                if (!hit.TryGetValue("position", out var position)) continue;
                local = position.AsVector3();
            }
            // Use the point where the ray passes through a fold. Its center can be
            // several units away from the tap, on the other side of the dresser.
            if (part is CsgPolygon3D && !Mathf.IsEqualApprox(a.X, b.X))
                local = a.Lerp(b, Mathf.Clamp((bounds.GetCenter().X - a.X) / (b.X - a.X), 0f, 1f));
            float distance = start.DistanceSquaredTo(world * local);
            if (distance >= nearest) continue;
            nearest = distance;
            chosen = tap;
        }
        return chosen;
    }
}
