#if !USE_LOCAL_FORMATS
namespace Glacier.Storage.Encoding;

using System;
using System.Runtime.Intrinsics;

public sealed partial class FastLanesBitUnpacker
{
    internal readonly struct BitWidthTable32
    {
        public readonly Vector512<uint> DwordIndices;
        public readonly Vector512<uint> ShiftAmounts;
        public readonly Vector512<uint> DwordIndicesNext;
        public readonly Vector512<uint> ShiftLeftAmounts;
        public readonly Vector512<uint> StraddleMask;
        public readonly Vector512<uint> ValueMask;
        internal readonly Vector128<byte> BytePerm0;
        internal readonly Vector128<byte> BytePerm1;
        internal readonly Vector128<byte> BytePerm2;
        internal readonly Vector128<byte> BytePerm3;
        internal readonly Vector128<byte> StraddleBytePerm0;
        internal readonly Vector128<byte> StraddleBytePerm1;
        internal readonly Vector128<byte> StraddleBytePerm2;
        internal readonly Vector128<byte> StraddleBytePerm3;
        internal readonly Vector128<int> NegShift0;
        internal readonly Vector128<int> NegShift1;
        internal readonly Vector128<int> NegShift2;
        internal readonly Vector128<int> NegShift3;
        internal readonly Vector128<int> StraddleShiftLeft0;
        internal readonly Vector128<int> StraddleShiftLeft1;
        internal readonly Vector128<int> StraddleShiftLeft2;
        internal readonly Vector128<int> StraddleShiftLeft3;
        internal readonly bool HasByteStraddles;
        public readonly bool HasStraddles;

        public BitWidthTable32(int bitWidth)
        {
            uint mask = bitWidth == 32 ? uint.MaxValue : ((1u << bitWidth) - 1u);
            Span<uint> dwords = stackalloc uint[16];
            Span<uint> shifts = stackalloc uint[16];
            Span<uint> dwordsNext = stackalloc uint[16];
            Span<uint> shiftsLeft = stackalloc uint[16];
            Span<uint> straddleMasks = stackalloc uint[16];
            bool hasStraddles = false;

            for (int i = 0; i < 16; i++)
            {
                int startBit = i * bitWidth;
                int dword = startBit / 32;
                int shift = startBit % 32;

                dwords[i] = (uint)dword;
                shifts[i] = (uint)shift;

                if (shift + bitWidth > 32)
                {
                    hasStraddles = true;
                    dwordsNext[i] = (uint)(dword + 1);
                    shiftsLeft[i] = (uint)(32 - shift);
                    int remainingBits = shift + bitWidth - 32;
                    straddleMasks[i] = ((1u << remainingBits) - 1u) << (32 - shift);
                }
                else
                {
                    dwordsNext[i] = 0;
                    shiftsLeft[i] = 0;
                    straddleMasks[i] = 0;
                }
            }

            DwordIndices = Vector512.Create(dwords);
            ShiftAmounts = Vector512.Create(shifts);
            DwordIndicesNext = Vector512.Create(dwordsNext);
            ShiftLeftAmounts = Vector512.Create(shiftsLeft);
            StraddleMask = Vector512.Create(straddleMasks);
            ValueMask = Vector512.Create(mask);
            HasStraddles = hasStraddles;

            Span<byte> bp = stackalloc byte[64];
            Span<byte> sp = stackalloc byte[64];
            Span<int> ns = stackalloc int[16];
            Span<int> sl = stackalloc int[16];
            bp.Fill(0xFF);
            sp.Fill(0xFF);
            bool hasByteStraddles = false;

            for (int i = 0; i < 16; i++)
            {
                int startBit = i * bitWidth;
                int byteStart = startBit >> 3;
                int bitInByte = startBit & 7;

                for (int b = 0; b < 4; b++)
                {
                    int srcIdx = byteStart + b;
                    bp[i * 4 + b] = srcIdx < 64 ? (byte)srcIdx : (byte)0xFF;
                }
                ns[i] = -bitInByte;

                if (bitInByte + bitWidth > 32)
                {
                    hasByteStraddles = true;
                    int fifth = byteStart + 4;
                    sp[i * 4] = fifth < 64 ? (byte)fifth : (byte)0xFF;
                    sl[i] = 32 - bitInByte;
                }
                else
                {
                    sl[i] = 0;
                }
            }

            HasByteStraddles = hasByteStraddles;
            BytePerm0 = Vector128.Create((ReadOnlySpan<byte>)bp.Slice(0, 16));
            BytePerm1 = Vector128.Create((ReadOnlySpan<byte>)bp.Slice(16, 16));
            BytePerm2 = Vector128.Create((ReadOnlySpan<byte>)bp.Slice(32, 16));
            BytePerm3 = Vector128.Create((ReadOnlySpan<byte>)bp.Slice(48, 16));
            StraddleBytePerm0 = Vector128.Create((ReadOnlySpan<byte>)sp.Slice(0, 16));
            StraddleBytePerm1 = Vector128.Create((ReadOnlySpan<byte>)sp.Slice(16, 16));
            StraddleBytePerm2 = Vector128.Create((ReadOnlySpan<byte>)sp.Slice(32, 16));
            StraddleBytePerm3 = Vector128.Create((ReadOnlySpan<byte>)sp.Slice(48, 16));
            NegShift0 = Vector128.Create((ReadOnlySpan<int>)ns.Slice(0, 4));
            NegShift1 = Vector128.Create((ReadOnlySpan<int>)ns.Slice(4, 4));
            NegShift2 = Vector128.Create((ReadOnlySpan<int>)ns.Slice(8, 4));
            NegShift3 = Vector128.Create((ReadOnlySpan<int>)ns.Slice(12, 4));
            StraddleShiftLeft0 = Vector128.Create((ReadOnlySpan<int>)sl.Slice(0, 4));
            StraddleShiftLeft1 = Vector128.Create((ReadOnlySpan<int>)sl.Slice(4, 4));
            StraddleShiftLeft2 = Vector128.Create((ReadOnlySpan<int>)sl.Slice(8, 4));
            StraddleShiftLeft3 = Vector128.Create((ReadOnlySpan<int>)sl.Slice(12, 4));
        }
    }

