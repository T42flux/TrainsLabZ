using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    // Candidate index tails overlap. Derive the search bound from the actual
    // payload instead of silently excluding routes with more than64boards.
    // Visit every word once and retain the original unique/in-range split gate.
    private static (int Vertices, int IndexCount, int Matches) FindTerrainSplit87(byte[] blob)
    {
        int vertices = 0, indexCount = 0, matches = 0;
        int cursor = blob.Length;
        uint suffixMax = 0;
        int sectionFloatBytes = checked(TerrainSectionVertices * TerrainData.VertexStrideFloats * sizeof(float));
        int maximumSections = Math.Max(0, (blob.Length - sizeof(uint)) / sectionFloatBytes);
        for (int candidateSections = maximumSections; candidateSections >= 1; candidateSections--)
        {
            int v = candidateSections * TerrainSectionVertices;
            long floatBytes = (long)v * TerrainData.VertexStrideFloats * sizeof(float);
            long remaining = blob.Length - floatBytes;
            if (remaining < sizeof(uint) || remaining % sizeof(uint) != 0)
                continue;
            int count = (int)(remaining / sizeof(uint));
            if (count % 3 != 0)
                continue;
            if (BitConverter.IsLittleEndian && Vector.IsHardwareAccelerated)
            {
                var maximum = new Vector<uint>(suffixMax);
                var words = MemoryMarshal.Cast<byte, uint>(blob.AsSpan((int)floatBytes, cursor - (int)floatBytes));
                int processed = 0;
                while (processed <= words.Length - Vector<uint>.Count)
                {
                    maximum = Vector.Max(maximum, new Vector<uint>(words[processed..]));
                    processed += Vector<uint>.Count;
                }
                for (int lane = 0; lane < Vector<uint>.Count; lane++)
                    suffixMax = Math.Max(suffixMax, maximum[lane]);
                for (; processed < words.Length; processed++)
                    suffixMax = Math.Max(suffixMax, words[processed]);
                cursor = (int)floatBytes;
            }
            while (cursor > floatBytes)
            {
                cursor -= sizeof(uint);
                suffixMax = Math.Max(suffixMax,
                    BinaryPrimitives.ReadUInt32LittleEndian(blob.AsSpan(cursor, sizeof(uint))));
            }
            // Lower section counts have smaller bounds and longer suffixes.
            // Once out of range, none of those can become valid again.
            if (suffixMax >= v) break;
            if (suffixMax != v - 1)
                continue;
            matches++;
            vertices = v;
            indexCount = count;
        }
        return (vertices, indexCount, matches);
    }
}
