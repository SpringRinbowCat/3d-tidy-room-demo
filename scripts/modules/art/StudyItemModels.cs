using Godot;

namespace DTidyRoom.Art;

internal sealed partial class StudyItemModels
{
    private sealed record Part(Mesh Mesh, Material Material, Transform3D Transform, Shape3D Shape);

    internal sealed class Model
    {
        private readonly List<Part> _parts = [];

        public Aabb Bounds { get; private set; }

        public void Add(Mesh mesh, Material material, Vector3 position, Basis? basis = null)
        {
            Transform3D transform = new(basis ?? Basis.Identity, position);
            Aabb bounds = transform * mesh.GetAabb();
            Bounds = _parts.Count == 0 ? bounds : Bounds.Merge(bounds);
            _parts.Add(new Part(mesh, material, transform, mesh.CreateTrimeshShape()));
        }

        public void Attach(StaticBody3D body, Node3D visuals)
        {
            foreach (Part part in _parts)
            {
                visuals.AddChild(new MeshInstance3D
                {
                    Mesh = part.Mesh,
                    MaterialOverride = part.Material,
                    Transform = part.Transform
                });
                body.AddChild(new CollisionShape3D { Shape = part.Shape, Transform = part.Transform });
            }
        }
    }

    private static readonly Basis AlongZ = new(Vector3.Right, Mathf.Pi / 2.0f);
    private readonly Dictionary<string, Model> _models = new(StringComparer.Ordinal)
    {
        ["book"] = MakeTextbook(),
        ["notebook"] = MakeNotebook(),
        ["folder"] = MakeFolder(),
        ["mug"] = MakeMug(),
        ["pen"] = MakePen(),
        ["pillow"] = MakePillow(),
        ["shirt"] = MakeShirt(),
        ["slippers"] = MakeSlippers(),
        ["clock"] = MakeClock(),
        ["phone"] = MakePhone()
    };

    public Model Get(string category) => _models[category];

    private static Model MakeTextbook()
    {
        var model = new Model();
        var cloth = Paint("285958");
        var paper = Paint("e5d4b1");
        Box(model, new Vector3(0.60f, 0.027f, 0.79f), new Vector3(0, 0.0135f, 0), 0.011f, cloth);
        Box(model, new Vector3(0.55f, 0.095f, 0.75f), new Vector3(0.012f, 0.068f, 0), 0.013f, paper);
        Box(model, new Vector3(0.60f, 0.027f, 0.79f), new Vector3(0, 0.125f, 0), 0.011f, cloth);
        Box(model, new Vector3(0.072f, 0.139f, 0.79f), new Vector3(-0.266f, 0.0695f, 0), 0.032f, cloth);

        const float coverTop = 0.1395f;
        var imprint = new SurfaceTool();
        imprint.Begin(Mesh.PrimitiveType.Triangles);
        foreach (Vector3 point in new Vector3[] { new(0.03f, coverTop, -0.155f), new(0.154f, coverTop, 0.10f), new(-0.094f, coverTop, 0.10f) })
        {
            imprint.SetNormal(Vector3.Up);
            imprint.AddVertex(point);
        }
        model.Add(imprint.Commit(), Paint("e9d5a6"), Vector3.Zero);
        return model;
    }

    private static Model MakeNotebook()
    {
        var model = new Model();
        var cover = Paint("c38a31");
        Box(model, new Vector3(0.48f, 0.021f, 0.69f), new Vector3(0.01f, 0.0105f, 0), 0.009f, cover);
        Box(model, new Vector3(0.458f, 0.046f, 0.674f), new Vector3(0.014f, 0.043f, 0), 0.015f, Paint("eee2c2"));
        Box(model, new Vector3(0.48f, 0.021f, 0.69f), new Vector3(0.01f, 0.074f, 0), 0.010f, cover);
        Box(model, new Vector3(0.205f, 0.007f, 0.105f), new Vector3(0.045f, 0.086f, -0.105f), 0.003f, Paint("fff0c5"));

        var ring = new TorusMesh { InnerRadius = 0.040f, OuterRadius = 0.062f, Rings = 16, RingSegments = 8 };
        var bronze = Paint("7b5940", 0.42f, 0.4f);
        for (int index = 0; index < 6; index++)
        {
            model.Add(ring, bronze, new Vector3(-0.219f, 0.062f, -0.262f + index * 0.104f), AlongZ);
        }

        return model;
    }

