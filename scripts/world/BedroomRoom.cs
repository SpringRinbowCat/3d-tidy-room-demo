using Godot;

namespace TidyRoom.World;

public partial class StudyRoom
{
    private static readonly Color Birch = new("cd9e70");
    private static readonly Color Quilt = new("7087a0");
    private static readonly float[] BedroomHeights = [0.48f, 1.06f, 1.65f];

    private void BuildBedroom()
    {
        AddBox(new(0, -0.28f, 0), new(12.0f, 0.45f, 9.0f), Birch, bevel: 0.13f, finish: Finish.Wood);
        Color[] boards = [new("d8ae7f"), new("e5bb8e"), new("d4a77a")];
        for (int row = 0; row < 18; row++)
        {
            AddBox(new(0, FloorSurfaceHeight - 0.01f, -4.25f + row * 0.50f), new(11.94f, 0.02f, 0.489f),
                boards[row % boards.Length], collidable: false, bevel: 0.008f, finish: Finish.Wood);
        }

        var plaster = new Color("f3e3ce");
        var panel = new Color("879aa7");
        AddBox(new(0, 2.28f, -4.55f), new(12, 4.75f, 0.24f), plaster, bevel: 0.055f, finish: Finish.Matte, castShadow: false);
        AddBox(new(-5.90f, 2.28f, 0), new(0.24f, 4.75f, 9), plaster, bevel: 0.055f, finish: Finish.Matte, castShadow: false);
        AddBox(new(0, 0.64f, -4.40f), new(11.85f, 1.30f, 0.09f), panel, bevel: 0.02f, finish: Finish.Matte, castShadow: false);
        AddBox(new(-5.75f, 0.64f, 0), new(0.09f, 1.30f, 8.88f), panel, bevel: 0.02f, finish: Finish.Matte, castShadow: false);
        AddBox(new(0, 1.30f, -4.32f), new(11.9f, 0.10f, 0.14f), Birch, bevel: 0.03f, finish: Finish.Wood, castShadow: false);
        AddBox(new(-5.68f, 1.30f, 0), new(0.14f, 0.10f, 8.89f), Birch, bevel: 0.03f, finish: Finish.Wood, castShadow: false);
        AddBox(new(0.8f, 0.016f, 0.39f), new(9.10f, 0.11f, 7.31f), new("d6a28e"), bevel: 0.05f, finish: Finish.Matte);
        AddBox(new(0.8f, 0.075f, 0.39f), new(8.80f, 0.014f, 7.01f), new("e5b09c"), collidable: false, bevel: 0.006f, finish: Finish.Matte);

        CreateWindow();
        CreateBedroomCurtains();
        CreateBedroomFurniture();
        CreateBedroomDecor();
    }

    private void CreateBedroomCurtains()
    {
        var linen = new Color("fff0d9");
        AddBox(new(-5.43f, 4.38f, -1.9f), new(0.09f, 0.09f, 3.42f), Birch, bevel: 0.036f, finish: Finish.Wood);
        foreach (float z in new[] { -3.23f, -0.57f })
        {
            for (int fold = 0; fold < 5; fold++)
            {
                float x = -5.48f + (fold % 2) * 0.10f;
                AddBox(new(x, 3.31f, z + (fold - 2) * 0.11f), new(0.21f, 1.95f, 0.16f), linen,
                    collidable: false, bevel: 0.075f, finish: Finish.Matte, castShadow: false);
            }
        }
    }

    private void CreateBedroomFurniture()
    {
        AddBox(new(1.13f, 1.54f, -3.97f), new(7.51f, 2.69f, 0.34f), Birch, bevel: 0.16f, finish: Finish.Wood);
        AddBox(new(1.13f, 0.72f, -1.87f), new(7.45f, 0.64f, 4.29f), Birch, bevel: 0.13f, finish: Finish.Wood);
        AddBox(new(1.13f, 1.29f, -1.87f), new(7.26f, 0.57f, 4.29f), new("ebdec8"), bevel: 0.16f, finish: Finish.Matte);
        AddBox(new(1.13f, 1.55f, -1.82f), new(7.28f, 0.20f, 4.20f), Quilt, bevel: 0.097f, finish: Finish.Matte);
        for (int column = -3; column <= 3; column++)
        {
            AddBox(new(1.13f + column * 0.94f, 1.655f, -1.82f), new(0.022f, 0.006f, 3.90f), new("687e96"),
                collidable: false, finish: Finish.Matte);
        }
        for (int row = -1; row <= 1; row++)
        {
            AddBox(new(1.13f, 1.657f, -1.82f + row * 0.96f), new(6.96f, 0.006f, 0.022f), new("687e96"),
                collidable: false, finish: Finish.Matte);
        }

        AddBedroomBench(0.92f, 1.04f, 7.53f, BedroomHeights[1]);
        AddBedroomBench(0.45f, 2.58f, 8.19f, BedroomHeights[0]);
        AddBox(new(-4.59f, 0.84f, -0.93f), new(1.60f, 1.72f, 2.65f), Birch, bevel: 0.09f, finish: Finish.Wood);
        AddBox(new(-4.59f, 1.74f, -0.93f), new(1.66f, 0.16f, 2.74f), new("dfb18a"), bevel: 0.065f, finish: Finish.Wood);
        for (int row = 0; row < 3; row++)
        {
            float y = 0.37f + row * 0.49f;
            AddBox(new(-3.77f, y, -0.93f), new(0.12f, 0.43f, 2.40f), new("d8ac83"), bevel: 0.05f, finish: Finish.Wood);
            AddBox(new(-3.68f, y, -0.93f), new(0.12f, 0.10f, 0.37f), new("946945"), bevel: 0.04f, finish: Finish.Wood);
        }
    }

