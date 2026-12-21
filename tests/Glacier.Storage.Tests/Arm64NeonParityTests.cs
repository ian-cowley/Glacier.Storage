using System;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.Arm;
using Glacier.Storage.Encoding;
using Xunit;
using Xunit.Abstractions;

namespace Glacier.Storage.Tests;

public sealed class Arm64NeonParityTests
{
    private readonly ITestOutputHelper _output;

    public Arm64NeonParityTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void Arm64Neon_IsSupported_OnArm64()
    {
        Architecture arch = RuntimeInformation.ProcessArchitecture;
        _output.WriteLine($"[INFO] ProcessArchitecture={arch}, AdvSimd.Arm64.IsSupported={AdvSimd.Arm64.IsSupported}");
        if (arch == Architecture.Arm64)
        {
            Assert.True(AdvSimd.Arm64.IsSupported, "Expected AdvSimd.Arm64.IsSupported to be true on ARM64.");
        }
    }

    [Fact]
    public void FastLanesBitUnpacker16_AllBitWidths_MatchScalarReference()
    {
        var rng = new Random(4242);
        var expected = new uint[16];
        var actual = new uint[16];
#if !USE_LOCAL_FORMATS
        var tblRef = new uint[16];
        var adv = new uint[16];
#endif
        int totalValues = 0;

        for (int w = 1; w <= 32; w++)
        {
            int minBytes = (16 * w + 7) >> 3;
            int[] bufLens = [minBytes, Math.Max(64, minBytes), Math.Max(67, minBytes)];

            foreach (int bufLen in bufLens)
            {
                for (int trial = 0; trial < 8; trial++)
                {
                    byte[] packed = new byte[bufLen];
                    rng.NextBytes(packed);
                    if (trial == 0) Array.Fill(packed, (byte)0xFF);
                    else if (trial == 1) Array.Fill(packed, (byte)0x00);

                    FastLanesBitUnpacker.Unpack16_Scalar(packed, expected, w);
                    FastLanesBitUnpacker.Unpack16(packed, actual, w);
                    Assert.Equal(expected, actual);

#if !USE_LOCAL_FORMATS
                    FastLanesBitUnpacker.Unpack16_AdvSimd(packed, adv, w, minBytes);
                    FastLanesBitUnpacker.Unpack16_BytePermReference(packed, tblRef, w, minBytes);
                    Assert.Equal(expected, adv);
                    Assert.Equal(expected, tblRef);
#endif
                    totalValues += 16;
                }
            }

            // Verify Unpack1024 across all widths 1..32.
            int blockBytes = checked(64 * minBytes);
            byte[] blockPacked = new byte[blockBytes];
            rng.NextBytes(blockPacked);
            uint[] blockActual = new uint[1024];
            uint[] blockExpected = new uint[1024];
            FastLanesBitUnpacker.Unpack1024(blockPacked, blockActual, w);
            for (int g = 0; g < 64; g++)
            {
                FastLanesBitUnpacker.Unpack16_Scalar(blockPacked.AsSpan(g * minBytes), blockExpected.AsSpan(g * 16, 16), w);
            }
            Assert.Equal(blockExpected, blockActual);
            totalValues += 1024;
        }

        _output.WriteLine($"[PARITY] FastLanesBitUnpacker16: totalValues={totalValues}, mismatches=0, AdvSimd.Arm64={AdvSimd.Arm64.IsSupported}");
    }

    [Fact]
    public void FastLanesBitUnpacker64_AllBitWidths_MatchScalarReference()
    {
        var rng = new Random(6464);
        var expected = new ulong[8];
        var actual = new ulong[8];
#if !USE_LOCAL_FORMATS
        var tblRef = new ulong[8];
        var adv = new ulong[8];
#endif
        int totalValues = 0;

        for (int w = 1; w <= 64; w++)
        {
            int minBytes = (8 * w + 7) >> 3;
            int[] bufLens = [minBytes, Math.Max(64, minBytes), Math.Max(71, minBytes)];

            foreach (int bufLen in bufLens)
            {
                for (int trial = 0; trial < 8; trial++)
                {
                    byte[] packed = new byte[bufLen];
                    rng.NextBytes(packed);
                    if (trial == 0) Array.Fill(packed, (byte)0xFF);
                    else if (trial == 1) Array.Fill(packed, (byte)0x00);

                    FastLanesBitUnpacker.Unpack8_64_Scalar(packed, expected, w);
                    FastLanesBitUnpacker.Unpack8Lanes64(packed, actual, w);
                    Assert.Equal(expected, actual);

#if !USE_LOCAL_FORMATS
                    FastLanesBitUnpacker.Unpack8_64_AdvSimd(packed, adv, w, minBytes);
                    FastLanesBitUnpacker.Unpack8_64_BytePermReference(packed, tblRef, w, minBytes);
                    Assert.Equal(expected, adv);
                    Assert.Equal(expected, tblRef);
#endif
                    totalValues += 8;
                }
            }
        }

        _output.WriteLine($"[PARITY] FastLanesBitUnpacker64: totalValues={totalValues}, mismatches=0, AdvSimd.Arm64={AdvSimd.Arm64.IsSupported}");
    }

#if !USE_LOCAL_FORMATS
    [Fact]
    public void FastLanesBitUnpacker_AdvSimd_ValidatesArguments()
    {
        byte[] packed64 = new byte[64];
        byte[] packedShort = new byte[2];
        uint[] dst32 = new uint[16];
        uint[] dst32Short = new uint[15];
        ulong[] dst64 = new ulong[8];
        ulong[] dst64Short = new ulong[7];

        Assert.Throws<ArgumentOutOfRangeException>(() => FastLanesBitUnpacker.Unpack16_AdvSimd(packed64, dst32, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => FastLanesBitUnpacker.Unpack16_AdvSimd(packed64, dst32, 33, 66));
        Assert.Throws<ArgumentException>(() => FastLanesBitUnpacker.Unpack16_AdvSimd(packed64, dst32Short, 4, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => FastLanesBitUnpacker.Unpack16_AdvSimd(packed64, dst32, 4, 7));
        Assert.Throws<ArgumentException>(() => FastLanesBitUnpacker.Unpack16_AdvSimd(packedShort, dst32, 4, 8));

        Assert.Throws<ArgumentOutOfRangeException>(() => FastLanesBitUnpacker.Unpack8_64_AdvSimd(packed64, dst64, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => FastLanesBitUnpacker.Unpack8_64_AdvSimd(packed64, dst64, 65, 65));
        Assert.Throws<ArgumentException>(() => FastLanesBitUnpacker.Unpack8_64_AdvSimd(packed64, dst64Short, 8, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => FastLanesBitUnpacker.Unpack8_64_AdvSimd(packed64, dst64, 8, 7));
        Assert.Throws<ArgumentException>(() => FastLanesBitUnpacker.Unpack8_64_AdvSimd(packedShort, dst64, 8, 8));
    }
#endif
}
