using VisionSharp.Core.Models;

namespace VisionSharp.Barcode;

/// <summary>
/// Code 128 barcode decoder. Scans horizontal lines of the image looking for valid barcodes.
/// Supports Code 128 A, B, and C character sets.
/// </summary>
public sealed class Code128Decoder
{
    // Code 128 patterns: each symbol = 6 bars (3 black + 3 white), 11 modules wide
    private static readonly int[][] Patterns =
    [
        [2,1,2,2,2,2], [2,2,2,1,2,2], [2,2,2,2,2,1], [1,2,1,2,2,3], [1,2,1,3,2,2],
        [1,3,1,2,2,2], [1,2,2,2,1,3], [1,2,2,3,1,2], [1,3,2,2,1,2], [2,2,1,2,1,3],
        [2,2,1,3,1,2], [2,3,1,2,1,2], [1,1,2,2,3,2], [1,2,2,1,3,2], [1,2,2,2,3,1],
        [1,1,3,2,2,2], [1,2,3,1,2,2], [1,2,3,2,2,1], [2,2,3,2,1,1], [2,2,1,1,3,2],
        [2,2,1,2,3,1], [2,1,3,2,1,2], [2,2,3,1,1,2], [3,1,2,1,3,1], [3,1,1,2,2,2],
        [3,2,1,1,2,2], [3,2,1,2,2,1], [3,1,2,2,1,2], [3,2,2,1,1,2], [3,2,2,2,1,1],
        [2,1,2,1,2,3], [2,1,2,3,2,1], [2,3,2,1,2,1], [1,1,1,3,2,3], [1,3,1,1,2,3],
        [1,3,1,3,2,1], [1,1,2,3,1,3], [1,3,2,1,1,3], [1,3,2,3,1,1], [2,1,1,3,1,3],
        [2,3,1,1,1,3], [2,3,1,3,1,1], [1,1,2,1,3,3], [1,1,2,3,3,1], [1,3,2,1,3,1],
        [1,1,3,1,2,3], [1,1,3,3,2,1], [1,3,3,1,2,1], [3,1,3,1,2,1], [2,1,1,3,3,1],
        [2,3,1,1,3,1], [2,1,3,1,1,3], [2,1,3,3,1,1], [2,1,3,1,3,1], [3,1,1,1,2,3],
        [3,1,1,3,2,1], [3,3,1,1,2,1], [3,1,2,1,1,3], [3,1,2,3,1,1], [3,3,2,1,1,1],
        [3,1,4,1,1,1], [2,2,1,4,1,1], [4,3,1,1,1,1], [1,1,1,2,2,4], [1,1,1,4,2,2],
        [1,2,1,1,2,4], [1,2,1,4,2,1], [1,4,1,1,2,2], [1,4,1,2,2,1], [1,1,2,2,1,4],
        [1,1,2,4,1,2], [1,2,2,1,1,4], [1,2,2,4,1,1], [1,4,2,1,1,2], [1,4,2,2,1,1],
        [2,4,1,2,1,1], [2,2,1,1,1,4], [4,1,3,1,1,1], [2,4,1,1,1,2], [1,3,4,1,1,1],
        [1,1,1,2,4,2], [1,2,1,1,4,2], [1,2,1,2,4,1], [1,1,4,2,1,2], [1,2,4,1,1,2],
        [1,2,4,2,1,1], [4,1,1,2,1,2], [4,2,1,1,1,2], [4,2,1,2,1,1], [2,1,2,1,4,1],
        [2,1,4,1,2,1], [4,1,2,1,2,1], [1,1,1,1,4,3], [1,1,1,3,4,1], [1,3,1,1,4,1],
        [1,1,4,1,1,3], [1,1,4,3,1,1], [4,1,1,1,1,3], [4,1,1,3,1,1], [1,1,3,1,4,1],
        [1,1,4,1,3,1], [3,1,1,1,4,1], [4,1,1,1,3,1], [2,1,1,4,1,2], [2,1,1,2,1,4],
        [2,1,1,2,3,2], // 103=START_A, 104=START_B, 105=START_C, 106=STOP
    ];

    public List<BarcodeResult> Decode(VsImage image, int scanLines = 5)
    {
        var gray = image.Channels == 1 ? image : image.ToGrayscale();
        var results = new List<BarcodeResult>();

        // Scan multiple horizontal lines
        for (var s = 0; s < scanLines; s++)
        {
            var y = gray.Height * (s + 1) / (scanLines + 1);
            var line = new byte[gray.Width];
            Array.Copy(gray.Data, y * gray.Width, line, 0, gray.Width);

            var decoded = DecodeLine(line);
            if (decoded != null && !results.Any(r => r.Data == decoded.Data))
                results.Add(decoded);
        }

        return results;
    }

