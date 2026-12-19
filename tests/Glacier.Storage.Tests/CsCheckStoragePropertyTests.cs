namespace Glacier.Storage.Tests;

using System;
using System.Collections.Generic;
using CsCheck;
using Glacier.Storage.BufferPool;
using Glacier.Storage.Encoding;
using Glacier.Storage.Wal;
using Xunit;

/// <summary>
/// Deterministic CsCheck property-based SIMD == scalar equivalence and storage/codec round-trip
/// shrinking suite for FastLanes, AlpCompressor, ColdArchiveBlockCodec, SlottedPage, and WalRecord (Phase 2).
/// </summary>
public sealed class CsCheckStoragePropertyTests
{
    private static readonly int[] PrimeLengths =
        [0, 1, 2, 3, 7, 15, 16, 17, 31, 32, 33, 63, 64, 65, 127, 257, 1021, 1024, 1025];

    private static readonly Gen<double> PathologicalDoubleGen = Gen.Frequency(
        (6, Gen.Double[-1e6, 1e6]),
        (2, Gen.Select(Gen.Int[-100_000, 100_000], Gen.Int[0, 6]).Select((m, e) => m * Math.Pow(10.0, -e))),
        (2, Gen.OneOf(
            0.0,
            -0.0,
            double.Epsilon,
            -double.Epsilon,
            double.PositiveInfinity,
            double.NegativeInfinity,
            double.NaN,
            BitConverter.UInt64BitsToDouble(0x7FF8_0000_0000_1234UL),
            BitConverter.UInt64BitsToDouble(0xFFF8_0000_0000_5678UL)
        ))
    );

    private static readonly Gen<float> PathologicalFloatGen = Gen.Frequency(
        (6, Gen.Float[-1e4f, 1e4f]),
        (2, Gen.Select(Gen.Int[-10_000, 10_000], Gen.Int[0, 4]).Select((m, e) => (float)(m * Math.Pow(10.0, -e)))),
        (2, Gen.OneOf(
            0.0f,
            -0.0f,
            float.Epsilon,
            -float.Epsilon,
            float.PositiveInfinity,
            float.NegativeInfinity,
            float.NaN,
            BitConverter.UInt32BitsToSingle(0x7FC0_1234u),
            BitConverter.UInt32BitsToSingle(0xFFC0_5678u)
        ))
    );

    private static uint ExtractBitsScalar32(ReadOnlySpan<byte> packed, int bitOffset, int bitWidth)
    {
        uint val = 0;
        for (int b = 0; b < bitWidth; b++)
        {
            int pos = bitOffset + b;
            val |= (uint)((packed[pos >> 3] >> (pos & 7)) & 1) << b;
        }
        return val;
    }

    private static ulong ExtractBitsScalar64(ReadOnlySpan<byte> packed, int bitOffset, int bitWidth)
    {
        ulong val = 0;
        for (int b = 0; b < bitWidth; b++)
        {
            int pos = bitOffset + b;
            val |= (ulong)((packed[pos >> 3] >> (pos & 7)) & 1) << b;
        }
        return val;
    }

