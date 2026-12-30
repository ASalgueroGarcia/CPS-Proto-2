#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Text;
using UnityEngine;

/// <summary>
/// Self-contained ISO/IEC 18004 QR Code encoder (Versions 1-5, ECC Level L, Byte mode, up to 106 UTF-8 bytes)
/// for generating crisp scannable <see cref="Texture2D"/> QR codes at runtime with zero external packages.
/// </summary>
public static class DebugQrCode
{
    private readonly struct VersionSpec
    {
        public readonly int Version;
        public readonly int Size;
        public readonly int DataCodewords;
        public readonly int EcCodewords;
        public readonly int AlignmentCenter; // 0 for Version 1 (no alignment pattern)

        public VersionSpec(int version, int dataCodewords, int ecCodewords, int alignmentCenter)
        {
            Version = version;
            Size = 17 + version * 4;
            DataCodewords = dataCodewords;
            EcCodewords = ecCodewords;
            AlignmentCenter = alignmentCenter;
        }
    }

    // ISO/IEC 18004 Table 9 — ECC Level L, single RS block (Versions 1..5).
    private static readonly VersionSpec[] Specs =
    {
        new VersionSpec(1, 19, 7, 0),
        new VersionSpec(2, 34, 10, 18),
        new VersionSpec(3, 55, 15, 22),
        new VersionSpec(4, 80, 20, 26),
        new VersionSpec(5, 108, 26, 30)
    };

    /// <summary>Encodes <paramref name="text"/> into a square boolean matrix (true = dark module).</summary>
    public static bool[,] Encode(string text)
    {
        byte[] payload = Encoding.UTF8.GetBytes(text ?? string.Empty);
        VersionSpec spec = PickVersion(payload.Length);

        byte[] data = BuildDataCodewords(payload, spec.DataCodewords);
        byte[] ec = ComputeReedSolomon(data, spec.EcCodewords);
        byte[] all = new byte[data.Length + ec.Length];
        Buffer.BlockCopy(data, 0, all, 0, data.Length);
        Buffer.BlockCopy(ec, 0, all, data.Length, ec.Length);

        int size = spec.Size;
        var isFunc = new bool[size, size];
        var baseModules = new bool[size, size];
        DrawFunctionPatterns(baseModules, isFunc, spec);
        PlaceDataBits(baseModules, isFunc, all, size);

        // Pick the mask (0..7) with the lowest ISO penalty score.
        int bestMask = 0;
        int bestPenalty = int.MaxValue;
        bool[,] bestMatrix = null;

        for (int mask = 0; mask < 8; mask++)
        {
            bool[,] candidate = ApplyMask(baseModules, isFunc, size, mask);
            DrawFormatInfo(candidate, size, mask);
            int penalty = ComputePenalty(candidate, size);
            if (penalty < bestPenalty)
            {
                bestPenalty = penalty;
                bestMask = mask;
                bestMatrix = candidate;
            }
        }

        return bestMatrix;
    }