    private void CreateBedroomDecor()
    {
        Vector3 lamp = new(-4.83f, 1.82f, -1.35f);
        AddCylinder(lamp + Vector3.Up * 0.035f, 0.23f, 0.07f, new Color("ae7955"));
        AddCylinder(lamp + Vector3.Up * 0.36f, 0.037f, 0.67f, new Color("ae7955"));
        var shade = AddCylinder(lamp + Vector3.Up * 0.77f, 0.29f, 0.40f, new Color("ffe5b3"), topRadius: 0.17f);
        var shadeMaterial = (StandardMaterial3D)shade.MaterialOverride;
        shadeMaterial.EmissionEnabled = true;
        shadeMaterial.Emission = new Color("ffd990");
        shadeMaterial.EmissionEnergyMultiplier = 0.31f;

        Vector3 pot = new(-3.68f, 0.02f, -3.33f);
        AddCylinder(pot + Vector3.Up * 0.24f, 0.28f, 0.45f, new Color("dca181"), topRadius: 0.34f);
        AddCylinder(pot + Vector3.Up * 0.46f, 0.31f, 0.035f, new Color("78634f"));
        AddCylinder(pot + Vector3.Up * 0.91f, 0.033f, 0.98f, new Color("678064"));
        for (int leaf = 0; leaf < 7; leaf++)
        {
            float angle = leaf * 2.4f;
            Vector3 direction = new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            var mesh = new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.5f, Height = 1.0f, RadialSegments = 16, Rings = 8 },
                Scale = new Vector3(0.48f, 0.09f, 0.27f),
                Position = pot + Vector3.Up * (0.79f + leaf * 0.135f) + direction * 0.21f,
                Rotation = new Vector3(0.16f, -angle, -0.37f),
                MaterialOverride = CreateMaterial(new Color(leaf % 2 == 0 ? "8fa473" : "78936a"))
            };
            AddChild(mesh);
        }

        Vector3 print = new(1.7f, 3.75f, -4.38f);
        AddBox(print, new(2.18f, 1.42f, 0.10f), Birch, collidable: false, bevel: 0.039f, finish: Finish.Wood);
        AddBox(print + Vector3.Back * 0.057f, new(2.02f, 1.26f, 0.024f), new("f9edd9"), collidable: false, bevel: 0.011f);
        AddBox(print + new Vector3(0.31f, 0.13f, 0.074f), new(0.49f, 0.49f, 0.015f), new("e7ae6f"), collidable: false, bevel: 0.007f);
        AddBox(print + new Vector3(-0.15f, -0.25f, 0.085f), new(1.35f, 0.26f, 0.018f), new("9aa8ae"), collidable: false, bevel: 0.008f);
    }

    private void AddBedroomBench(float x, float z, float width, float height)
    {
        AddBox(new(x, height - 0.102f, z), new(width, 0.204f, 1.27f), new("e0b389"), bevel: 0.081f, finish: Finish.Wood);
        foreach (float side in new[] { -1.0f, 1.0f })
        {
            float legHeight = height - 0.19f;
            AddBox(new(x + side * (width * 0.5f - 0.23f), legHeight * 0.5f, z), new(0.29f, legHeight, 0.99f),
                Birch, bevel: 0.07f, finish: Finish.Wood);
        }
    }

    private static Vector3 BedroomPlacement(int row, int column, int count)
    {
        float x = (column - (count - 1) / 2.0f) * (row == 2 ? 1.54f : 1.22f) + (row == 0 ? 0.42f : 0.92f);
        float z = row switch { 0 => 2.60f, 1 => 1.05f, _ => -1.54f };
        z += column % 2 == 0 ? -0.10f : 0.10f;
        return new Vector3(x, BedroomHeights[row], z);
    }
}
