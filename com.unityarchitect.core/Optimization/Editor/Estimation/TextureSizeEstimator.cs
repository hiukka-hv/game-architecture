using System;
using UnityEngine.Experimental.Rendering;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal static class TextureSizeEstimator
    {
        public static long EstimateImportedBytes(
            OptimizationAssetSnapshot.AssetRecord record)
        {
            return record == null ? 0L : EstimatePayloadBytes(
                record.Width, record.Height, record.HasMipMaps,
                record.ImportedGraphicsFormat);
        }

        internal static long EstimatePayloadBytes(
            int width, int height, bool hasMipMaps, GraphicsFormat format)
        {
            if (width <= 0 || height <= 0 || format == GraphicsFormat.None)
            {
                return 0L;
            }

            long bytes = 0L;
            do
            {
                bytes += GraphicsFormatUtility.ComputeMipmapSize(width, height, format);
                if (!hasMipMaps || (width == 1 && height == 1))
                {
                    break;
                }
                width = Math.Max(1, width / 2);
                height = Math.Max(1, height / 2);
            }
            while (true);
            return bytes;
        }

        public static long EstimateWithMaxSize(
            OptimizationAssetSnapshot.AssetRecord record, int maxSize)
        {
            if (record == null || maxSize <= 0)
            {
                return 0L;
            }

            int largest = Math.Max(record.Width, record.Height);
            double scale = largest > maxSize ? maxSize / (double)largest : 1d;
            return EstimatePayloadBytes(
                Math.Max(1, (int)Math.Round(record.Width * scale)),
                Math.Max(1, (int)Math.Round(record.Height * scale)),
                record.HasMipMaps, record.ImportedGraphicsFormat);
        }
    }
}
