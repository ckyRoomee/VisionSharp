using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;

namespace VisionSharp.Inference;

/// <summary>
/// Runs a YOLO-style ONNX detection model. Outputs bounding boxes with labels and scores.
/// Supports standard YOLO output format: [batch, num_detections, 5+num_classes] or [batch, 5+num_classes, num_detections].
/// </summary>
public sealed class OnnxDetectionOperator : OperatorBase, IDisposable
{
    private readonly InferenceSession _session;
    private readonly string _inputName;

    public override string Name => "OnnxDetection";

    public int InputWidth { get; }
    public int InputHeight { get; }
    public string[] Labels { get; set; } = [];
    public double ConfidenceThreshold { get; set; } = 0.5;
    public double NmsIouThreshold { get; set; } = 0.45;
    public int MaxDefectCount { get; set; } = 0;

    public OnnxDetectionOperator(string modelPath, int inputWidth = 640, int inputHeight = 640)
    {
        InputWidth = inputWidth;
        InputHeight = inputHeight;

        var options = new SessionOptions();
        options.GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL;
        _session = new InferenceSession(modelPath, options);
        _inputName = _session.InputMetadata.Keys.First();
    }

    protected override InspectionResult Process(VsImage image, PipelineContext context)
    {
        var tensor = PreprocessImage(image);
        var inputs = new List<NamedOnnxValue> { NamedOnnxValue.CreateFromTensor(_inputName, tensor) };

        using var results = _session.Run(inputs);
        var output = results.First().AsTensor<float>();

        var detections = ParseDetections(output, image.Width, image.Height);
        var nmsResults = ApplyNms(detections);

        context.Set("detections", nmsResults);

        return nmsResults.Count > MaxDefectCount
            ? Fail(nmsResults)
            : Pass(nmsResults);
    }

    private List<Region> ParseDetections(Tensor<float> output, int origWidth, int origHeight)
    {
        var regions = new List<Region>();
        var dims = output.Dimensions;

        // YOLOv8 format: [1, 4+num_classes, num_detections] → need transpose
        // YOLOv5 format: [1, num_detections, 5+num_classes]
        bool isV8Format = dims.Length == 3 && dims[1] < dims[2];

        var numDetections = isV8Format ? dims[2] : dims[1];
        var numValues = isV8Format ? dims[1] : dims[2];
        var numClasses = numValues - 4;

        var scaleX = (double)origWidth / InputWidth;
        var scaleY = (double)origHeight / InputHeight;

        for (var i = 0; i < numDetections; i++)
        {
            float cx, cy, w, h;
            if (isV8Format)
            {
                cx = output[0, 0, i];
                cy = output[0, 1, i];
                w = output[0, 2, i];
                h = output[0, 3, i];
            }
            else
            {
                cx = output[0, i, 0];
                cy = output[0, i, 1];
                w = output[0, i, 2];
                h = output[0, i, 3];
            }

            // Find best class
            var bestClass = 0;
            var bestScore = float.MinValue;
            for (var c = 0; c < numClasses; c++)
            {
                var score = isV8Format ? output[0, 4 + c, i] : output[0, i, 4 + c];
                if (score > bestScore)
                {
                    bestScore = score;
                    bestClass = c;
                }
            }

            if (bestScore < ConfidenceThreshold) continue;

            var x1 = (int)((cx - w / 2) * scaleX);
            var y1 = (int)((cy - h / 2) * scaleY);
            var rw = (int)(w * scaleX);
            var rh = (int)(h * scaleY);

            x1 = Math.Max(0, Math.Min(x1, origWidth - 1));
            y1 = Math.Max(0, Math.Min(y1, origHeight - 1));
            rw = Math.Min(rw, origWidth - x1);
            rh = Math.Min(rh, origHeight - y1);

            var label = bestClass < Labels.Length ? Labels[bestClass] : $"class_{bestClass}";
            regions.Add(new Region(x1, y1, rw, rh, bestScore, label));
        }

        return regions;
    }

    private List<Region> ApplyNms(List<Region> regions)
    {
        var sorted = regions.OrderByDescending(r => r.Score).ToList();
        var keep = new List<Region>();

        while (sorted.Count > 0)
        {
            var best = sorted[0];
            keep.Add(best);
            sorted.RemoveAt(0);
            sorted.RemoveAll(r => best.IoU(r) > NmsIouThreshold);
        }

        return keep;
    }

    private DenseTensor<float> PreprocessImage(VsImage image)
    {
        var tensor = new DenseTensor<float>([1, 3, InputHeight, InputWidth]);
        var scaleX = (double)image.Width / InputWidth;
        var scaleY = (double)image.Height / InputHeight;

        for (var y = 0; y < InputHeight; y++)
        {
            for (var x = 0; x < InputWidth; x++)
            {
                var srcX = Math.Min((int)(x * scaleX), image.Width - 1);
                var srcY = Math.Min((int)(y * scaleY), image.Height - 1);

                for (var c = 0; c < 3; c++)
                {
                    byte val;
                    if (image.Channels == 1)
                    {
                        val = image.Data[srcY * image.Width + srcX];
                    }
                    else
                    {
                        var srcC = Math.Min(2 - c, image.Channels - 1); // BGR→RGB
                        val = image.Data[(srcY * image.Width + srcX) * image.Channels + srcC];
                    }
                    tensor[0, c, y, x] = val / 255f;
                }
            }
        }

        return tensor;
    }

    public void Dispose() => _session.Dispose();
}