    /// <summary>Creates a sharp point-filtered Texture2D (with a 4-module white quiet zone) for OnGUI/UI.</summary>
    public static Texture2D CreateTexture(string text, int pixelsPerModule = 4, int quietZone = 4)
    {
        bool[,] matrix = Encode(text);
        int size = matrix.GetLength(0);
        int totalModules = size + quietZone * 2;
        int texSize = totalModules * pixelsPerModule;

        var tex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color32 white = new Color32(255, 255, 255, 255);
        Color32 dark = new Color32(30, 20, 14, 255); // deep ink contrast on white quiet zone
        var pixels = new Color32[texSize * texSize];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = white;

        for (int r = 0; r < size; r++)
        {
            for (int c = 0; c < size; c++)
            {
                if (!matrix[r, c]) continue;
                int px0 = (c + quietZone) * pixelsPerModule;
                // Texture2D y=0 is bottom, QR row 0 is top.
                int py0 = (totalModules - 1 - (r + quietZone)) * pixelsPerModule;
                for (int dy = 0; dy < pixelsPerModule; dy++)
                {
                    int rowStart = (py0 + dy) * texSize + px0;
                    for (int dx = 0; dx < pixelsPerModule; dx++)
                        pixels[rowStart + dx] = dark;
                }
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, false);
        return tex;
    }

    private static VersionSpec PickVersion(int byteLength)
    {
        // Byte mode uses 4-bit mode + 8-bit length + 8*N bits -> needs ceil((12 + 8*N) / 8) = N + 2 codewords.
        int neededCodewords = byteLength + 2;
        foreach (VersionSpec spec in Specs)
        {
            if (neededCodewords <= spec.DataCodewords) return spec;
        }
        throw new ArgumentException($"QR payload too long ({byteLength} bytes; max supported is 106).");
    }

    private static byte[] BuildDataCodewords(byte[] payload, int capacityBytes)
    {
        int totalBits = capacityBytes * 8;
        var bits = new bool[totalBits];
        int pos = 0;

        void WriteBits(int value, int count)
        {
            for (int i = count - 1; i >= 0; i--)
                bits[pos++] = ((value >> i) & 1) != 0;
        }

        // Byte mode indicator (0100) + 8-bit character count + payload bytes.
        WriteBits(0b0100, 4);
        WriteBits(payload.Length, 8);
        foreach (byte b in payload) WriteBits(b, 8);

        // Terminator (up to 4 zero bits) + zero-pad to byte boundary (array is already zero-initialized).
        pos += Math.Min(4, totalBits - pos);
        while (pos % 8 != 0) pos++;

        var codewords = new byte[capacityBytes];
        int byteIndex = 0;
        for (int i = 0; i < pos; i += 8)
        {
            byte val = 0;
            for (int b = 0; b < 8; b++)
                val = (byte)((val << 1) | (bits[i + b] ? 1 : 0));
            codewords[byteIndex++] = val;
        }

        // Alternating pad codewords 0xEC, 0x11.
        bool toggle = true;
        while (byteIndex < capacityBytes)
        {
            codewords[byteIndex++] = toggle ? (byte)0xEC : (byte)0x11;
            toggle = !toggle;
        }

        return codewords;
    }

    // ---- Reed-Solomon over GF(256) with primitive polynomial 0x11D --------------------------

    private static byte[] ComputeReedSolomon(byte[] data, int ecCount)
    {
        byte[] gen = BuildGenerator(ecCount);
        var rem = new byte[ecCount];
        foreach (byte b in data)
        {
            byte factor = (byte)(b ^ rem[0]);
            Array.Copy(rem, 1, rem, 0, ecCount - 1);
            rem[ecCount - 1] = 0;
            for (int i = 0; i < ecCount; i++)
                rem[i] ^= GfMultiply(gen[i], factor);
        }
        return rem;
    }

    private static byte[] BuildGenerator(int degree)
    {
        // Monic polynomial stored without the leading x^degree coefficient (length = degree).
        var poly = new byte[degree];
        poly[degree - 1] = 1;
        byte root = 1;
        for (int i = 0; i < degree; i++)
        {
            for (int j = 0; j < degree; j++)
            {
                poly[j] = GfMultiply(poly[j], root);
                if (j + 1 < degree) poly[j] ^= poly[j + 1];
            }
            root = GfMultiply(root, 2);
        }
        return poly;
    }

    private static byte GfMultiply(byte a, byte b)
    {
        int res = 0;
        int aa = a;
        int bb = b;
        for (int i = 0; i < 8; i++)
        {
            if ((bb & 1) != 0) res ^= aa;
            bool carry = (aa & 0x80) != 0;
            aa = (aa << 1) & 0xFF;
            if (carry) aa ^= 0x1D;
            bb >>= 1;
        }
        return (byte)res;
    }

    // ---- Matrix layout ----------------------------------------------------------------------

    private static void DrawFunctionPatterns(bool[,] m, bool[,] func, VersionSpec spec)
    {
        int size = spec.Size;

        // Finder patterns + 1-module separators.
        DrawFinder(m, func, size, 0, 0);
        DrawFinder(m, func, size, 0, size - 7);
        DrawFinder(m, func, size, size - 7, 0);

        // Alignment pattern (Versions 2..5 have one at (center, center)).
        if (spec.AlignmentCenter > 0) DrawAlignment(m, func, spec.AlignmentCenter, spec.AlignmentCenter);

        // Timing patterns on row 6 and col 6.
        for (int i = 8; i < size - 8; i++)
        {
            bool dark = (i % 2) == 0;
            SetFunc(m, func, 6, i, dark);
            SetFunc(m, func, i, 6, dark);
        }

        // Fixed dark module at (size - 8, 8).
        SetFunc(m, func, size - 8, 8, true);

        // Reserve format info modules (actual bits written after masking).
        for (int i = 0; i <= 8; i++)
        {
            if (i != 6) { func[8, i] = true; func[i, 8] = true; }
        }
        for (int i = 0; i < 8; i++) func[8, size - 1 - i] = true;
        for (int i = 0; i < 7; i++) func[size - 1 - i, 8] = true;
    }

    private static void DrawFinder(bool[,] m, bool[,] func, int size, int r0, int c0)
    {
        for (int dr = -1; dr <= 7; dr++)
        {
            for (int dc = -1; dc <= 7; dc++)
            {
                int r = r0 + dr;
                int c = c0 + dc;
                if (r < 0 || r >= size || c < 0 || c >= size) continue;
                int dist = Math.Max(Math.Abs(dr - 3), Math.Abs(dc - 3));
                bool dark = dist != 2 && dist != 4;
                SetFunc(m, func, r, c, dark);
            }
        }
    }

    private static void DrawAlignment(bool[,] m, bool[,] func, int rCenter, int cCenter)
    {
        for (int dr = -2; dr <= 2; dr++)
        {
            for (int dc = -2; dc <= 2; dc++)
            {
                int dist = Math.Max(Math.Abs(dr), Math.Abs(dc));
                SetFunc(m, func, rCenter + dr, cCenter + dc, dist != 1);
            }
        }
    }

    private static void SetFunc(bool[,] m, bool[,] func, int r, int c, bool dark)
    {
        m[r, c] = dark;
        func[r, c] = true;
    }

    private static void PlaceDataBits(bool[,] m, bool[,] func, byte[] codewords, int size)
    {
        int bitIndex = 0;
        int totalBits = codewords.Length * 8;
        bool upward = true;

        for (int right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5; // skip vertical timing column
            for (int step = 0; step < size; step++)
            {
                int r = upward ? size - 1 - step : step;
                for (int dx = 0; dx < 2; dx++)
                {
                    int c = right - dx;
                    if (func[r, c]) continue;
                    bool dark = false;
                    if (bitIndex < totalBits)
                    {
                        dark = ((codewords[bitIndex >> 3] >> (7 - (bitIndex & 7))) & 1) != 0;
                        bitIndex++;
                    }
                    m[r, c] = dark;
                }
            }
            upward = !upward;
        }
    }

    private static bool[,] ApplyMask(bool[,] src, bool[,] func, int size, int mask)
    {
        var dst = new bool[size, size];
        for (int r = 0; r < size; r++)
        {
            for (int c = 0; c < size; c++)
            {
                bool invert = !func[r, c] && MaskMatches(mask, r, c);
                dst[r, c] = src[r, c] ^ invert;
            }
        }
        return dst;
    }

    private static bool MaskMatches(int mask, int r, int c)
    {
        switch (mask)
        {
            case 0: return (r + c) % 2 == 0;
            case 1: return r % 2 == 0;
            case 2: return c % 3 == 0;
            case 3: return (r + c) % 3 == 0;
            case 4: return ((r / 2) + (c / 3)) % 2 == 0;
            case 5: return ((r * c) % 2) + ((r * c) % 3) == 0;
            case 6: return (((r * c) % 2) + ((r * c) % 3)) % 2 == 0;
            default: return (((r + c) % 2) + ((r * c) % 3)) % 2 == 0;
        }
    }

    private static void DrawFormatInfo(bool[,] m, int size, int mask)
    {
        // ECC Level L format indicator = 01 (1).
        int data = (0b01 << 3) | mask;
        int rem = data;
        for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
        int bits = ((data << 10) | rem) ^ 0x5412;

        // Copy 1: around top-left finder (bit 0 at (0,8) .. bit 14 at (8,0)? No: bit 14 is MSB at (8,0)!).
        // ISO/IEC 18004 Figure 25: bit 14 (MSB) -> (8,0) and (size-1,8); bit 0 (LSB) -> (0,8) and (8,size-1).
        for (int i = 0; i <= 5; i++) m[8, i] = ((bits >> (14 - i)) & 1) != 0;
        m[8, 7] = ((bits >> 8) & 1) != 0;
        m[8, 8] = ((bits >> 7) & 1) != 0;
        m[7, 8] = ((bits >> 6) & 1) != 0;
        for (int i = 9; i < 15; i++) m[14 - i, 8] = ((bits >> (14 - i)) & 1) != 0;

        // Copy 2: bottom-left vertical (bit 14 at (size-1, 8) .. bit 8 at (size-7, 8)) and top-right horizontal (bit 7 at (8, size-8) .. bit 0 at (8, size-1)).
        for (int i = 0; i < 7; i++) m[size - 1 - i, 8] = ((bits >> (14 - i)) & 1) != 0;
        for (int i = 0; i < 8; i++) m[8, size - 8 + i] = ((bits >> (7 - i)) & 1) != 0;
    }

    private static int ComputePenalty(bool[,] m, int size)
    {
        int penalty = 0;

        // Rule 1: 5+ consecutive same-color modules in rows and columns.
        for (int r = 0; r < size; r++)
        {
            int runRow = 1, runCol = 1;
            for (int c = 1; c < size; c++)
            {
                if (m[r, c] == m[r, c - 1]) runRow++;
                else { if (runRow >= 5) penalty += 3 + (runRow - 5); runRow = 1; }

                if (m[c, r] == m[c - 1, r]) runCol++;
                else { if (runCol >= 5) penalty += 3 + (runCol - 5); runCol = 1; }
            }
            if (runRow >= 5) penalty += 3 + (runRow - 5);
            if (runCol >= 5) penalty += 3 + (runCol - 5);
        }

        // Rule 2: 2x2 same-color blocks.
        for (int r = 0; r < size - 1; r++)
        {
            for (int c = 0; c < size - 1; c++)
            {
                bool v = m[r, c];
                if (v == m[r, c + 1] && v == m[r + 1, c] && v == m[r + 1, c + 1]) penalty += 3;
            }
        }

        // Rule 4: dark/light balance.
        int darkCount = 0;
        for (int r = 0; r < size; r++)
            for (int c = 0; c < size; c++)
                if (m[r, c]) darkCount++;
        int pct = (darkCount * 100) / (size * size);
        penalty += (Math.Abs(pct - 50) / 5) * 10;

        return penalty;
    }
}
#endif
