using System;

namespace Populous.App.Original
{
    /// <summary>
    /// The gamma a PNG file declares (its <c>gAMA</c> chunk), which Unity's importer corrects and <c>LoadImage</c> ignores: the
    /// sky layers of the original say 1/1.8, and without it they come out darker.
    /// </summary>
    internal static class PngGamma
    {
        private const int Signature = 8;
        private const int Header = 8;
        private const int Crc = 4;
        private const double Screen = 1 / 2.2;

        /// <summary>For each value of a channel, the one to show; null when the file declares no gamma or the screen's.</summary>
        public static byte[] CurveOf(byte[] png)
        {
            double gamma = Of(png);
            if (gamma <= 0 || Math.Abs(gamma - Screen) < 0.001)
            {
                return null;
            }

            double power = Screen / gamma;
            var curve = new byte[256];
            for (int i = 0; i < curve.Length; i++)
            {
                curve[i] = (byte)((Math.Pow(i / 255.0, power) * 255) + 0.5);
            }

            return curve;
        }

        // Chunks: length, name, data, checksum. gAMA comes before the pixels; an sRGB chunk overrides it.
        private static double Of(byte[] png)
        {
            double gamma = 0;
            long at = Signature;
            while (at + Header <= png.Length)
            {
                int start = (int)at;
                uint length = Big(png, start), name = Big(png, start + 4);
                if (name == Name("IDAT") || name == Name("sRGB"))
                {
                    return name == Name("sRGB") ? 0 : gamma;
                }

                if (name == Name("gAMA") && start + Header + 4 <= png.Length)
                {
                    gamma = Big(png, start + Header) / 100000.0;
                }

                at += Header + (long)length + Crc;
            }

            return gamma;
        }

        private static uint Name(string name) => ((uint)name[0] << 24) | ((uint)name[1] << 16) | ((uint)name[2] << 8) | name[3];

        private static uint Big(byte[] bytes, int at) =>
            ((uint)bytes[at] << 24) | ((uint)bytes[at + 1] << 16) | ((uint)bytes[at + 2] << 8) | bytes[at + 3];
    }
}
