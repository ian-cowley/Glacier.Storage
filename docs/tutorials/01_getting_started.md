# Tutorial 01: Getting Started with Glacier.Storage

This tutorial walks through creating a WAL-backed `TableStore`, pinning unmanaged `BufferPool` pages with `SlottedPage`, and compressing floating-point columns with `AlpCompressor`.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)

## Step 1: Create a Project and Add References

```bash
dotnet new console -n StorageQuickstart
cd StorageQuickstart
dotnet add package Glacier.Storage
```

If working inside a local workspace clone:

```bash
dotnet add reference ../Glacier.Storage/src/Glacier.Storage/Glacier.Storage.csproj
```

## Step 2: Pin a Page and Write a Slotted Record

`BufferPool` allocates 64-byte aligned native slabs outside the GC heap, and `PagePin` releases `FrameLatch` deterministically on disposal:

```csharp
using Glacier.Storage;
using Glacier.Storage.BufferPool;

using var pool = new BufferPool(
    poolSize: 64,
    tier: PageTier.Small,
    policy: new ClockProPolicy(64));

PageId pageId = pool.AllocatePage();

using (PagePin pin = pool.PinPage(pageId, LockMode.Exclusive))
{
    SlottedPage.Initialize(pin.Data, pageId);
    SlottedPage.TryInsertRecord(pin.Data, "MetricBlock-01"u8, out ushort slot);
    pin.MarkDirty();
    Console.WriteLine($"Inserted slot {slot} on page {pageId.Value}");
}
```

## Step 3: Commit a Batch to `TableStore` and Compress with `AlpCompressor`

Append an `ArrowRecordBatch` under a WAL transaction, export it to Parquet, and compress a `float[]` block losslessly with ALP:

```csharp
using System.Runtime.InteropServices;
using Glacier.Formats.Arrow;
using Glacier.Formats.Parquet;
using Glacier.Storage.Encoding;

var idField = new ArrowField("id", ArrowType.Int32, isNullable: false);
var schema = new ArrowSchema([idField]);
int[] ids = [1, 2, 3, 4];
var col = new ArrowColumn(idField, ids.Length, 0, ReadOnlyMemory<byte>.Empty, ReadOnlyMemory<byte>.Empty,
    MemoryMarshal.AsBytes(ids.AsSpan()).ToArray());
var batch = new ArrowRecordBatch(schema, ids.Length, [col]);

using var store = new TableStore("./my_table", schema);
TxId tx = store.BeginTransaction();
store.AppendBatch(tx, batch);
await store.CommitTransactionAsync(tx);
store.ExportToParquet("table.parquet", CompressionCodec.Snappy);

float[] temps = [21.5f, 21.75f, 22.0f, 22.25f];
byte[] packed = new byte[AlpCompressor.GetMaxCompressedLength(temps.Length, sizeof(float))];
int bytesWritten = AlpCompressor.CompressFloat(temps, packed);
Console.WriteLine($"Committed WAL batch and compressed {temps.Length} floats into {bytesWritten} bytes.");
```

## Next Steps

- Read the [User Manual](../manual.md) for `WalTransactionEngine`, `WalRecovery`, and `TwoQueuePolicy`.
- Review [Architecture](../architecture.md) for the lock-split double-buffer WAL protocol and `ALP1` header layout.
- Run `dotnet run --project benchmarks/Glacier.Storage.Benchmarks/Glacier.Storage.Benchmarks.csproj -c Release -- --run-direct` to measure your hardware.
