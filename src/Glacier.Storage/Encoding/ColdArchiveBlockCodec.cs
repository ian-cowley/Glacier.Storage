namespace Glacier.Storage.Encoding;

using System;
using System.Text;
using Glacier.Codec.Compression.Entropy;

/// <summary>
/// Compression mode for <see cref="ColdArchiveBlockCodec"/>.
/// </summary>
public enum ColdArchiveMode : byte
{
    /// <summary>Order-0 unigram adaptive range coding (stack-allocated model, ultra-low memory).</summary>
    AdaptiveRangeOrder0 = 0,

    /// <summary>Order-1 bigram context-adaptive range coding (best ratio for cold text, JSON, and log blocks).</summary>
    AdaptiveRangeOrder1 = 1
}

/// <summary>
/// Opt-in, pure C#, Native AOT cold-tier archival block codec backed by <c>Glacier.Codec</c>'s
/// <see cref="AdaptiveRangeCodec"/> for cold string, JSON, and text blocks.
/// Leaves hot-path <c>BufferPool</c>, <c>SlottedPage</c>, <c>WalTransactionEngine</c>, and <c>AlpCompressor</c> untouched.
/// </summary>
public static class ColdArchiveBlockCodec
{
    /// <summary>Computes the worst-case compressed buffer length for <paramref name="sourceLength"/> bytes.</summary>
    public static int GetMaxCompressedSize(int sourceLength) =>
        AdaptiveRangeCodec.Default.GetMaxCompressedSize(sourceLength);

    /// <summary>Reads the original uncompressed length from a compressed cold-archive block header.</summary>
    public static int GetDecompressedLength(ReadOnlySpan<byte> compressedBlock) =>
        AdaptiveRangeCodec.GetDecompressedLength(compressedBlock);

    /// <summary>Compresses a cold byte block into <paramref name="destination"/> using adaptive range coding.</summary>
    /// <returns>Number of compressed bytes written.</returns>
    public static int CompressBlock(
        ReadOnlySpan<byte> source,
        Span<byte> destination,
        ColdArchiveMode mode = ColdArchiveMode.AdaptiveRangeOrder1)
    {
        AdaptiveRangeCodec codec = mode == ColdArchiveMode.AdaptiveRangeOrder0
            ? AdaptiveRangeCodec.Order0
            : AdaptiveRangeCodec.Default;
        return codec.CompressBlock(source, destination);
    }

    /// <summary>Decompresses a cold-archive block back into <paramref name="destination"/> bit-for-bit.</summary>
    /// <returns>Number of decompressed bytes written.</returns>
    public static int DecompressBlock(ReadOnlySpan<byte> compressedBlock, Span<byte> destination) =>
        AdaptiveRangeCodec.Default.DecompressBlock(compressedBlock, destination);

    /// <summary>Compresses a UTF-8 text or JSON payload into a newly allocated cold-archive byte array.</summary>
    public static byte[] CompressUtf8(
        ReadOnlySpan<char> text,
        ColdArchiveMode mode = ColdArchiveMode.AdaptiveRangeOrder1)
    {
        int utf8Len = Encoding.UTF8.GetByteCount(text);
        byte[] raw = utf8Len == 0 ? Array.Empty<byte>() : new byte[utf8Len];
        if (utf8Len > 0)
        {
            Encoding.UTF8.GetBytes(text, raw);
        }

        byte[] buffer = new byte[GetMaxCompressedSize(utf8Len)];
        int written = CompressBlock(raw, buffer, mode);
        return written == buffer.Length ? buffer : buffer.AsSpan(0, written).ToArray();
    }

    /// <summary>Default maximum decompressed UTF-8 length (64 MiB) for <see cref="DecompressUtf8(ReadOnlySpan{byte})"/>.</summary>
    public const int DefaultMaxDecompressedUtf8Bytes = 64 * 1024 * 1024;

    /// <summary>Decompresses a cold-archive block back into its exact UTF-8 string.</summary>
    public static string DecompressUtf8(ReadOnlySpan<byte> compressedBlock)
        => DecompressUtf8(compressedBlock, DefaultMaxDecompressedUtf8Bytes);

    /// <summary>Decompresses a cold-archive block back into its exact UTF-8 string with an explicit size cap.</summary>
    public static string DecompressUtf8(ReadOnlySpan<byte> compressedBlock, int maxDecompressedBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxDecompressedBytes);
        int len = GetDecompressedLength(compressedBlock);
        if (len < 0 || len > maxDecompressedBytes)
        {
            throw new System.IO.InvalidDataException($"Cold-archive UTF-8 payload length ({len}) exceeds limit ({maxDecompressedBytes}).");
        }
        if (len == 0)
        {
            return string.Empty;
        }

        byte[] raw = new byte[len];
        int written = DecompressBlock(compressedBlock, raw);
        return Encoding.UTF8.GetString(raw, 0, written);
    }
}