    private BarcodeResult? DecodeLine(byte[] line)
    {
        // Binarize using local mean
        var binary = new bool[line.Length];
        var windowSize = Math.Max(line.Length / 20, 5);
        for (var i = 0; i < line.Length; i++)
        {
            var start = Math.Max(0, i - windowSize);
            var end = Math.Min(line.Length, i + windowSize);
            double sum = 0;
            for (var j = start; j < end; j++) sum += line[j];
            var mean = sum / (end - start);
            binary[i] = line[i] < mean;
        }

        // Find runs (alternating black/white widths)
        var runs = new List<int>();
        var currentColor = binary[0];
        var currentRun = 1;

        for (var i = 1; i < binary.Length; i++)
        {
            if (binary[i] == currentColor)
            {
                currentRun++;
            }
            else
            {
                runs.Add(currentRun);
                currentColor = binary[i];
                currentRun = 1;
            }
        }
        runs.Add(currentRun);

        // Try to decode starting from each run
        if (!binary[0]) // first run should be black (bar)
        {
            runs.RemoveAt(0);
        }

        // Need at least start + 1 data + checksum + stop = 4 symbols * 6 runs + 7 (stop)
        if (runs.Count < 31) return null;

        // Try to decode
        for (var startIdx = 0; startIdx <= runs.Count - 31; startIdx++)
        {
            var result = TryDecode(runs, startIdx);
            if (result != null) return result;
        }

        return null;
    }

    private BarcodeResult? TryDecode(List<int> runs, int startIdx)
    {
        // Decode first symbol (should be START)
        var (startCode, unitWidth) = DecodeSymbol(runs, startIdx);
        if (startCode < 103 || startCode > 105 || unitWidth < 0.5) return null;

        var symbols = new List<int> { startCode };
        var idx = startIdx + 6;

        while (idx + 5 < runs.Count)
        {
            var (code, _) = DecodeSymbolWithUnit(runs, idx, unitWidth);
            if (code < 0) break;

            if (code == 106) // STOP
            {
                // Verify checksum
                if (symbols.Count < 3) return null;

                var checksum = symbols[0];
                for (var i = 1; i < symbols.Count - 1; i++)
                    checksum += symbols[i] * i;
                checksum %= 103;

                if (checksum != symbols[^1]) return null;

                // Decode to string
                var isCodeB = startCode == 104;
                var chars = new List<char>();
                for (var i = 1; i < symbols.Count - 1; i++)
                {
                    var val = symbols[i];
                    if (isCodeB && val >= 0 && val <= 94)
                        chars.Add((char)(val + 32));
                    else if (!isCodeB && val >= 0 && val <= 63)
                        chars.Add((char)(val + 32));
                }

                if (chars.Count == 0) return null;
                return new BarcodeResult("Code128", new string(chars.ToArray()));
            }

            symbols.Add(code);
            idx += 6;
        }

        return null;
    }

    private (int Code, double UnitWidth) DecodeSymbol(List<int> runs, int startIdx)
    {
        if (startIdx + 5 >= runs.Count) return (-1, 0);

        var widths = new int[6];
        var total = 0;
        for (var i = 0; i < 6; i++)
        {
            widths[i] = runs[startIdx + i];
            total += widths[i];
        }

        var unitWidth = total / 11.0;

        // Normalize to modules
        var modules = new int[6];
        for (var i = 0; i < 6; i++)
            modules[i] = Math.Max(1, (int)Math.Round(widths[i] / unitWidth));

        // Match against patterns
        for (var p = 0; p < Patterns.Length; p++)
        {
            var match = true;
            for (var i = 0; i < 6; i++)
            {
                if (modules[i] != Patterns[p][i]) { match = false; break; }
            }
            if (match) return (p, unitWidth);
        }

        return (-1, unitWidth);
    }

    private (int Code, double UnitWidth) DecodeSymbolWithUnit(List<int> runs, int startIdx, double expectedUnit)
    {
        if (startIdx + 5 >= runs.Count) return (-1, 0);

        var widths = new int[6];
        for (var i = 0; i < 6; i++)
            widths[i] = runs[startIdx + i];

        var modules = new int[6];
        for (var i = 0; i < 6; i++)
            modules[i] = Math.Max(1, (int)Math.Round(widths[i] / expectedUnit));

        for (var p = 0; p < Patterns.Length; p++)
        {
            var match = true;
            for (var i = 0; i < 6; i++)
            {
                if (modules[i] != Patterns[p][i]) { match = false; break; }
            }
            if (match) return (p, expectedUnit);
        }

        return (-1, expectedUnit);
    }
}

public sealed record BarcodeResult(string Format, string Data);