    [Fact]
    public void StorageFastLanes_Unpack16_And_Unpack8Lanes64_SimdMatchesScalarOracle()
    {
        Gen.Select(Gen.Int[1, 32], Gen.Byte.Array[72]).Sample((bitWidth, packed) =>
        {
            int requiredBytes = (16 * bitWidth + 7) >> 3;
            Span<uint> scalar = stackalloc uint[16];
            Span<uint> dispatched = stackalloc uint[16];
            Span<uint> avx2 = stackalloc uint[16];
            Span<uint> avx512 = stackalloc uint[16];
            Span<uint> shortSimd = stackalloc uint[16];

            FastLanesBitUnpacker.Unpack16_Scalar(packed, scalar, bitWidth);
            FastLanesBitUnpacker.Unpack16(packed, dispatched, bitWidth);
            FastLanesBitUnpacker.Unpack16_Vector256(packed, avx2, bitWidth, requiredBytes);
            FastLanesBitUnpacker.Unpack16_Vector512(packed, avx512, bitWidth, requiredBytes);
            FastLanesBitUnpacker.Unpack16(packed.AsSpan(0, requiredBytes), shortSimd, bitWidth);

            for (int i = 0; i < 16; i++)
            {
                uint oracle = ExtractBitsScalar32(packed, i * bitWidth, bitWidth);
                Assert.Equal(oracle, scalar[i]);
                Assert.Equal(oracle, dispatched[i]);
                Assert.Equal(oracle, avx2[i]);
                Assert.Equal(oracle, avx512[i]);
                Assert.Equal(oracle, shortSimd[i]);
            }
        }, seed: "000000000041", iter: 200);

        Gen.Select(Gen.Int[1, 64], Gen.Byte.Array[72]).Sample((bitWidth, packed) =>
        {
            int requiredBytes = (8 * bitWidth + 7) >> 3;
            Span<ulong> scalar = stackalloc ulong[8];
            Span<ulong> dispatched = stackalloc ulong[8];
            Span<ulong> avx512 = stackalloc ulong[8];
            Span<ulong> shortSimd = stackalloc ulong[8];

            FastLanesBitUnpacker.Unpack8_64_Scalar(packed, scalar, bitWidth);
            FastLanesBitUnpacker.Unpack8Lanes64(packed, dispatched, bitWidth);
            FastLanesBitUnpacker.Unpack8_64_Vector512(packed, avx512, bitWidth, requiredBytes);
            FastLanesBitUnpacker.Unpack8Lanes64(packed.AsSpan(0, requiredBytes), shortSimd, bitWidth);

            for (int i = 0; i < 8; i++)
            {
                ulong oracle = ExtractBitsScalar64(packed, i * bitWidth, bitWidth);
                Assert.Equal(oracle, scalar[i]);
                Assert.Equal(oracle, dispatched[i]);
                Assert.Equal(oracle, avx512[i]);
                Assert.Equal(oracle, shortSimd[i]);
            }
        }, seed: "000000000048", iter: 200);
    }

    [Fact]
    public void AlpCompressor_DoubleAndFloat_BitExactRoundTrip()
    {
        Gen.OneOf(PrimeLengths).SelectMany(len => PathologicalDoubleGen.Array[len]).Sample(values =>
        {
            byte[] buf = new byte[AlpCompressor.GetMaxCompressedLength(values.Length, sizeof(double))];
            int written = AlpCompressor.CompressDouble(values, buf);
            double[] dst = new double[values.Length];
            int decoded = AlpCompressor.DecompressDouble(buf.AsSpan(0, written), dst);

            Assert.Equal(values.Length, decoded);
            for (int i = 0; i < values.Length; i++)
            {
                Assert.Equal(
                    BitConverter.DoubleToUInt64Bits(values[i]),
                    BitConverter.DoubleToUInt64Bits(dst[i]));
            }
        }, seed: "000000000042", iter: 150);

        Gen.OneOf(PrimeLengths).SelectMany(len => PathologicalFloatGen.Array[len]).Sample(values =>
        {
            byte[] buf = new byte[AlpCompressor.GetMaxCompressedLength(values.Length, sizeof(float))];
            int written = AlpCompressor.CompressFloat(values, buf);
            float[] dst = new float[values.Length];
            int decoded = AlpCompressor.DecompressFloat(buf.AsSpan(0, written), dst);

            Assert.Equal(values.Length, decoded);
            for (int i = 0; i < values.Length; i++)
            {
                Assert.Equal(
                    BitConverter.SingleToUInt32Bits(values[i]),
                    BitConverter.SingleToUInt32Bits(dst[i]));
            }
        }, seed: "000000000043", iter: 150);
    }

