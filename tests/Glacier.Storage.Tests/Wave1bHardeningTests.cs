namespace Glacier.Storage.Tests;

using System;
using System.Buffers.Binary;
using System.IO;
using System.Threading.Tasks;
using Glacier.Storage.BufferPool;
using Glacier.Storage.Encoding;
using Glacier.Storage.Wal;
using Xunit;

public sealed class Wave1bHardeningTests
{
    [Fact]
    public void BufferPool_DisposeWhilePinned_ThrowsWithoutFreeing_ThenSucceedsAfterUnpin()
    {
        var pool = new BufferPool(4, PageTier.Small);
        PageId pid = pool.AllocatePage();
        using (var pin = pool.PinPage(pid, LockMode.Exclusive))
        {
            pin.Data[0] = 0xAB;
            Assert.Throws<InvalidOperationException>(() => pool.Dispose());
            // Memory must still be readable/writable after failed Dispose
            Assert.Equal(0xAB, pin.Data[0]);
        }
        pool.Dispose();
    }

    [Fact]
    public void WalRecovery_ForgedHugePayloadLen_DoesNotOom()
    {
        // Build a 100 KB stream with a forged 1.5 GB Update record header
        byte[] data = new byte[100_000];
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0, 4), WalRecord.Magic);
        data[20] = (byte)WalRecordType.Update;
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(21, 4), 1_500_000_000);

        using var ms = new MemoryStream(data, writable: false);
        var result = WalRecovery.Recover(ms);
        Assert.Empty(result.CommittedRecords);
    }

    [Fact]
    public void WalRecovery_CommitThenAbort_DoesNotReplayAbortedRecords()
    {
        using var ms = new MemoryStream();
        var tx = new TxId(42);
        byte[] recBuf = new byte[WalRecord.GetSerializedSize(4)];

        WalRecord.Serialize(1, tx, WalRecordType.Begin, ReadOnlySpan<byte>.Empty, recBuf.AsSpan(0, WalRecord.GetSerializedSize(0)));
        ms.Write(recBuf.AsSpan(0, WalRecord.GetSerializedSize(0)));

        byte[] payload = [1, 2, 3, 4];
        WalRecord.Serialize(2, tx, WalRecordType.Update, payload, recBuf);
        ms.Write(recBuf);

        WalRecord.Serialize(3, tx, WalRecordType.Commit, ReadOnlySpan<byte>.Empty, recBuf.AsSpan(0, WalRecord.GetSerializedSize(0)));
        ms.Write(recBuf.AsSpan(0, WalRecord.GetSerializedSize(0)));

        WalRecord.Serialize(4, tx, WalRecordType.Abort, ReadOnlySpan<byte>.Empty, recBuf.AsSpan(0, WalRecord.GetSerializedSize(0)));
        ms.Write(recBuf.AsSpan(0, WalRecord.GetSerializedSize(0)));

        ms.Position = 0;
        var result = WalRecovery.Recover(ms);
        Assert.Contains(tx, result.AbortedTransactions);
        Assert.Empty(result.CommittedRecords);
    }

    [Fact]
    public void ColdArchiveBlockCodec_DecompressUtf8_EnforcesSizeCap()
    {
        byte[] compressed = ColdArchiveBlockCodec.CompressUtf8(new string('A', 2048));
        Assert.Throws<InvalidDataException>(() => ColdArchiveBlockCodec.DecompressUtf8(compressed, maxDecompressedBytes: 64));
        Assert.Equal(2048, ColdArchiveBlockCodec.DecompressUtf8(compressed, maxDecompressedBytes: 4096).Length);
    }

    [Fact]
    public async Task WalTransactionEngine_TimerFlushException_FaultsPendingCommit()
    {
        using var badStream = new ThrowingWriteStream();
        using var engine = new WalTransactionEngine(badStream, bufferCapacity: 4096, groupCommitIntervalMs: 10);
        var tx = engine.BeginTransaction();
        engine.LogRecord(tx, [1, 2, 3]);
        await Assert.ThrowsAsync<IOException>(async () => await engine.CommitAsync(tx));
    }

    private sealed class ThrowingWriteStream : Stream
    {
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => 0;
        public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override void Flush() => throw new IOException("simulated disk failure");
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new IOException("simulated disk failure");
    }
}
