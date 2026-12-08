using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;

namespace Casino
{
    public sealed class PartyAvatarBlob
    {
        public string AvatarHash;
        public string PngBase64Url;
    }

    internal static class PartyAvatar
    {
        internal const int MaxBytes = 12 * 1024;
        internal const int MaxDimension = 128;
        private const int HashBytes = 12;
        private const int MaxEncodedLength = 4 * (MaxBytes / 3);
        private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };

        internal static bool IsHash(string hash) => hash?.Length == HashBytes * 2 &&
            hash.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));

        internal static PartyAvatarBlob Create(byte[] png)
        {
            if (!IsPng(png))
                return null;
            return new PartyAvatarBlob { AvatarHash = Hash(png), PngBase64Url = Encode(png) };
        }

        internal static bool TryRead(PartyAvatarBlob blob, out byte[] png)
        {
            png = null;
            string payload = blob?.PngBase64Url;
            if (!IsHash(blob?.AvatarHash) || string.IsNullOrEmpty(payload) || payload.Length > MaxEncodedLength)
                return false;

            byte[] bytes;
            try { bytes = Convert.FromBase64String(payload.Replace('-', '+').Replace('_', '/')); }
            catch (FormatException) { return false; }
            if (!IsPng(bytes) || Hash(bytes) != blob.AvatarHash || Encode(bytes) != payload)
                return false;

            png = bytes;
            return true;
        }

        private static string Encode(byte[] png) => Convert.ToBase64String(png).Replace('+', '-').Replace('/', '_');

        private static string Hash(byte[] png)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(png), 0, HashBytes).Replace("-", "").ToLowerInvariant();
        }

        private static bool IsPng(byte[] png)
        {
            if (png == null || png.Length < 45 || png.Length > MaxBytes || !png.AsSpan(0, 8).SequenceEqual(Signature))
                return false;
            // Limited to static 8-bit RGB/RGBA PNGs with no metadata and bounded decoded dimensions.
            if (Read(png, 8) != 13 || Read(png, 12) != 0x49484452) // IHDR
                return false;
            uint width = Read(png, 16);
            uint height = Read(png, 20);
            int color = png[25];
            if (width == 0 || width > MaxDimension || height == 0 || height > MaxDimension ||
                png[24] != 8 || (color != 2 && color != 6) || png[26] != 0 || png[27] != 0 || png[28] != 0 ||
                !ValidCrc(png, 12, 13))
                return false;

            using var compressed = new MemoryStream();
            for (int offset = 33; offset <= png.Length - 12;)
            {
                uint size = Read(png, offset);
                if (size > png.Length - offset - 12 || !ValidCrc(png, offset + 4, (int)size))
                    return false;
                uint chunk = Read(png, offset + 4);
                if (chunk == 0x49454e44) // IEND
                    return size == 0 && offset + 12 == png.Length &&
                        ValidPixels(compressed.ToArray(), (int)width * (color == 6 ? 4 : 3) + 1, (int)height);
                if (chunk != 0x49444154) // IDAT
                    return false;
                compressed.Write(png, offset + 8, (int)size);
                offset += (int)size + 12;
            }
            return false;
        }

        private static bool ValidPixels(byte[] compressed, int stride, int height)
        {
            if (compressed.Length < 8 || (compressed[0] & 0x0f) != 8 || compressed[0] >> 4 > 7 ||
                (compressed[0] * 256 + compressed[1]) % 31 != 0 || (compressed[1] & 0x20) != 0)
                return false;

            // DeflateStream reads the deflate data inside PNG's zlib wrapper.
            using var data = new MemoryStream(compressed, 2, compressed.Length - 6, writable: false);
            using var deflate = new DeflateStream(data, CompressionMode.Decompress);
            var row = new byte[stride];
            uint a = 1;
            uint b = 0;
            try
            {
                for (int y = 0; y < height; y++)
                {
                    int read = 0;
                    while (read < stride)
                    {
                        int count = deflate.Read(row, read, stride - read);
                        if (count == 0)
                            return false;
                        read += count;
                    }
                    if (row[0] > 4)
                        return false;
                    foreach (byte value in row)
                    {
                        a = (a + value) % 65521;
                        b = (b + a) % 65521;
                    }
                }
                return deflate.ReadByte() == -1 && ((b << 16) | a) == Read(compressed, compressed.Length - 4);
            }
            catch (InvalidDataException) { return false; }
        }

        private static uint Read(byte[] bytes, int offset) => BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset));

        private static bool ValidCrc(byte[] bytes, int offset, int size)
        {
            uint crc = uint.MaxValue;
            int end = offset + 4 + size;
            for (int index = offset; index < end; index++)
            {
                crc ^= bytes[index];
                for (int bit = 0; bit < 8; bit++)
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xedb88320 : crc >> 1;
            }
            return ~crc == Read(bytes, end);
        }
    }
}
