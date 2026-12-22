using Godot;

namespace DTidyRoom.Art;

internal static class RoundedBox
{
    private const int EdgeSegments = 3;

    public static ArrayMesh Create(Vector3 size, float radius)
    {
        Vector3 half = size / 2.0f;
        radius = Math.Min(radius, Math.Min(half.X, Math.Min(half.Y, half.Z)) * 0.95f);
        Vector3 core = half - Vector3.One * radius;
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        int firstVertex = 0;
        AddFace(surface, Vector3.Right, Vector3.Up, Vector3.Back, half, core, radius, ref firstVertex);
        AddFace(surface, Vector3.Left, Vector3.Up, Vector3.Forward, half, core, radius, ref firstVertex);
        AddFace(surface, Vector3.Back, Vector3.Right, Vector3.Up, half, core, radius, ref firstVertex);
        AddFace(surface, Vector3.Forward, Vector3.Right, Vector3.Down, half, core, radius, ref firstVertex);
        AddFace(surface, Vector3.Forward, Vector3.Up, Vector3.Right, half, core, radius, ref firstVertex);
        AddFace(surface, Vector3.Back, Vector3.Up, Vector3.Left, half, core, radius, ref firstVertex);
        return surface.Commit();
    }

    private static void AddFace(SurfaceTool surface, Vector3 u, Vector3 v, Vector3 normal,
        Vector3 half, Vector3 core, float radius, ref int firstVertex)
    {
        float horizontal = half.Dot(u.Abs());
        float vertical = half.Dot(v.Abs());
        Vector3 face = normal * half.Dot(normal.Abs());
        const int Side = 2 * (EdgeSegments + 1);
        for (int y = 0; y < Side; y++)
        {
            for (int x = 0; x < Side; x++)
            {
                Vector3 point = face + u * EdgeCoordinate(x, horizontal, radius)
                    + v * EdgeCoordinate(y, vertical, radius);
                Vector3 nearest = point.Clamp(-core, core);
                Vector3 roundedNormal = (point - nearest).Normalized();
                surface.SetNormal(roundedNormal);
                surface.AddVertex(nearest + roundedNormal * radius);
            }
        }

        // Godot uses clockwise winding for front-facing triangles.
        for (int y = 0; y < Side - 1; y++)
        {
            for (int x = 0; x < Side - 1; x++)
            {
                int corner = firstVertex + y * Side + x;
                surface.AddIndex(corner);
                surface.AddIndex(corner + Side);
                surface.AddIndex(corner + 1);
                surface.AddIndex(corner + 1);
                surface.AddIndex(corner + Side);
                surface.AddIndex(corner + Side + 1);
            }
        }

        firstVertex += Side * Side;
    }

    private static float EdgeCoordinate(int index, float half, float radius)
    {
        if (index <= EdgeSegments)
        {
            return -half + radius * index / EdgeSegments;
        }

        return half - radius * (2 * EdgeSegments + 1 - index) / EdgeSegments;
    }
}
