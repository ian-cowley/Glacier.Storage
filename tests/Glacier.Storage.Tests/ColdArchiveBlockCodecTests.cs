namespace Glacier.Storage.Tests;

using System;
using System.IO;
using System.Text;
using Glacier.Storage.Encoding;
using Xunit;

public sealed class ColdArchiveBlockCodecTests
{
    [Theory]
    [InlineData(ColdArchiveMode.AdaptiveRangeOrder0)]
    [InlineData(ColdArchiveMode.AdaptiveRangeOrder1)]
    public void ColdArchiveBlockCodec_AllPayloadShapes_BitExactRoundTrip(ColdArchiveMode mode)
    {
        var rng = new Random(2026);
        byte[] random = new byte[8192];
        rng.NextBytes(random);

        byte[] repetitive = new byte[8192];
        Array.Fill(repetitive, (byte)'Z');

        byte[] json = BuildColdJsonBlock(32_768);

        byte[][] payloads =
        [
            [],
            [0x7F],
            Encoding.UTF8.GetBytes("cold-archive-row-1"),
            repetitive,
            random,
            json
        ];

        foreach (byte[] input in payloads)
        {
            byte[] compressed = new byte[ColdArchiveBlockCodec.GetMaxCompressedSize(input.Length)];
            int compLen = ColdArchiveBlockCodec.CompressBlock(input, compressed, mode);
            Assert.Equal(input.Length, ColdArchiveBlockCodec.GetDecompressedLength(compressed.AsSpan(0, compLen)));

            byte[] restored = new byte[input.Length];
            int decLen = ColdArchiveBlockCodec.DecompressBlock(compressed.AsSpan(0, compLen), restored);
            Assert.Equal(input.Length, decLen);
            Assert.Equal(input, restored);
        }
    }

    [Fact]
    public void ColdArchiveBlockCodec_Order1AchievesStrongCompressionOnColdJsonBlocks()
    {
        string jsonText = Encoding.UTF8.GetString(BuildColdJsonBlock(32_768));

        byte[] compO0 = ColdArchiveBlockCodec.CompressUtf8(jsonText, ColdArchiveMode.AdaptiveRangeOrder0);
        byte[] compO1 = ColdArchiveBlockCodec.CompressUtf8(jsonText, ColdArchiveMode.AdaptiveRangeOrder1);

        Assert.Equal(jsonText, ColdArchiveBlockCodec.DecompressUtf8(compO0));
        Assert.Equal(jsonText, ColdArchiveBlockCodec.DecompressUtf8(compO1));

        double ratioO1 = (double)Encoding.UTF8.GetByteCount(jsonText) / compO1.Length;
        Assert.True(ratioO1 >= 3.0, $"Expected Order-1 cold JSON compression ratio >= 3.0x, got {ratioO1:F2}x.");
        Assert.True(compO1.Length < compO0.Length * 0.60, "Order-1 should significantly beat Order-0 on structured JSON.");
    }

    [Fact]
    public void ColdArchiveBlockCodec_InvalidHeader_ThrowsInvalidDataException()
    {
        Assert.Throws<InvalidDataException>(() => ColdArchiveBlockCodec.DecompressUtf8([0x00, 0x01, 0x02, 0x03, 0x04]));
    }

    private static byte[] BuildColdJsonBlock(int targetBytes)
    {
        var sb = new StringBuilder(targetBytes + 256);
        int row = 0;
        while (sb.Length < targetBytes)
        {
            sb.Append("{\"table\":\"orders_archive\",\"partition\":\"2026-12\",\"row_id\":");
            sb.Append(row++);
            sb.Append(",\"status\":\"SETTLED\",\"venue\":\"CLOB\",\"maker_fee_bps\":0,\"notes\":\"cold_tier_immutable\"}\n");
        }
        return Encoding.UTF8.GetBytes(sb.ToString());
    }
}
