![Glacier.Storage Banner](assets/banner.jpg)

# Glacier.Storage

[![License: MIT](https://img.shields.io/badge/License-MIT-0891b2.svg)](LICENSE)
[![.NET 10+](https://img.shields.io/badge/.NET-10%2B-512bd4.svg)](https://dotnet.microsoft.com/)
[![Native AOT](https://img.shields.io/badge/Native%20AOT-Ready-brightgreen.svg)](https://learn.microsoft.com/dotnet/core/deploying/native-aot/)
[![Website](https://img.shields.io/badge/Website-glaciersoftware.dev-06b6d4.svg)](https://glaciersoftware.dev/)
[![Glacier Ecosystem](https://img.shields.io/badge/Glacier-Ecosystem-0891b2.svg)](https://github.com/ian-cowley/Glacier.Ecosystem)

`Glacier.Storage` (`v1.3.0`) is a pure C# embedded storage kernel for .NET 10+ with zero native C dependencies (`e_sqlite3.dll` is not required). If your application needs local transactional tables, crash-recoverable logging, or compact binary checkpoints without shipping SQLite or C++ libraries, `TableStore` handles batch writes and exports in-process.

Underneath `TableStore`, `BufferPool` pins 64-byte aligned unmanaged slabs (`4 KB`, `64 KB`, `2 MB`) governed by `ClockProPolicy` or `TwoQueuePolicy` and 32-bit `FrameLatch` locks. Mutations pass through a lock-split double-buffered `WalTransactionEngine` verified by hardware `Crc32c`, while `AlpCompressor` and `FastLanesBitUnpacker` pack lossless IEEE-754 float/double blocks with 64-bit zone maps.

![Glacier.Storage Architecture](assets/architecture.jpg)

## Quick Start

Install from NuGet:

```powershell
dotnet add package Glacier.Storage
```

Open a transactional `TableStore`, append an `ArrowRecordBatch`, commit to the WAL, and export to Parquet:

```csharp
using Glacier.Formats.Arrow;
using Glacier.Formats.Parquet;
using Glacier.Storage;

var schema = new ArrowSchema(new[]
{
    new ArrowField("id", ArrowType.Int32),
    new ArrowField("metric", ArrowType.Double)
});

using var store = new TableStore("./my_table", schema);
TxId tx = store.BeginTransaction();
store.AppendBatch(tx, recordBatch);
await store.CommitTransactionAsync(tx);

store.ExportToParquet("data.parquet", CompressionCodec.Snappy);
```

## Key Capabilities

| Subsystem | What It Handles | Core Mechanics |
| :--- | :--- | :--- |
| **`TableStore`** | Transactional append, WAL replay on open, and Arrow IPC / Parquet export | Coordinates `IBufferPool`, `IWalTransactionEngine`, and `ArrowSchema` |
| **`BufferPool` & `SlottedPage`** | Unmanaged page caching and variable-length tuple storage (`<= 65,535 B`) | 64B-aligned `NativeMemory.AlignedAlloc` (`4 KB`/`64 KB`/`2 MB`), `ClockProPolicy`/`2Q`, `FrameLatch` |
| **WAL & Recovery** | Lock-split group-commit durability and torn-tail crash recovery | `_flushLock` / `_appendLock` double buffering + hardware `Crc32c` |
| **ALP & Bit-Unpacking** | Lossless `float`/`double` block compression (`<= 65,535` values) | `ALP` / `ALP_RD` + `Constant` frames, `ALP1` 48B zone-map headers, AVX-512/AVX2/ARM64 NEON (`AdvSimd` TBL) unpack |

## Benchmarks

Measured on this workstation (`.NET 10.0.15` Release x64, `AMD Ryzen AI 9 HX 370`):

| Subsystem | Workload | Measured Result |
| :--- | :--- | ---: |
| `VectorizedBitUnpacker.Unpack` (4-bit) | 100,000,000 values | 16 ms (6,008.6 M values/s) |
| `SnappyCodec` Compress / Decompress | 5 x 10 MB | 21,820.7 MB/s / 3,690.5 MB/s |
| `ArrowStreamWriter` / `ArrowStreamReader` | 500,000 rows | 4 ms write / 9 ms read |
| `BufferPool.PinPage` / Dispose | 1,000,000 pins | 155 ms (6.43 M ops/s) |
| `WalTransactionEngine` Group Commit | 50,000 transactions | 18 ms (2,740.9 K tx/s) |
| `AlpCompressor` Float32 / Float64 | 1,000,000 values | 78.6 M / 117.1 M vals/s compress; 197.4 M / 183.7 M vals/s decompress |

Measured on Apple M6 (`macOS 27.3.0`, `.NET 10.0.16` Release `Arm64`, `AdvSimd` 64-byte TBL `FastLanesBitUnpacker`):

| Kernel | Workload | Apple M6 Result |
| :--- | :--- | ---: |
| `FastLanesBitUnpacker` `fastlanes_unpack16_u32` | `1M` elements (`8`-bit `u32`)* | **261.33 GB/s** out (`0.0160 ms` median, `2.86x` vs scalar) |
| `FastLanesBitUnpacker` `fastlanes_unpack8_u64` | `1M` elements (`12`-bit `u64`)* | **599.19 GB/s** out (`0.0140 ms` median, `2.06x` vs scalar) |

*\*Scope caveat: both Apple M6 `FastLanesBitUnpacker` figures repeat an L1-hot single `1 KiB` tile `1,024` times (`1M` elements) rather than streaming from cold DRAM.*

Reproduce with `dotnet run --project benchmarks/Glacier.Storage.Benchmarks/Glacier.Storage.Benchmarks.csproj -c Release -- --run-direct`, and see [Benchmarks](docs/benchmarks.md) for full details.

## Go Deeper

- [Tutorial 01: Getting Started](docs/tutorials/01_getting_started.md) — create a `TableStore`, pin pages, and compress float arrays with ALP
- [User Manual](docs/manual.md) — `TableStore`, `BufferPool`, `SlottedPage`, `WalTransactionEngine`, `WalRecovery`, `AlpCompressor`, and `FastLanesBitUnpacker`
- [Architecture](docs/architecture.md) — slab tiers, `ClockProPolicy` / `TwoQueuePolicy` state machines, lock-split WAL flush, and ALP layout
- [Benchmarks](docs/benchmarks.md) and [Changelog](CHANGELOG.md) — full `--run-direct` timings and release history (`v1.0.0`–`v1.3.0`)

## Part of the Glacier Ecosystem

`Glacier.Storage` provides the low-level unmanaged page cache, group-commit WAL, and ALP codecs used across the [Glacier Ecosystem](https://github.com/ian-cowley/Glacier.Ecosystem):

- [Glacier.Formats](https://github.com/ian-cowley/Glacier.Formats) — Parquet v1/v2, Arrow IPC, Snappy/Zstd/LZ4, and CRC-32C primitives (`2.1.0`)
- [Glacier.Chrono](https://github.com/ian-cowley/Glacier.Chrono) — lock-free time-series engine delegating ALP compression to `Glacier.Storage`
- [Glacier.Sql](https://github.com/ian-cowley/Glacier.Sql) — embedded transactional T-SQL engine over Polaris DataFrames
- [Glacier.DocTree](https://github.com/ian-cowley/Glacier.DocTree) — hierarchical Markdown parser and `.gdoc` binary store

## Credits & Support

Created by **Ian Cowley** — **[Glacier Software](https://glaciersoftware.dev/)** · MIT License ([LICENSE](LICENSE))  
Developed with Antigravity (Google DeepMind) and Claude.

- **Website & Docs:** [glaciersoftware.dev](https://glaciersoftware.dev/)
- **All Repositories:** [github.com/ian-cowley](https://github.com/ian-cowley)
- **GitHub Sponsors:** [github.com/sponsors/ian-cowley](https://github.com/sponsors/ian-cowley)
- **Buy Me a Coffee:** [buymeacoffee.com/glaciersoftware](https://buymeacoffee.com/glaciersoftware)
