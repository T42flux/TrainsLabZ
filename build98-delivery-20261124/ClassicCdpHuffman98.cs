// Adaptive CDP Huffman wire rules based on CdpUnpack, revision d0575ce9c3425a00478b0d9c4f726e918d4022ca.
// Copyright (c) 2026 cdptool contributors
// Copyright (C) 2026 Peter Grønbæk Andersen <peter@grnbk.io>
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

namespace TrainzLab.Assets;

internal static class ClassicCdpHuffman98
{
    private const int EndOfStream = 272;
    private const int MaximumMemberBytes = 64 * 1024 * 1024;
    private static readonly (int Base, int Extra)[] Lengths =
    [
        (0, 0), (1, 0), (2, 0), (3, 0), (4, 0), (5, 1), (7, 1), (9, 2),
        (13, 2), (17, 3), (25, 3), (33, 4), (49, 4), (65, 5), (97, 5), (129, 7)
    ];

    /// <summary>Decodes a bounded CDP LZSS level 7–15 member after its mode byte.</summary>
    internal static byte[] Decode(ReadOnlySpan<byte> compressed, int mode, int uncompressedSize, string memberName,
        CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (uncompressedSize is < 0 or > MaximumMemberBytes)
            throw Invalid("The declared output size is outside the member budget", memberName);
        var (distanceBits, distanceSymbols, extraBits) = mode switch
        {
            0 => (8, 16, 4),
            1 => (12, 64, 6),
            2 => (14, 64, 8),
            _ => throw Invalid("Unsupported mode", memberName)
        };
        if (uncompressedSize == 0) return [];
        if (compressed.IsEmpty) throw Invalid("Truncated bitstream", memberName);

        var bits = new MemberBits(compressed, memberName);
        var tokens = new AdaptiveTree(274, memberName);
        var distances = new AdaptiveTree(distanceSymbols, memberName);
        var result = new byte[uncompressedSize];
        int distanceMask = (1 << distanceBits) - 1;
        int nextCancellation = 0;
        int position = 0;
        while (position < result.Length)
        {
            if (position >= nextCancellation)
            {
                cancellation.ThrowIfCancellationRequested();
                nextCancellation = position + 16384;
            }
            int symbol = tokens.Read(ref bits);
            if (symbol == EndOfStream) throw Invalid("End marker precedes the declared member size", memberName);
            if (symbol > EndOfStream) throw Invalid("Invalid literal or match symbol", memberName);
            if (symbol < 256)
            {
                result[position++] = (byte)symbol;
                continue;
            }

            var (baseLength, lengthBits) = Lengths[symbol - 256];
            int length = baseLength + bits.Read(lengthBits) + 3;
            int distance = ((distances.Read(ref bits) << extraBits) | bits.Read(extraBits)) & distanceMask;
            distance = Math.Max(1, distance);
            // The host's initial dictionary is zero-filled and its final copy stops at the declared size.
            int end = Math.Min(position + length, result.Length);
            while (position < end)
            {
                result[position] = distance <= position ? result[position - distance] : (byte)0;
                position++;
            }
        }
        // The host uses the declared size for termination. Any end marker or padding stays inside this member frame.
        return result;
    }

    private static InvalidDataException Invalid(string reason, string name) =>
        new($"Classic CDP Huffman member {name}: {reason}.");

    private ref struct MemberBits(ReadOnlySpan<byte> data, string name)
    {
        private readonly ReadOnlySpan<byte> source = data;
        private int position;
        private int bit;

        internal int Read(int count)
        {
            if (count == 0) return 0;
            if (position == source.Length) throw Invalid("Truncated bitstream", name);
            int code = source[position] >> bit;
            int end = bit + count;
            if (end > 8)
            {
                if (position + 1 == source.Length) throw Invalid("Truncated bitstream", name);
                code |= source[position + 1] << (8 - bit);
            }
            position += end >> 3;
            bit = end & 7;
            return code & ((1 << count) - 1);
        }
    }

    private sealed class AdaptiveTree
    {
        private const int Leaf = 0x8000;
        private const int RescaleThreshold = 0x7fff;
        private const int Unassigned = -1;
        private const int MaximumDepth = 50;

        private readonly int[] frequencies;
        private readonly int[] parents;
        private readonly int[] children;
        private readonly int[] symbolNodes;
        private readonly int root;
        private readonly string memberName;

