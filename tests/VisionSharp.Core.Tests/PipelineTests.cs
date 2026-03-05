using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;

namespace VisionSharp.Core.Tests;

public class PipelineTests
{
    private sealed class PassOperator : OperatorBase
    {
        public override string Name => "AlwaysPass";
        protected override InspectionResult Process(VsImage image, PipelineContext context) => Pass();
    }

    private sealed class FailOperator : OperatorBase
    {
        public override string Name => "AlwaysFail";
        protected override InspectionResult Process(VsImage image, PipelineContext context) =>
            Fail([new Region(0, 0, 10, 10, 1.0, "defect")]);
    }

    private sealed class ContextWriteOperator(string key, string value) : OperatorBase
    {
        public override string Name => "ContextWrite";
        protected override InspectionResult Process(VsImage image, PipelineContext context)
        {
            context.Set(key, value);
            return Pass();
        }
    }

    private static VsImage CreateTestImage(int w = 100, int h = 100) =>
        new(w, h, 1, new byte[w * h]);

    [Fact]
    public void EmptyPipeline_ReturnsPass()
    {
        var pipeline = new InspectionPipeline();
        var result = pipeline.Execute(CreateTestImage());
        Assert.True(result.IsPass);
        Assert.Empty(result.Results);
    }

    [Fact]
    public void AllPass_ReturnsPass()
    {
        var pipeline = new InspectionPipeline()
            .AddOperator(new PassOperator())
            .AddOperator(new PassOperator());

        var result = pipeline.Execute(CreateTestImage());
        Assert.True(result.IsPass);
        Assert.Equal(2, result.Results.Count);
    }

    [Fact]
    public void OneFail_ReturnsFail()
    {
        var pipeline = new InspectionPipeline()
            .AddOperator(new PassOperator())
            .AddOperator(new FailOperator())
            .AddOperator(new PassOperator());

        var result = pipeline.Execute(CreateTestImage());
        Assert.False(result.IsPass);
        Assert.Equal(3, result.Results.Count);
    }

    [Fact]
    public void StopOnFirstFail_StopsEarly()
    {
        var pipeline = new InspectionPipeline { StopOnFirstFail = true };
        pipeline.AddOperator(new FailOperator());
        pipeline.AddOperator(new PassOperator());

        var result = pipeline.Execute(CreateTestImage());
        Assert.False(result.IsPass);
        Assert.Single(result.Results);
    }

    [Fact]
    public void ConditionalOperator_SkippedWhenConditionFalse()
    {
        var pipeline = new InspectionPipeline();
        pipeline.AddOperator(new FailOperator(), _ => false); // should be skipped
        pipeline.AddOperator(new PassOperator());

        var result = pipeline.Execute(CreateTestImage());
        Assert.True(result.IsPass);
        Assert.Single(result.Results);
    }

    [Fact]
    public void Context_SharedBetweenOperators()
    {
        var pipeline = new InspectionPipeline();
        pipeline.AddOperator(new ContextWriteOperator("test_key", "hello"));
        pipeline.AddOperator(new PassOperator(),
            ctx => ctx.Get<string>("test_key") == "hello");

        var result = pipeline.Execute(CreateTestImage());
        Assert.True(result.IsPass);
        Assert.Equal(2, result.Results.Count);
    }

    [Fact]
    public void OperatorCompleted_EventFired()
    {
        var pipeline = new InspectionPipeline();
        pipeline.AddOperator(new PassOperator());

        var eventFired = false;
        pipeline.OperatorCompleted += (_, args) =>
        {
            eventFired = true;
            Assert.Equal("AlwaysPass", args.OperatorName);
        };

        pipeline.Execute(CreateTestImage());
        Assert.True(eventFired);
    }

    [Fact]
    public void PipelineCompleted_EventFired()
    {
        var pipeline = new InspectionPipeline();
        pipeline.AddOperator(new PassOperator());

        PipelineResult? captured = null;
        pipeline.PipelineCompleted += (_, args) => captured = args.Result;

        pipeline.Execute(CreateTestImage());
        Assert.NotNull(captured);
        Assert.True(captured.IsPass);
    }
}
