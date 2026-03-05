# VisionSharp

A lightweight, modular industrial vision inspection framework for .NET. Build AOI (Automated Optical Inspection) pipelines with zero external imaging dependencies in the core.

[![CI](https://github.com/ckyRoomee/VisionSharp/actions/workflows/ci.yml/badge.svg)](https://github.com/ckyRoomee/VisionSharp/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

## Why VisionSharp?

Industrial vision software in .NET suffers from fragmentation. Every project reinvents the wheel: camera acquisition, image processing, defect detection, PLC communication. VisionSharp provides a standardized pipeline architecture so you can focus on your inspection logic, not plumbing.

| Feature | Description |
|---------|-------------|
| **Pipeline Engine** | Chain operators with conditional execution, early termination, and event hooks |
| **8 Built-in Operators** | Threshold, blob detection, edge detection, template matching, brightness check, measurement, histogram, contour detection |
| **ONNX Inference** | Classification and YOLO-style object detection via ONNX Runtime |
| **Calibration** | Pixel-to-world mapping (affine), distortion correction (Brown-Conrady model) |
| **PLC Communication** | Modbus TCP client with unified `IPlcClient` interface |
| **Web Dashboard** | Real-time yield monitoring, defect distribution, trend analysis |
| **Zero Dependencies** | Core library has no imaging library dependency — works with any camera SDK |
| **Extensible** | Implement `IOperator` to add custom inspection logic |

## Architecture

```
VisionSharp.Core            # Pipeline engine, models, abstractions
VisionSharp.Operators       # Built-in vision operators (no external deps)
VisionSharp.Filters         # Gaussian, median, morphology, sharpen, histogram EQ
VisionSharp.Geometry        # Point, line, circle, fitting, RANSAC, coordinate system
VisionSharp.Tools           # Caliper, line find, circle find
VisionSharp.IO              # BMP codec, pipeline serialization
VisionSharp.Drawing         # Image graphics rendering
VisionSharp.Camera          # Camera acquisition abstractions
VisionSharp.Color           # Color space conversion
VisionSharp.Barcode         # 1D/2D barcode decoding
VisionSharp.PatMax          # Pattern matching (PatMax-style)
VisionSharp.OCR             # Optical character recognition
VisionSharp.Inference       # ONNX Runtime integration for AI models
VisionSharp.Calibration     # Pixel calibration & distortion correction
VisionSharp.Communication   # PLC communication (Modbus TCP, extensible)
VisionSharp.Dashboard       # ASP.NET Core web dashboard
```

```
Camera ──▶ VsImage ──▶ Pipeline ──▶ Result ──▶ Dashboard
                          │                       │
                    ┌─────┴─────┐           ┌─────┴─────┐
                    │ Operators │           │  PLC I/O   │
                    │ AI Models │           │  Database   │
                    │ Calibrate │           │  Alerts     │
                    └───────────┘           └───────────┘
```

## Quick Start

```csharp
using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;
using VisionSharp.Operators;

// Create image (from your camera SDK, file, etc.)
var image = new VsImage(width, height, channels: 1, pixelData);

// Build pipeline
var pipeline = new InspectionPipeline { StopOnFirstFail = true };

pipeline
    .AddOperator(new BrightnessCheckOperator
    {
        MinBrightness = 50,
        MaxBrightness = 230
    })
    .AddOperator(new ThresholdOperator { ThresholdValue = 128 })
    .AddOperator(new BlobDetectorOperator
    {
        MinArea = 100,
        MaxDefectCount = 0  // any blob = NG
    })
    .AddOperator(new MeasurementOperator
    {
        PixelSize = 0.05,  // mm/pixel
        MinWidth = 10.0,
        MaxWidth = 12.0
    });

// Execute
var result = pipeline.Execute(image);
Console.WriteLine(result.IsPass ? "OK" : "NG");
```

## Built-in Operators

| Operator | Description |
|----------|-------------|
| **BrightnessCheckOperator** | Validates image brightness range. Pre-check for lighting conditions. |
| **ThresholdOperator** | Binary thresholding with configurable value and invert mode. |
| **BlobDetectorOperator** | Connected component analysis via flood-fill. Defect detection by area. |
| **EdgeDetectorOperator** | Sobel edge detection. Presence checks and edge-based measurement. |
| **TemplateMatchOperator** | NCC template matching. Finds best match location and score. |
| **MeasurementOperator** | Bounding box measurement with pixel-to-mm calibration support. |
| **HistogramOperator** | 256-bin histogram with mean, stddev, percentiles, saturation/black %. |
| **ContourDetectorOperator** | Moore boundary tracing with perimeter, area, and circularity metrics. |

## AI Inference (ONNX)

```csharp
using VisionSharp.Inference;

// Classification (OK/NG)
var classifier = new OnnxClassificationOperator("model.onnx", inputWidth: 224, inputHeight: 224);
classifier.Labels = ["OK", "Scratch", "Stain", "Crack"];
classifier.ConfidenceThreshold = 0.8;

// YOLO Detection (v5/v8 auto-detect)
var detector = new OnnxDetectionOperator("yolo.onnx", inputWidth: 640, inputHeight: 640);
detector.Labels = ["scratch", "dent", "stain"];
detector.ConfidenceThreshold = 0.5;

pipeline.AddOperator(classifier);
pipeline.AddOperator(detector);
```

## Calibration

```csharp
using VisionSharp.Calibration;

// Simple uniform calibration
var cal = new PixelCalibration();
cal.CalibrateUniform(0.05); // 0.05 mm/pixel

// Multi-point affine calibration (best accuracy)
cal.CalibrateFromPoints(pixelPoints, worldPoints);
var (worldX, worldY) = cal.PixelToWorld(pixelX, pixelY);
var rmsError = cal.ComputeRmsError(pixelPoints, worldPoints);

// Distortion correction (Brown-Conrady model)
var dc = new DistortionCorrection();
dc.SetIntrinsics(fx: 1200, fy: 1200, cx: 640, cy: 480);
dc.SetDistortion(k1: -0.1, k2: 0.01, p1: 0, p2: 0);
var corrected = dc.Undistort(image);
```

## PLC Communication

```csharp
using VisionSharp.Communication;

// Modbus TCP
using var plc = new ModbusTcpClient("192.168.1.10", port: 502);
await plc.ConnectAsync();

var value = await plc.ReadInt16Async("40001");  // Read holding register
await plc.WriteBoolAsync("00001", true);         // Write coil
await plc.WriteFloatAsync("40010", 3.14f);       // Write float (2 registers)

// For testing without hardware
using var sim = new SimulatedPlcClient();
await sim.ConnectAsync();
await sim.WriteInt16Async("HR0", 100);
```

## Web Dashboard

```bash
dotnet run --project src/VisionSharp.Dashboard
# Open http://localhost:5000
```

The dashboard provides:
- Real-time KPI cards (yield rate, cycle time, defect count)
- Defect distribution bar chart
- Hourly yield trend visualization
- Recent inspection history table
- REST API for integration (`POST /api/records`, `GET /api/stats`)

```csharp
// Push pipeline results to dashboard
pipeline.PipelineCompleted += (_, args) =>
{
    store.AddFromPipelineResult(args.Result);
};
```

## Custom Operators

```csharp
public class MyCustomOperator : OperatorBase
{
    public override string Name => "MyCustomCheck";

    protected override InspectionResult Process(VsImage image, PipelineContext context)
    {
        var blobs = context.Get<List<Region>>("blobs");
        return blobs?.Count == 0 ? Pass() : Fail(blobs!);
    }
}
```

## Conditional Execution & Events

```csharp
// Conditional: only run if all previous passed
pipeline.AddOperator(new MeasurementOperator(),
    condition: ctx => ctx.Results.All(r => r.IsPass));

// Events
pipeline.OperatorCompleted += (_, args) =>
    Console.WriteLine($"[{args.OperatorName}] {(args.Result.IsPass ? "OK" : "NG")}");
```

## Project Structure

```
VisionSharp/
├── src/
│   ├── VisionSharp.Core/           # Pipeline engine, models, abstractions
│   ├── VisionSharp.Operators/      # 8 built-in vision operators
│   ├── VisionSharp.Inference/      # ONNX Runtime AI inference
│   ├── VisionSharp.Calibration/    # Pixel calibration & distortion correction
│   ├── VisionSharp.Communication/  # PLC communication (Modbus TCP)
│   ├── VisionSharp.Dashboard/      # ASP.NET Core web dashboard
│   ├── VisionSharp.Filters/        # Gaussian, median, morphology, sharpen, histogram EQ
│   ├── VisionSharp.Geometry/       # Point, line, circle, fitting, RANSAC, coordinate system
│   ├── VisionSharp.Tools/          # Caliper, line find, circle find
│   ├── VisionSharp.IO/             # BMP codec, pipeline serialization
│   ├── VisionSharp.Drawing/        # Image graphics rendering
│   ├── VisionSharp.Camera/         # Camera acquisition abstractions
│   ├── VisionSharp.Color/          # Color space conversion
│   ├── VisionSharp.Barcode/        # 1D/2D barcode decoding
│   ├── VisionSharp.PatMax/         # Pattern matching (PatMax-style)
│   └── VisionSharp.OCR/            # Optical character recognition
├── tests/                          # 10 test projects, 110 unit tests
├── samples/
│   └── VisionSharp.QuickStart/
├── .github/workflows/ci.yml
└── VisionSharp.sln
```

## Requirements

- .NET 8.0+
- (Optional) ONNX Runtime 1.17+ for AI inference

## Roadmap

- [x] Pipeline engine with conditional execution
- [x] 8 built-in operators (threshold, blob, edge, template match, brightness, measurement, histogram, contour)
- [x] ONNX inference (classification + YOLO detection)
- [x] Pixel calibration (uniform, 2-point, N-point affine)
- [x] Distortion correction (Brown-Conrady model)
- [x] PLC communication (Modbus TCP + simulated client)
- [x] Web dashboard with yield monitoring
- [x] 110 unit tests
- [x] Image I/O (BMP codec, pipeline serialization)
- [x] Camera acquisition abstractions
- [x] Filters (Gaussian, median, morphology, sharpen, histogram EQ)
- [x] Geometry (point, line, circle, fitting, RANSAC, coordinate system)
- [x] Tools (caliper, line find, circle find)
- [x] Drawing (image graphics rendering)
- [x] Color space conversion
- [x] Barcode (1D/2D decoding)
- [x] PatMax-style pattern matching
- [x] OCR (optical character recognition)
- [x] NuGet package publishing
- [ ] Performance benchmarks
- [ ] More PLC protocols (S7, MC Protocol, Fins)

## License

[MIT](LICENSE)