        internal AdaptiveTree(int leaves, string memberName)
        {
            this.memberName = memberName;
            int count = leaves * 2 - 1;
            root = count - 1;
            frequencies = new int[count];
            parents = new int[count];
            children = new int[count];
            symbolNodes = new int[leaves];
            for (int i = 0; i < leaves; i++)
            {
                frequencies[i] = 1;
                children[i] = i | Leaf;
                symbolNodes[i] = i;
            }
            for (int i = leaves, child = 0; i <= root; i++, child += 2)
            {
                frequencies[i] = frequencies[child] + frequencies[child + 1];
                children[i] = child;
                parents[child] = parents[child + 1] = i;
            }
            parents[root] = root;
        }

        internal int Read(ref MemberBits bits)
        {
            int child = children[root];
            for (int depth = 0; (child & Leaf) == 0; depth++)
            {
                int node = child + bits.Read(1);
                if ((uint)node >= root || depth >= MaximumDepth) throw BrokenTree();
                child = children[node];
            }
            int symbol = child & ~Leaf;
            if ((uint)symbol >= symbolNodes.Length) throw BrokenTree();
            Update(symbol);
            return symbol;
        }

        private void Update(int symbol)
        {
            if (frequencies[root] > RescaleThreshold) Rescale();
            int node = symbolNodes[symbol];
            for (int depth = 0; node != root; depth++)
            {
                if ((uint)node >= root || depth >= MaximumDepth) throw BrokenTree();
                int frequency = ++frequencies[node];
                if (frequencies[node + 1] < frequency)
                {
                    // Move to the end of the equal-weight block before visiting the parent.
                    int next = node + 2;
                    while (next <= root && frequencies[next] < frequency) next++;
                    int other = next - 1;
                    if (other == root) throw BrokenTree();
                    int oldChild = children[node];
                    int newChild = children[other];
                    PlaceChild(newChild, node);
                    PlaceChild(oldChild, other);
                    frequencies[node] = frequencies[other];
                    frequencies[other] = frequency;
                    node = other;
                }
                int parent = parents[node];
                if (parent <= node || parent > root) throw BrokenTree();
                node = parent;
            }
            frequencies[root]++;
        }

        private void PlaceChild(int child, int owner)
        {
            if ((child & Leaf) != 0)
            {
                int symbol = child & ~Leaf;
                if ((uint)symbol >= symbolNodes.Length) throw BrokenTree();
                symbolNodes[symbol] = owner;
            }
            else
            {
                if ((uint)child >= root) throw BrokenTree();
                parents[child] = parents[child + 1] = owner;
            }
            children[owner] = child;
        }

        private void Rescale()
        {
            int remainingLeaves = symbolNodes.Length;
            for (int i = 0; i < root; i++)
                if ((children[i] & Leaf) != 0) frequencies[i] = (frequencies[i] + 1) >> 1;
            Array.Fill(parents, Unassigned);

            int pairScan = 0, nodeScan = 0;
            while (true)
            {
                while (pairScan < root && parents[pairScan] != Unassigned) pairScan++;
                if (pairScan >= root)
                {
                    parents[root] = root;
                    return;
                }
                int left = pairScan;
                int right = left + 1;
                pairScan += 2;

                while (nodeScan <= root)
                {
                    if ((children[nodeScan] & Leaf) != 0) remainingLeaves--;
                    else if (parents[nodeScan] == Unassigned) break;
                    nodeScan++;
                }
                if (nodeScan > root) throw BrokenTree();
                int slot = nodeScan++;
                int weight = frequencies[left] + frequencies[right];
                int insertion = slot;
                if (slot > 0 && frequencies[slot - 1] > weight)
                {
                    while (insertion > 0 && frequencies[insertion - 1] > weight)
                    {
                        int prior = insertion - 1;
                        frequencies[insertion] = frequencies[prior];
                        PlaceChild(children[prior], insertion);
                        insertion = prior;
                    }
                }
                else if (remainingLeaves > 0)
                {
                    int scan = nodeScan;
                    while (remainingLeaves > 0)
                    {
                        while (scan < root && (children[scan] & Leaf) == 0) scan++;
                        if (scan >= root || frequencies[scan] >= weight) break;
                        frequencies[insertion] = frequencies[scan];
                        PlaceChild(children[scan], insertion);
                        parents[insertion] = Unassigned;
                        insertion = nodeScan++;
                        children[scan++] = 0;
                        remainingLeaves--;
                    }
                }
                frequencies[insertion] = weight;
                PlaceChild(left, insertion);
            }
        }

        private InvalidDataException BrokenTree() => Invalid("Invalid adaptive codebook", memberName);
    }
}
