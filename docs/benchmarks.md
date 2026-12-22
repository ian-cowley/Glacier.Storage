# Glacier.Storage Benchmarks (`v1.3.0`)

All measurements below were collected on physical hardware in `Release` configuration.

## Test Hardware

### Workstation 1 — Windows 11 x64 (`AVX-512`)
- **CPU:** AMD Ryzen AI 9 HX 370 (12 cores / 24 logical threads, AVX-512)
- **Memory & OS:** 31 GB RAM, Windows 11 (`10.0.26300.0`)
- **Runtime:** `.NET 10.0.15` (`.NET SDK 11.0.100`, Release x64)

### Workstation 2 — Apple Silicon M6 (`AdvSimd.Arm64`)
- **SoC / CPU:** Apple M6 (12 cores: 2 Super + 4 Performance + 6 Efficiency)
- **Unified Memory & OS:** `32 GiB` UMA, `macOS 27.3.0` (`Arm64`)
- **Runtime:** `.NET 10.0.16` (Release `Arm64`, `AdvSimd=True`, `AdvSimd.Arm64=True`)

## Commands

```powershell
# Direct microbenchmark suite across all storage subsystems
dotnet run --project benchmarks/Glacier.Storage.Benchmarks/Glacier.Storage.Benchmarks.csproj -c Release -- --run-direct

# Full BenchmarkDotNet suite (optional)
dotnet run --project benchmarks/Glacier.Storage.Benchmarks/Glacier.Storage.Benchmarks.csproj -c Release -- --filter "*"
```

## Measured Subsystem Benchmarks (`--run-direct`)

| Subsystem / Operation | Workload | Measured Timing / Rate | Notes |
| :--- | :--- | ---: | :--- |
| `VectorizedBitUnpacker.Unpack` (4-bit) | 100,000,000 values (10 x 10M) | 16 ms / 6,008.6 M values/s | SIMD bit-unpacking |
| `SnappyCodec.Compress` | 5 x 10 MB | 21,820.7 MB/s | 21.33x ratio on repeating fixture |
| `SnappyCodec.Decompress` | 5 x 10 MB | 3,690.5 MB/s | SIMD decompression |
| `ArrowStreamWriter` / `ArrowStreamReader` | 500,000 rows | 4 ms write / 9 ms read | Zero-copy Arrow IPC |
| `BufferPool.PinPage` / Dispose | 1,000,000 pins | 155 ms / 6.43 M ops/s | Clock-Pro shared pins |
| `WalTransactionEngine` Group Commit | 50,000 transactions | 18 ms / 2,740.9 K tx/s | In-memory stream group commit |
| `.gdoc` SIMD Cosine Search (768-D) | 200 queries x 1,000 nodes | 72 ms / 2,767 queries/s | Contiguous memory-mapped index |
| `AlpCompressor` Float32 | 1,000,000 values (16 x 62,500) | 78.6 M vals/s compress / 197.4 M vals/s decompress | Lossless IEEE-754 block codec |
| `AlpCompressor` Float64 | 1,000,000 values (16 x 62,500) | 117.1 M vals/s compress / 183.7 M vals/s decompress | Lossless IEEE-754 block codec |

## Apple Silicon M6 ARM64 NEON (`FastLanesBitUnpacker`, `v1.3.0`)

Measured in `Release` (`5` warmup / `40` timed iterations, `.NET 10.0.16` `Arm64`, `macOS 27.3.0`) using 64-byte `AdvSimd` TBL lookup unpacking (`Unpack16_AdvSimd` and `Unpack8_64_AdvSimd`):

| Benchmark | Shape | Median (ms) | Mean (ms) | p95 (ms) | Output Throughput | vs Scalar | Scope |
| :--- | :--- | ---: | ---: | ---: | ---: | ---: | :--- |
| `fastlanes_unpack16_u32` | `1M elems (8-bit)` | `0.0160` | `0.0249` | `0.0184` | **261.33 GB/s (out)** | `2.86x` | L1-hot single `1 KiB` tile reused `1,024x` |
| `fastlanes_unpack8_u64` | `1M elems (12-bit)` | `0.0140` | `0.0213` | `0.0152` | **599.19 GB/s (out)** | `2.06x` | L1-hot single `1 KiB` tile reused `1,024x` |

> [!NOTE]
> **Scope caveat:** Both `FastLanesBitUnpacker` figures (**`261.33 GB/s`** `u32` 8-bit and **`599.19 GB/s`** `u64` 12-bit) repeat a single L1-hot `1 KiB` packed tile `1,024` times (`1,048,576` elements) rather than streaming from cold DRAM (`133.75 GB/s` M6 UMA ceiling).
