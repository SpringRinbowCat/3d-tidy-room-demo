using Godot;

namespace DTidyRoom.Art;

internal sealed partial class StudyItemModels
{
    private static Model MakePillow()
    {
        var model = new Model();
        Box(model, new(0.94f, 0.22f, 0.81f), new(0, 0.11f, 0), 0.104f, Paint("bea0bc"));
        Box(model, new(0.93f, 0.027f, 0.80f), new(0, 0.092f, 0), 0.012f, Paint("ad88aa"));
        return model;
    }

    private static Model MakeShirt()
    {
        var model = new Model();
        var cloth = Paint("8c9d6f");
        var fold = Paint("788a60");
        Box(model, new(0.73f, 0.081f, 0.67f), new(0, 0.041f, 0), 0.037f, fold);
        Box(model, new(0.76f, 0.10f, 0.65f), new(0, 0.115f, -0.012f), 0.047f, cloth);
        foreach (float x in new[] { -0.23f, 0.23f })
        {
            Box(model, new(0.13f, 0.034f, 0.41f), new(x, 0.155f, 0.03f), 0.016f, cloth);
        }
        model.Add(new TorusMesh { InnerRadius = 0.075f, OuterRadius = 0.102f, Rings = 28, RingSegments = 12 },
            fold, new(0, 0.163f, -0.18f));
        return model;
    }

    private static Model MakeSlippers()
    {
        var model = new Model();
        var coral = Paint("d98972");
        var sole = Paint("b66a58");
        foreach (float x in new[] { -0.174f, 0.174f })
        {
            float z = x > 0 ? 0.035f : -0.035f;
            Box(model, new(0.28f, 0.066f, 0.60f), new(x, 0.033f, z), 0.029f, sole);
            Box(model, new(0.27f, 0.047f, 0.58f), new(x, 0.079f, z), 0.021f, coral);
            Box(model, new(0.27f, 0.135f, 0.32f), new(x, 0.135f, z - 0.13f), 0.061f, coral);
        }
        return model;
    }

    private static Model MakeClock()
    {
        var model = new Model();
        var honey = Paint("e6b34e");
        var cream = Paint("fff0cf");
        var hands = Paint("695541");
        model.Add(new CylinderMesh { TopRadius = 0.245f, BottomRadius = 0.245f, Height = 0.17f, RadialSegments = 32 },
            honey, new(0, 0.29f, 0), AlongZ);
        model.Add(new CylinderMesh { TopRadius = 0.211f, BottomRadius = 0.211f, Height = 0.022f, RadialSegments = 32 },
            cream, new(0, 0.29f, 0.089f), AlongZ);
        model.Add(RoundedBox.Create(new(0.026f, 0.134f, 0.023f), 0.01f), hands,
            new(0.037f, 0.33f, 0.108f), new Basis(Vector3.Back, -0.65f));
        model.Add(RoundedBox.Create(new(0.026f, 0.105f, 0.022f), 0.01f), hands,
            new(-0.030f, 0.318f, 0.109f), new Basis(Vector3.Back, 0.86f));
        foreach (float side in new[] { -1.0f, 1.0f })
        {
            model.Add(new SphereMesh { Radius = 0.107f, Height = 0.155f, RadialSegments = 20, Rings = 10 },
                honey, new(side * 0.17f, 0.536f, -0.017f));
            Box(model, new(0.08f, 0.095f, 0.10f), new(side * 0.136f, 0.048f, 0.024f), 0.032f, honey);
        }
        return model;
    }

    private static Model MakePhone()
    {
        var model = new Model();
        Box(model, new(0.40f, 0.086f, 0.67f), new(0, 0.043f, 0), 0.040f, Paint("7392a8"));
        Box(model, new(0.346f, 0.018f, 0.617f), new(0, 0.086f, 0), 0.008f, Paint("344453", 0.35f));
        Box(model, new(0.083f, 0.005f, 0.012f), new(0, 0.098f, -0.264f), 0.002f, Paint("77909b"));
        return model;
    }
}
