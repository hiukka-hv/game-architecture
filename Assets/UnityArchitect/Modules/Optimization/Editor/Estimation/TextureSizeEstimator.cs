using System;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal static class TextureSizeEstimator
    {
        public static long EstimateImportedBytes(
            int width,
            int height,
            bool hasMipMaps,
            bool isCompressed)
        {
            int safeWidth = Math.Max(1, width);
            int safeHeight = Math.Max(1, height);
            double bytesPerPixel = isCompressed ? 1d : 4d;
            double mipFactor = hasMipMaps ? 4d / 3d : 1d;
            return (long)Math.Ceiling(
                safeWidth * (double)safeHeight * bytesPerPixel * mipFactor);
        }

        public static long EstimateWithMaxSize(
            OptimizationAssetSnapshot.AssetRecord record,
            int maxSize,
            bool isCompressed)
        {
            if (record == null)
            {
                return 0L;
            }

            int largest = Math.Max(record.Width, record.Height);
            if (largest <= 0 || largest <= maxSize)
            {
                return EstimateImportedBytes(
                    record.Width,
                    record.Height,
                    record.HasMipMaps,
                    isCompressed);
            }

            double scale = maxSize / (double)largest;
            int width = Math.Max(1, (int)Math.Round(record.Width * scale));
            int height = Math.Max(1, (int)Math.Round(record.Height * scale));
            return EstimateImportedBytes(
                width,
                height,
                record.HasMipMaps,
                isCompressed);
        }
    }
}
