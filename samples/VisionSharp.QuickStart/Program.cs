using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;
using VisionSharp.Operators;

// ============================================================
// VisionSharp QuickStart: Simulated AOI Inspection Pipeline
// ============================================================
// This sample demonstrates a typical AOI inspection workflow:
//   1. Check lighting (brightness validation)
//   2. Threshold the image
//   3. Detect defect blobs
//   4. Measure component dimensions
// ============================================================

Console.WriteLine("=== VisionSharp QuickStart ===\n");

// Create a simulated 200x200 grayscale test image:
// - Background: gray (128)
// - A bright defect blob at (50,50) size 15x15
// - A component to measure at (100,100) size 40x30
var data = new byte[200 * 200];
Array.Fill(data, (byte)128);

// Add defect blob
for (var y = 50; y < 65; y++)
    for (var x = 50; x < 65; x++)
        data[y * 200 + x] = 240;

// Add component
for (var y = 100; y < 130; y++)
    for (var x = 100; x < 140; x++)
        data[y * 200 + x] = 200;

var image = new VsImage(200, 200, 1, data);

// Build the inspection pipeline
var pipeline = new InspectionPipeline
{
    StopOnFirstFail = false // run all operators even if one fails
};

// Step 1: Brightness check
pipeline.AddOperator(new BrightnessCheckOperator
{
    MinBrightness = 50,
    MaxBrightness = 200
});

// Step 2: Threshold
pipeline.AddOperator(new ThresholdOperator
{
    ThresholdValue = 180
});

// Step 3: Blob detection (defect detection)
pipeline.AddOperator(new BlobDetectorOperator
{
    MinArea = 10,
    MaxDefectCount = 0 // any blob = defect
});

// Step 4: Measurement (only if threshold succeeded)
pipeline.AddOperator(new MeasurementOperator
{
    PixelSize = 0.05, // 0.05 mm/pixel
    MinWidth = 1.0,
    MaxWidth = 3.0,
    MinHeight = 1.0,
    MaxHeight = 2.0
}, condition: ctx => ctx.Results.Count >= 2 && ctx.Results[1].IsPass);

// Subscribe to events
pipeline.OperatorCompleted += (_, args) =>
{
    var status = args.Result.IsPass ? "PASS" : "FAIL";
    Console.WriteLine($"  [{status}] {args.OperatorName} ({args.Result.Elapsed.TotalMilliseconds:F1}ms)");

    if (!args.Result.IsPass && args.Result.Regions.Count > 0)
    {
        foreach (var region in args.Result.Regions)
            Console.WriteLine($"         -> Region: ({region.X},{region.Y}) {region.Width}x{region.Height} [{region.Label}]");
    }
};

// Execute
Console.WriteLine("Running inspection pipeline...\n");
var result = pipeline.Execute(image);

// Summary
Console.WriteLine($"\n=== Result: {(result.IsPass ? "PASS" : "FAIL")} ===");
Console.WriteLine($"Total time: {result.TotalElapsed.TotalMilliseconds:F1}ms");
Console.WriteLine($"Operators run: {result.Results.Count}");
Console.WriteLine($"Passed: {result.Results.Count(r => r.IsPass)}");
Console.WriteLine($"Failed: {result.Results.Count(r => !r.IsPass)}");
