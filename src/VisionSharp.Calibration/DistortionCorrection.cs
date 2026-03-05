using VisionSharp.Core.Models;

namespace VisionSharp.Calibration;

/// <summary>
/// Applies radial and tangential distortion correction to images.
/// Uses the Brown-Conrady distortion model (same as OpenCV).
/// </summary>
public sealed class DistortionCorrection
{
    // Intrinsics
    public double Fx { get; set; } = 1000;
    public double Fy { get; set; } = 1000;
    public double Cx { get; set; } = 320;
    public double Cy { get; set; } = 240;

    // Radial distortion coefficients
    public double K1 { get; set; }
    public double K2 { get; set; }
    public double K3 { get; set; }

    // Tangential distortion coefficients
    public double P1 { get; set; }
    public double P2 { get; set; }

    /// <summary>
    /// Sets camera intrinsics.
    /// </summary>
    public void SetIntrinsics(double fx, double fy, double cx, double cy)
    {
        Fx = fx; Fy = fy; Cx = cx; Cy = cy;
    }

    /// <summary>
    /// Sets distortion coefficients [k1, k2, p1, p2, k3].
    /// </summary>
    public void SetDistortion(double k1, double k2, double p1, double p2, double k3 = 0)
    {
        K1 = k1; K2 = k2; P1 = p1; P2 = p2; K3 = k3;
    }

    /// <summary>
    /// Undistorts an image using the configured camera parameters.
    /// Uses inverse mapping with bilinear interpolation.
    /// </summary>
    public VsImage Undistort(VsImage image)
    {
        var w = image.Width;
        var h = image.Height;
        var result = new byte[w * h * image.Channels];

        for (var dy = 0; dy < h; dy++)
        {
            for (var dx = 0; dx < w; dx++)
            {
                // Normalize destination pixel
                var xn = (dx - Cx) / Fx;
                var yn = (dy - Cy) / Fy;

                // Apply distortion model (inverse: find source for this destination)
                var r2 = xn * xn + yn * yn;
                var r4 = r2 * r2;
                var r6 = r4 * r2;

                var radial = 1.0 + K1 * r2 + K2 * r4 + K3 * r6;

                var xd = xn * radial + 2 * P1 * xn * yn + P2 * (r2 + 2 * xn * xn);
                var yd = yn * radial + P1 * (r2 + 2 * yn * yn) + 2 * P2 * xn * yn;

                // Back to pixel coordinates
                var sx = xd * Fx + Cx;
                var sy = yd * Fy + Cy;

                // Bilinear interpolation
                if (sx < 0 || sx >= w - 1 || sy < 0 || sy >= h - 1) continue;

                var x0 = (int)sx;
                var y0 = (int)sy;
                var fx = sx - x0;
                var fy = sy - y0;

                for (var c = 0; c < image.Channels; c++)
                {
                    var v00 = image.Data[(y0 * w + x0) * image.Channels + c];
                    var v10 = image.Data[(y0 * w + x0 + 1) * image.Channels + c];
                    var v01 = image.Data[((y0 + 1) * w + x0) * image.Channels + c];
                    var v11 = image.Data[((y0 + 1) * w + x0 + 1) * image.Channels + c];

                    var val = v00 * (1 - fx) * (1 - fy)
                              + v10 * fx * (1 - fy)
                              + v01 * (1 - fx) * fy
                              + v11 * fx * fy;

                    result[(dy * w + dx) * image.Channels + c] = (byte)Math.Clamp(val, 0, 255);
                }
            }
        }

        return new VsImage(w, h, image.Channels, result);
    }

    /// <summary>
    /// Undistorts a single point from distorted pixel coordinates to undistorted pixel coordinates.
    /// Uses iterative refinement.
    /// </summary>
    public (double X, double Y) UndistortPoint(double px, double py, int iterations = 10)
    {
        var xn = (px - Cx) / Fx;
        var yn = (py - Cy) / Fy;

        // Iteratively solve for undistorted normalized coordinates
        var xu = xn;
        var yu = yn;

        for (var i = 0; i < iterations; i++)
        {
            var r2 = xu * xu + yu * yu;
            var r4 = r2 * r2;
            var r6 = r4 * r2;
            var radial = 1.0 + K1 * r2 + K2 * r4 + K3 * r6;

            var dx = 2 * P1 * xu * yu + P2 * (r2 + 2 * xu * xu);
            var dy = P1 * (r2 + 2 * yu * yu) + 2 * P2 * xu * yu;

            xu = (xn - dx) / radial;
            yu = (yn - dy) / radial;
        }

        return (xu * Fx + Cx, yu * Fy + Cy);
    }
}
