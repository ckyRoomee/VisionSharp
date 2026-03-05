using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;

namespace VisionSharp.Inference;

/// <summary>
/// Runs an ONNX classification model (e.g., defect classification, OK/NG detection).
/// Expects a model with a single image input and classification output.
/// </summary>
public sealed class OnnxClassificationOperator : OperatorBase, IDisposable
{
    private readonly InferenceSession _session;
    private readonly string _inputName;

    public override string Name => "OnnxClassification";

    public int InputWidth { get; }
    public int InputHeight { get; }
    public int InputChannels { get; }
    public string[] Labels { get; set; } = ["OK", "NG"];
    public double ConfidenceThreshold { get; set; } = 0.5;

    /// <summary>
    /// Normalization: pixel = (pixel / 255.0 - Mean) / Std
    /// </summary>
    public float[] Mean { get; set; } = [0.485f, 0.456f, 0.406f];
    public float[] Std { get; set; } = [0.229f, 0.224f, 0.225f];

    public OnnxClassificationOperator(string modelPath, int inputWidth = 224, int inputHeight = 224, int inputChannels = 3)
    {
        InputWidth = inputWidth;
        InputHeight = inputHeight;
        InputChannels = inputChannels;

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
        var output = results.First().AsEnumerable<float>().ToArray();

        // Apply softmax
        var probabilities = Softmax(output);
        var maxIdx = 0;
        var maxProb = probabilities[0];
        for (var i = 1; i < probabilities.Length; i++)
        {
            if (probabilities[i] > maxProb)
            {
                maxProb = probabilities[i];
                maxIdx = i;
            }
        }

        var label = maxIdx < Labels.Length ? Labels[maxIdx] : $"class_{maxIdx}";
        context.Set("classification_label", label);
        context.Set("classification_confidence", (double)maxProb);
        context.Set("classification_probabilities", probabilities);

        var metadata = new Dictionary<string, object>
        {
            ["label"] = label,
            ["confidence"] = maxProb,
            ["class_index"] = maxIdx
        };

        // Convention: index 0 = OK, index > 0 = defect types
        var isDefect = maxIdx > 0 && maxProb >= ConfidenceThreshold;
        return isDefect
            ? Fail([new Region(0, 0, image.Width, image.Height, maxProb, label)], metadata)
            : Pass();
    }

    private DenseTensor<float> PreprocessImage(VsImage image)
    {
        // Simple bilinear resize + normalize
        var tensor = new DenseTensor<float>([1, InputChannels, InputHeight, InputWidth]);

        var scaleX = (double)image.Width / InputWidth;
        var scaleY = (double)image.Height / InputHeight;

        for (var c = 0; c < InputChannels; c++)
        {
            var mean = c < Mean.Length ? Mean[c] : 0f;
            var std = c < Std.Length ? Std[c] : 1f;

            for (var y = 0; y < InputHeight; y++)
            {
                for (var x = 0; x < InputWidth; x++)
                {
                    var srcX = (int)(x * scaleX);
                    var srcY = (int)(y * scaleY);
                    srcX = Math.Min(srcX, image.Width - 1);
                    srcY = Math.Min(srcY, image.Height - 1);

                    byte pixelValue;
                    if (image.Channels == 1)
                    {
                        pixelValue = image.Data[srcY * image.Width + srcX];
                    }
                    else
                    {
                        // BGR to RGB: channel 0(B)->2(R), 1(G)->1(G), 2(R)->0(B)
                        var srcChannel = InputChannels == 3 ? (2 - c) : c;
                        srcChannel = Math.Min(srcChannel, image.Channels - 1);
                        pixelValue = image.Data[(srcY * image.Width + srcX) * image.Channels + srcChannel];
                    }

                    tensor[0, c, y, x] = (pixelValue / 255f - mean) / std;
                }
            }
        }

        return tensor;
    }

    private static float[] Softmax(float[] logits)
    {
        var max = logits.Max();
        var exps = logits.Select(x => MathF.Exp(x - max)).ToArray();
        var sum = exps.Sum();
        return exps.Select(x => x / sum).ToArray();
    }

    public void Dispose() => _session.Dispose();
}
