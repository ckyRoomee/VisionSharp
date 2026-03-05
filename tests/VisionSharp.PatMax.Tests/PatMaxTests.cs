using VisionSharp.Core.Models;
using VisionSharp.PatMax;

namespace VisionSharp.PatMax.Tests;

public class PatMaxTests
{
    private static VsImage CreateImageWithShape(int imgW, int imgH, int shapeX, int shapeY, int shapeW, int shapeH)
    {
        var data = new byte[imgW * imgH];
        Array.Fill(data, (byte)50);
        for (var y = shapeY; y < shapeY + shapeH && y < imgH; y++)
            for (var x = shapeX; x < shapeX + shapeW && x < imgW; x++)
                data[y * imgW + x] = 200;
        return new VsImage(imgW, imgH, 1, data);
    }

    [Fact]
    public void Train_CreatesFeatures()
    {
        var template = CreateImageWithShape(50, 50, 10, 10, 30, 30);
        var model = new ShapeModel();
        model.Train(template);

        Assert.True(model.IsTrained);
        Assert.True(model.FeatureCount > 0);
    }

    [Fact]
    public void Search_FindsExactMatch()
    {
        // Template: 40x40 with rect at (5,5) size 30x30
        var template = CreateImageWithShape(40, 40, 5, 5, 30, 30);
        // Image: 200x200 with same rect at (80,60)
        var image = CreateImageWithShape(200, 200, 80, 60, 30, 30);

        var model = new ShapeModel();
        model.Train(template, new ShapeModelParams { ContrastThreshold = 20 });

        var matches = model.Search(image, new ShapeSearchParams
        {
            MinScore = 0.5,
            MaxMatches = 1,
            SearchStep = 1
        });

        Assert.NotEmpty(matches);
        var best = matches[0];
        Assert.True(best.Score > 0.5, $"Score too low: {best.Score}");
        // Position should be near (95, 75) = (80 + 30/2, 60 + 30/2) roughly
        Assert.True(Math.Abs(best.Position.X - 95) < 15, $"X={best.Position.X}");
        Assert.True(Math.Abs(best.Position.Y - 75) < 15, $"Y={best.Position.Y}");
    }

    [Fact]
    public void Search_NotTrained_Throws()
    {
        var model = new ShapeModel();
        var image = new VsImage(100, 100, 1, new byte[10000]);
        Assert.Throws<InvalidOperationException>(() => model.Search(image));
    }

    [Fact]
    public void Search_NoMatch_ReturnsEmpty()
    {
        var template = CreateImageWithShape(40, 40, 5, 5, 30, 30);
        var image = new VsImage(200, 200, 1, new byte[40000]); // uniform black

        var model = new ShapeModel();
        model.Train(template);

        var matches = model.Search(image, new ShapeSearchParams { MinScore = 0.9 });
        Assert.Empty(matches);
    }

    [Fact]
    public void Search_MultipleMatches()
    {
        var template = CreateImageWithShape(30, 30, 5, 5, 20, 20);

        // Image with two instances
        var data = new byte[300 * 300];
        Array.Fill(data, (byte)50);
        for (var y = 40; y < 60; y++)
            for (var x = 40; x < 60; x++)
                data[y * 300 + x] = 200;
        for (var y = 150; y < 170; y++)
            for (var x = 150; x < 170; x++)
                data[y * 300 + x] = 200;
        var image = new VsImage(300, 300, 1, data);

        var model = new ShapeModel();
        model.Train(template, new ShapeModelParams { ContrastThreshold = 20 });

        var matches = model.Search(image, new ShapeSearchParams
        {
            MinScore = 0.4,
            MaxMatches = 5,
            MinDistance = 30,
            SearchStep = 1
        });

        Assert.True(matches.Count >= 2, $"Expected 2+ matches, got {matches.Count}");
    }
}
