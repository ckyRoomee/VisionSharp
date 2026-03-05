using VisionSharp.Core.Models;

namespace VisionSharp.Core.Tests;

public class RegionTests
{
    [Fact]
    public void IoU_IdenticalRegions_Returns1()
    {
        var r = new Region(0, 0, 10, 10);
        Assert.Equal(1.0, r.IoU(r));
    }

    [Fact]
    public void IoU_NoOverlap_Returns0()
    {
        var r1 = new Region(0, 0, 10, 10);
        var r2 = new Region(20, 20, 10, 10);
        Assert.Equal(0.0, r1.IoU(r2));
    }

    [Fact]
    public void IoU_PartialOverlap_CorrectValue()
    {
        var r1 = new Region(0, 0, 10, 10);
        var r2 = new Region(5, 5, 10, 10);
        // Intersection: 5x5=25, Union: 100+100-25=175
        Assert.Equal(25.0 / 175, r1.IoU(r2), 5);
    }

    [Fact]
    public void Contains_InsidePoint_True()
    {
        var r = new Region(10, 20, 30, 40);
        Assert.True(r.Contains(15, 25));
    }

    [Fact]
    public void Contains_OutsidePoint_False()
    {
        var r = new Region(10, 20, 30, 40);
        Assert.False(r.Contains(5, 5));
    }

    [Fact]
    public void Properties_Correct()
    {
        var r = new Region(10, 20, 30, 40);
        Assert.Equal(40, r.Right);
        Assert.Equal(60, r.Bottom);
        Assert.Equal(1200, r.Area);
        Assert.Equal((25, 40), r.Center);
    }
}
