using System.Buffers.Binary;
using TanaHub.Application.Services;

namespace TanaHub.Infrastructure.Reading;

// Reject non-raster payloads and oversized decodes before giving bytes to the
// WebView. The platform image decoder handles the actual compressed content.
internal static class PageImage
{
    internal static void Validate(ReadOnlySpan<byte> data)
    {
        var (width, height) = Dimensions(data);
        if (width <= 0 || height <= 0)
            throw new ReadingException("This page is not a supported PNG, JPEG or WebP image.");
        if (width > 32768 || height > 32768 || (long)width * height > 40_000_000)
            throw new ReadingException("This page is too large to display safely.");
    }

    private static (int Width, int Height) Dimensions(ReadOnlySpan<byte> data)
    {
        if (data.Length < 30) return default;
        if (data[0] == 137 && data[1..16].SequenceEqual("PNG\r\n\u001a\n\0\0\0\rIHDR"u8))
            return (BinaryPrimitives.ReadInt32BigEndian(data[16..]), BinaryPrimitives.ReadInt32BigEndian(data[20..]));

        if (data.StartsWith("RIFF"u8) && data[8..].StartsWith("WEBP"u8))
        {
            if (data[12..].StartsWith("VP8X"u8) && (data[20] & 2) == 0)
                return (1 + Little24(data[24..]), 1 + Little24(data[27..]));
            if (data[12..].StartsWith("VP8L"u8) && data[20] == 0x2f)
            {
                var size = BinaryPrimitives.ReadUInt32LittleEndian(data[21..]);
                return ((int)(size & 16383) + 1, (int)((size >> 14) & 16383) + 1);
            }
            if (data[12..].StartsWith("VP8 "u8))
                return (BinaryPrimitives.ReadUInt16LittleEndian(data[26..]) & 16383,
                    BinaryPrimitives.ReadUInt16LittleEndian(data[28..]) & 16383);
            return default;
        }

        if (data[0] != 0xff || data[1] != 0xd8) return default;
        var index = 2;
        while (index < data.Length && data[index] == 0xff)
        {
            while (index < data.Length && data[index] == 0xff) index++;
            if (index + 3 > data.Length) break;
            var marker = data[index++];
            if (marker is 0xda or 0xd9) break;
            var length = BinaryPrimitives.ReadUInt16BigEndian(data[index..]);
            if (length < 2 || index + length > data.Length) break;
            if (length >= 8 && marker is 0xc0 or 0xc1 or 0xc2)
                return (BinaryPrimitives.ReadUInt16BigEndian(data[(index + 5)..]),
                    BinaryPrimitives.ReadUInt16BigEndian(data[(index + 3)..]));
            index += length;
        }
        return default;
    }

    private static int Little24(ReadOnlySpan<byte> data) => data[0] | data[1] << 8 | data[2] << 16;
}