    internal readonly struct BitWidthTable64
    {
        public readonly Vector512<ulong> QwordIndices;
        public readonly Vector512<ulong> ShiftAmounts;
        public readonly Vector512<ulong> QwordIndicesNext;
        public readonly Vector512<ulong> ShiftLeftAmounts;
        public readonly Vector512<ulong> StraddleMask;
        public readonly Vector512<ulong> ValueMask;
        internal readonly Vector128<byte> BytePerm0;
        internal readonly Vector128<byte> BytePerm1;
        internal readonly Vector128<byte> BytePerm2;
        internal readonly Vector128<byte> BytePerm3;
        internal readonly Vector128<byte> StraddleBytePerm0;
        internal readonly Vector128<byte> StraddleBytePerm1;
        internal readonly Vector128<byte> StraddleBytePerm2;
        internal readonly Vector128<byte> StraddleBytePerm3;
        internal readonly Vector128<long> NegShift0;
        internal readonly Vector128<long> NegShift1;
        internal readonly Vector128<long> NegShift2;
        internal readonly Vector128<long> NegShift3;
        internal readonly Vector128<long> StraddleShiftLeft0;
        internal readonly Vector128<long> StraddleShiftLeft1;
        internal readonly Vector128<long> StraddleShiftLeft2;
        internal readonly Vector128<long> StraddleShiftLeft3;
        internal readonly bool HasByteStraddles;
        public readonly bool HasStraddles;

        public BitWidthTable64(int bitWidth)
        {
            ulong mask = bitWidth == 64 ? ulong.MaxValue : ((1UL << bitWidth) - 1UL);
            Span<ulong> qwords = stackalloc ulong[8];
            Span<ulong> shifts = stackalloc ulong[8];
            Span<ulong> qwordsNext = stackalloc ulong[8];
            Span<ulong> shiftsLeft = stackalloc ulong[8];
            Span<ulong> straddleMasks = stackalloc ulong[8];
            bool hasStraddles = false;

            for (int i = 0; i < 8; i++)
            {
                int startBit = i * bitWidth;
                int qword = startBit / 64;
                int shift = startBit % 64;

                qwords[i] = (ulong)qword;
                shifts[i] = (ulong)shift;

                if (shift + bitWidth > 64)
                {
                    hasStraddles = true;
                    qwordsNext[i] = (ulong)(qword + 1);
                    shiftsLeft[i] = (ulong)(64 - shift);
                    int remainingBits = shift + bitWidth - 64;
                    straddleMasks[i] = ((1UL << remainingBits) - 1UL) << (64 - shift);
                }
                else
                {
                    qwordsNext[i] = 0;
                    shiftsLeft[i] = 0;
                    straddleMasks[i] = 0;
                }
            }

            QwordIndices = Vector512.Create(qwords);
            ShiftAmounts = Vector512.Create(shifts);
            QwordIndicesNext = Vector512.Create(qwordsNext);
            ShiftLeftAmounts = Vector512.Create(shiftsLeft);
            StraddleMask = Vector512.Create(straddleMasks);
            ValueMask = Vector512.Create(mask);
            HasStraddles = hasStraddles;

            Span<byte> bp = stackalloc byte[64];
            Span<byte> sp = stackalloc byte[64];
            Span<long> ns = stackalloc long[8];
            Span<long> sl = stackalloc long[8];
            bp.Fill(0xFF);
            sp.Fill(0xFF);
            bool hasByteStraddles = false;

            for (int i = 0; i < 8; i++)
            {
                int startBit = i * bitWidth;
                int byteStart = startBit >> 3;
                int bitInByte = startBit & 7;

                for (int b = 0; b < 8; b++)
                {
                    int srcIdx = byteStart + b;
                    bp[i * 8 + b] = srcIdx < 64 ? (byte)srcIdx : (byte)0xFF;
                }
                ns[i] = -bitInByte;

                if (bitInByte + bitWidth > 64)
                {
                    hasByteStraddles = true;
                    int ninth = byteStart + 8;
                    sp[i * 8] = ninth < 64 ? (byte)ninth : (byte)0xFF;
                    sl[i] = 64 - bitInByte;
                }
                else
                {
                    sl[i] = 0;
                }
            }

            HasByteStraddles = hasByteStraddles;
            BytePerm0 = Vector128.Create((ReadOnlySpan<byte>)bp.Slice(0, 16));
            BytePerm1 = Vector128.Create((ReadOnlySpan<byte>)bp.Slice(16, 16));
            BytePerm2 = Vector128.Create((ReadOnlySpan<byte>)bp.Slice(32, 16));
            BytePerm3 = Vector128.Create((ReadOnlySpan<byte>)bp.Slice(48, 16));
            StraddleBytePerm0 = Vector128.Create((ReadOnlySpan<byte>)sp.Slice(0, 16));
            StraddleBytePerm1 = Vector128.Create((ReadOnlySpan<byte>)sp.Slice(16, 16));
            StraddleBytePerm2 = Vector128.Create((ReadOnlySpan<byte>)sp.Slice(32, 16));
            StraddleBytePerm3 = Vector128.Create((ReadOnlySpan<byte>)sp.Slice(48, 16));
            NegShift0 = Vector128.Create((ReadOnlySpan<long>)ns.Slice(0, 2));
            NegShift1 = Vector128.Create((ReadOnlySpan<long>)ns.Slice(2, 2));
            NegShift2 = Vector128.Create((ReadOnlySpan<long>)ns.Slice(4, 2));
            NegShift3 = Vector128.Create((ReadOnlySpan<long>)ns.Slice(6, 2));
            StraddleShiftLeft0 = Vector128.Create((ReadOnlySpan<long>)sl.Slice(0, 2));
            StraddleShiftLeft1 = Vector128.Create((ReadOnlySpan<long>)sl.Slice(2, 2));
            StraddleShiftLeft2 = Vector128.Create((ReadOnlySpan<long>)sl.Slice(4, 2));
            StraddleShiftLeft3 = Vector128.Create((ReadOnlySpan<long>)sl.Slice(6, 2));
        }
    }

    private static readonly BitWidthTable32[] s_bitWidthTables32 = new BitWidthTable32[33];
    private static readonly BitWidthTable64[] s_bitWidthTables64 = new BitWidthTable64[65];

    static FastLanesBitUnpacker()
    {
        for (int w = 1; w <= 32; w++)
        {
            s_bitWidthTables32[w] = new BitWidthTable32(w);
        }

        for (int w = 1; w <= 64; w++)
        {
            s_bitWidthTables64[w] = new BitWidthTable64(w);
        }
    }
}
#endif