    private static Model MakeFolder()
    {
        var model = new Model();
        var card = Paint("a94f35");
        Box(model, new Vector3(0.60f, 0.020f, 0.40f), new Vector3(0, 0.010f, 0.018f), 0.008f, card);
        Box(model, new Vector3(0.55f, 0.028f, 0.354f), new Vector3(0.009f, 0.030f, -0.019f), 0.008f, Paint("f1dbb3"));
        Box(model, new Vector3(0.60f, 0.017f, 0.40f), new Vector3(0, 0.049f, 0.022f), 0.007f, card);
        Box(model, new Vector3(0.235f, 0.017f, 0.085f), new Vector3(-0.143f, 0.049f, -0.182f), 0.007f, card);
        return model;
    }

    private static Model MakeMug()
    {
        var model = new Model();
        var glaze = Paint("9f7892", 0.39f);
        var innerGlaze = Paint("eed5ce", 0.39f);
        model.Add(Revolve([
            new(0.006f, 0.0f), new(0.119f, 0.0f), new(0.143f, 0.014f),
            new(0.155f, 0.044f), new(0.161f, 0.175f), new(0.164f, 0.291f),
            new(0.159f, 0.304f), new(0.150f, 0.309f)
        ]), glaze, Vector3.Zero);
        model.Add(Revolve([
            new(0.150f, 0.309f), new(0.139f, 0.302f), new(0.134f, 0.284f),
            new(0.126f, 0.075f), new(0.111f, 0.052f), new(0.006f, 0.052f)
        ]), innerGlaze, Vector3.Zero);
        model.Add(new TorusMesh { InnerRadius = 0.066f, OuterRadius = 0.102f, Rings = 24, RingSegments = 10 },
            glaze, new Vector3(0.205f, 0.159f, 0), AlongZ);
        return model;
    }

    private static Model MakePen()
    {
        var model = new Model();
        var sage = Paint("718560", 0.44f);
        var brass = Paint("c99a4f", 0.37f, 0.40f);
        model.Add(new CylinderMesh { TopRadius = 0.038f, BottomRadius = 0.047f, Height = 0.58f, RadialSegments = 20 },
            sage, new Vector3(0, 0.047f, -0.052f), AlongZ);
        model.Add(new CylinderMesh { TopRadius = 0.043f, BottomRadius = 0.043f, Height = 0.030f, RadialSegments = 20 },
            brass, new Vector3(0, 0.047f, 0.175f), AlongZ);
        model.Add(new CylinderMesh { TopRadius = 0.004f, BottomRadius = 0.037f, Height = 0.15f, RadialSegments = 20 },
            brass, new Vector3(0, 0.047f, 0.299f), AlongZ);
        Box(model, new Vector3(0.020f, 0.012f, 0.17f), new Vector3(0.008f, 0.093f, -0.227f), 0.005f, brass);
        return model;
    }

    private static void Box(Model model, Vector3 size, Vector3 center, float radius, Material material)
    {
        model.Add(RoundedBox.Create(size, radius), material, center);
    }

    private static StandardMaterial3D Paint(string color, float roughness = 0.75f, float metallic = 0.0f)
    {
        return new StandardMaterial3D { AlbedoColor = new Color(color), Roughness = roughness, Metallic = metallic };
    }

    // Each profile follows the surface continuously from the outside bottom toward the inside bottom.
    private static ArrayMesh Revolve(Vector2[] profile)
    {
        const int Segments = 32;
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        for (int row = 0; row < profile.Length; row++)
        {
            Vector2 current = profile[row];
            Vector2 tangent = profile[Math.Min(row + 1, profile.Length - 1)] - profile[Math.Max(row - 1, 0)];
            for (int segment = 0; segment < Segments; segment++)
            {
                float angle = Mathf.Tau * segment / Segments;
                Vector3 radial = new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                surface.SetNormal((radial * tangent.Y - Vector3.Up * tangent.X).Normalized());
                surface.AddVertex(radial * current.X + Vector3.Up * current.Y);
            }
        }
        for (int row = 0; row < profile.Length - 1; row++)
        {
            for (int segment = 0; segment < Segments; segment++)
            {
                int index = row * Segments + segment;
                int next = row * Segments + (segment + 1) % Segments;
                surface.AddIndex(index);
                surface.AddIndex(next);
                surface.AddIndex(index + Segments);
                surface.AddIndex(next);
                surface.AddIndex(next + Segments);
                surface.AddIndex(index + Segments);
            }
        }

        return surface.Commit();
    }
}