    [Fact]
    public void ColdArchiveBlockCodec_Order0AndOrder1_And_Utf8_BitExactRoundTrip()
    {
        Gen.OneOf([0, 1, 2, 3, 7, 15, 16, 17, 31, 33, 63, 65, 127, 257, 1021])
            .SelectMany(len => Gen.Byte.Array[len])
            .Sample(data =>
            {
                byte[] comp0 = new byte[ColdArchiveBlockCodec.GetMaxCompressedSize(data.Length)];
                int len0 = ColdArchiveBlockCodec.CompressBlock(data, comp0, ColdArchiveMode.AdaptiveRangeOrder0);
                Assert.Equal(data.Length, ColdArchiveBlockCodec.GetDecompressedLength(comp0.AsSpan(0, len0)));
                byte[] dec0 = new byte[data.Length];
                Assert.Equal(data.Length, ColdArchiveBlockCodec.DecompressBlock(comp0.AsSpan(0, len0), dec0));
                Assert.Equal(data, dec0);

                byte[] comp1 = new byte[ColdArchiveBlockCodec.GetMaxCompressedSize(data.Length)];
                int len1 = ColdArchiveBlockCodec.CompressBlock(data, comp1, ColdArchiveMode.AdaptiveRangeOrder1);
                Assert.Equal(data.Length, ColdArchiveBlockCodec.GetDecompressedLength(comp1.AsSpan(0, len1)));
                byte[] dec1 = new byte[data.Length];
                Assert.Equal(data.Length, ColdArchiveBlockCodec.DecompressBlock(comp1.AsSpan(0, len1), dec1));
                Assert.Equal(data, dec1);
            }, seed: "000000000044", iter: 100);

        Gen.OneOf("", "a", "Hello Glacier Storage", "東京タワー_展望台_チケット", "😀_utf8_cold_tier_payload")
            .Array[0, 12]
            .Sample(parts =>
            {
                string text = string.Concat(parts);
                byte[] c0 = ColdArchiveBlockCodec.CompressUtf8(text, ColdArchiveMode.AdaptiveRangeOrder0);
                byte[] c1 = ColdArchiveBlockCodec.CompressUtf8(text, ColdArchiveMode.AdaptiveRangeOrder1);
                Assert.Equal(text, ColdArchiveBlockCodec.DecompressUtf8(c0));
                Assert.Equal(text, ColdArchiveBlockCodec.DecompressUtf8(c1));
            }, seed: "000000000045", iter: 80);
    }

    [Fact]
    public void SlottedPage_And_WalRecord_RoundTripAndCrcCorruptionDetection()
    {
        var recGen = Gen.Byte.Array[0, 180].Array[0, 64];
        recGen.Sample(records =>
        {
            byte[] page = new byte[4096];
            SlottedPage.Initialize(page, new PageId(7, 42));
            var inserted = new List<(ushort Slot, byte[] Data)>();

            foreach (byte[] rec in records)
            {
                if (SlottedPage.TryInsertRecord(page, rec, out ushort slot))
                {
                    inserted.Add((slot, rec));
                }
                else
                {
                    break;
                }
            }

            Assert.Equal(inserted.Count, SlottedPage.GetSlotCount(page));
            foreach (var (slot, expected) in inserted)
            {
                Assert.True(SlottedPage.TryGetRecord(page, slot, out ReadOnlySpan<byte> actual));
                Assert.True(expected.AsSpan().SequenceEqual(actual));
            }
        }, seed: "000000000046", iter: 150);

        var walGen = Gen.Select(
            Gen.ULong,
            Gen.ULong,
            Gen.OneOf(WalRecordType.Begin, WalRecordType.Update, WalRecordType.Commit, WalRecordType.Abort, WalRecordType.Checkpoint),
            Gen.OneOf([0, 1, 2, 3, 7, 15, 16, 17, 31, 63, 127, 257]).SelectMany(len => Gen.Byte.Array[len]),
            Gen.Int[0, 10000]);

        walGen.Sample((lsn, txVal, recType, payload, flipIdx) =>
        {
            int size = WalRecord.GetSerializedSize(payload.Length);
            byte[] buf = new byte[size];
            int written = WalRecord.Serialize(lsn, new TxId(txVal), recType, payload, buf);
            Assert.Equal(size, written);

            Assert.True(WalRecord.TryDeserialize(buf, out WalRecord parsed, out int consumed));
            Assert.Equal(size, consumed);
            Assert.Equal(lsn, parsed.Lsn);
            Assert.Equal(txVal, parsed.TxId.Value);
            Assert.Equal(recType, parsed.Type);
            Assert.Equal(payload, parsed.Payload.ToArray());

            // Any 1-bit flip anywhere in header/payload/CRC must fail CRC32C verification.
            byte[] corrupted = (byte[])buf.Clone();
            corrupted[flipIdx % corrupted.Length] ^= (byte)(1 << (flipIdx & 7));
            Assert.False(WalRecord.TryDeserialize(corrupted, out _, out _));
        }, seed: "000000000047", iter: 200);
    }
}
