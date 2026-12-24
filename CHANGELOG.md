# Changelog

All notable changes to `Glacier.Storage` are documented here.

## v1.3.0 (2026-12-21)

- Added ARM64 NEON (`AdvSimd`) standalone 64-byte TBL unpacking paths (`Unpack16_AdvSimd`, `Unpack8_64_AdvSimd`) and lookup tables in `FastLanesBitUnpacker`, plus byte-permutation reference paths and Apple M6 parity tests (`Arm64NeonParityTests.cs`).
- Aligned `Glacier.Codec` (`1.7.0` -> `1.8.0`) and `Glacier.Formats` (`2.0.0` -> `2.1.0`) package dependencies.
- Apple M6 NEON benchmarks (`.NET 10.0.16`, `macOS 27.3.0`, L1-hot single `1 KiB` tile reused `1024x` for `1M` elements): `fastlanes_unpack16_u32` (8-bit) at `0.0151 ms` median (`277.77 GB/s` out, `3.10x` vs scalar) and `fastlanes_unpack8_u64` (12-bit) at `0.0134 ms` median (`628.36 GB/s` out, `1.98x` vs scalar).

## v1.2.1 (2026-12-15)

- Aligned `Glacier.Formats` (`2.0.0`) package dependency.

## v1.2.0 (2026-12-09)

- **Cold-Tier Archival Compression (`ColdArchiveBlockCodec`):** Added opt-in Native AOT `ColdArchiveBlockCodec` (`AdaptiveRangeOrder1` / `Order0`) backed by `Glacier.Codec 1.7.0` `AdaptiveRangeCodec` for cold string/JSON/text archival blocks while keeping hot paths (`BufferPool`, `SlottedPage`, `WalTransactionEngine`, `AlpCompressor`) untouched.

## Unreleased (2026-11-28)

- Standardized `README.md`, `docs/manual.md`, `docs/architecture.md`, and `docs/benchmarks.md` with executed `--run-direct` benchmarks (`5734688`).
- Completed adversarial review hardening, zero-warning build hygiene (`30336f1`), and `NU1507` multi-source CPM restore CI fixes (`7653cb2`).

## v1.1.1 (2026-11-27)

- Fixed adversarial audit edge cases in `SlottedPage`, `TableStore`, `WalRecovery`, and `WalTransactionEngine` with regression coverage in `TableStoreTests` (`871c1d3`).
- Aligned `Glacier.Formats` test package reference to `1.0.1` (`b9b61a4`).

## v1.1.0 (2026-11-07)

- Decoupled Arrow IPC, Parquet, and DocTree formats into `Glacier.Formats` (`5f901bd`).
- Added lossless IEEE-754 floating-point `AlpCompressor` (ALP and `ALP_RD` modes) and `Vector512` `FastLanesBitUnpacker` with `FastLanesBitUnpackerTests` and `StorageAlpAdversarialTests`.

## v1.0.2 (2026-11-01)

- Added multi-RowGroup Parquet support, Snappy large literal tag and bounds fixes, Arrow IPC WAL crash replay (`343e570`), and NuGet Trusted Publishing OIDC CI migration (`48d3116`).

## v1.0.1 (2026-10-01)

- Added zero-allocation `ArrowStreamWriter` and direct `ArrowColumn` IPC span streaming (`3f2ed82`, `a520034`).

## v1.0.0 (2026-09-30)

- Initial release of `Glacier.Storage` featuring tiered `BufferPool` (`ClockProPolicy`, `TwoQueuePolicy`), `SlottedPage`, `WalTransactionEngine`, `WalRecovery`, `TableStore`, and vectorized Parquet / Arrow IPC codecs (`f42609a`).
