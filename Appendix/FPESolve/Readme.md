# FPESolve - Fokker-Planck Equation Solver

A real-world application workload: a Fokker-Planck equation (FPE), solved via matrix continued fractions.
One sample computes the full application loop: `n = 200` frequencies, each solving 31 continued-fraction terms
with `linsolve` on `[71 x 71]` complex matrices and collecting a `[36 x n]` complex result.

The benchmark compares these ways of executing the identical numerical code (see `ILNumerics/FpeSolver.cs`):

* **sequential, no Accelerator** (ID 0): the plain loop over all frequencies (baseline),
* **ILNumerics Accelerator, host (DeviceID = 0)** (ID 1): the same, *unchanged* sequential loop, compiled by [ILNumerics Accelerator](https://ilnumerics.net/ilnumerics-accelerator-compiler.html), running on the host CPU only (`ExecutionContext.Default.DeviceID = 0`, fixed device, the default of ILNumerics 7.4),
* **manual `Parallel.For`** (ID 2): the loop parallelized by hand over the frequencies,
* **ILNumerics Accelerator, auto (DeviceID = null)** (ID 3): as ID 1, with automatic device selection (`DeviceID = null`: host CPU and OpenCL devices).

The benchmark produces a plot similar to the following (latest committed result: ILNumerics 7.4.102, ILN25, managed LAPACK,
see [Results](#results-ilnumerics-74102) below):
![FPESolve.svg](result_archive/ILN25_managed/FPESolve.svg)

LAPACK (`FPESOLVE_LAPACK`): `managed` (default) is the managed implementation (`ILNumerics.F2NET.ManagedLAPACK`) with
`Settings.MaxNumberThreads = 1`, as in the original application; `mkl` uses ILNumerics' default LAPACK (MKL, from
`ILNumerics.Core.Native`) with ILNumerics' default thread settings. The results of all variants are checked against the baseline.

## Benchmark Structure
Everything is handled from `ILNumerics\FPESolve.csproj`. By default all variants run in one process (for published
results: one process per variant, see below). Each variant runs a 10 s warm-up and is then measured
for 15 s. The time of each sample is written to `result\values.csv`, after header lines with the ILNumerics version and the
system information of the run; afterwards the plot is generated from it
and the median of each variant is written to `result\medians.csv`.

Environment variables: `FPESOLVE_N` (frequencies per sample, default 200), `FPESOLVE_LAPACK` (`managed` / `mkl`),
`FPESOLVE_WARMUP_S` (10), `FPESOLVE_MEASURE_S` (15), `FPESOLVE_VARIANTS` (IDs in measurement order, default `0,1,2,3`),
`FPESOLVE_OUT` (result folder).

## Clone the repository (all benchmarks)

```
git clone https://github.com/ILNumerics/decentralized-array-execution-artifacts2026
```
Navigate into directory: `Appendix/FPESolve`.

## Running the Benchmark using Docker ... (recommended)

This builds a .NET 10 SDK based image, compiles the program with ILNumerics Accelerator, runs all measurements
and creates the plots.

### ... on Windows
```PowerShell
ps> .\run-docker.ps1
```

### ... on Linux
```bash
> ./run-docker.sh
```

## Running the Benchmark from Code
Make sure to have the latest .NET SDK installed. Navigate into the `ILNumerics` subdirectory and run:

```bash
dotnet run -c Release -f net10.0
```

The project also targets `net6.0` (the last .NET for Windows 8.1): `dotnet publish -c Release -f net6.0 -r win-x64 --self-contained`,
copy the folder and run `FPESolve.exe` with `FPESOLVE_OUT` set.

## Results
The benchmark places its results into a new folder `Appendix\FPESolve\result`:
* values.csv - header lines starting with `#` (date, ILNumerics version, CLR, OS, CPU, devices, LAPACK, settings, `FPESOLVE_*` /
  `ILN_*` / `MKL_*` / `KMP_*` / `OMP_*` environment variables), then the measurement values (measurement ID, elapsed time [ms], sample execution time [ms]); ID 0: sequential, 1: Accelerator, host (DeviceID = 0), 2: `Parallel.For`, 3: Accelerator, auto (DeviceID = null)
* medians.csv - median sample execution time per variant
* FPESolve.bmp and FPESolve.svg - the plot

## Results: ILNumerics 7.4.102

NuGet packages 7.4.102, `N = 200`. Each variant runs in a process of its own (`FPESOLVE_VARIANTS=<ID>`): 10 s warm-up,
then 10 s measurement (iln_server: 15 s); 3 processes per variant and LAPACK setting, run interleaved (rounds with rotated variant orders,
the LAPACK settings alternating). Median over all samples of the 3 processes; the medians of the single processes in
brackets. `combine_rounds.py` joins the processes' `values.csv` for the plots (the samples of process 2 follow those of
process 1, etc.).

| Machine | CLR | LAPACK | sequential | `Parallel.For` | Accelerator, host (DeviceID = 0) | Accelerator, auto (DeviceID = null) |
|---|---|---|---|---|---|---|
| ILN25: i7-12700K (12 cores), Intel UHD 770 (no fp64), Windows 11 | .NET 10.0.12 | managed, 1 thread | 2773 ms [2779, 2773, 2726] | 264 ms [261, 266, 262] | 266 ms [260, 269, 268] | 268 ms [270, 263, 264] |
| ILN25: i7-12700K (12 cores), Intel UHD 770 (no fp64), Windows 11 | .NET 10.0.12 | MKL, default threads | 1384 ms [1366, 1403, 1386] | 162 ms [163, 161, 164] | 383 ms [441, 464, 241] | 420 ms [411, 342, 497] |
| iln_server: AMD FX-6300 (6 cores), AMD Radeon R7 370 (driver 22.19.157.3), Windows 8.1 | .NET 6.0.36 (self-contained) | managed, 1 thread | 10712 ms [10723, 10712, 10638] | 2922 ms [2939, 2933, 2882] | 2844 ms [2836, 2827, 2860] | 2881 ms [2863, 2836, 2965] |
| iln_server: AMD FX-6300 (6 cores), AMD Radeon R7 370 (driver 22.19.157.3), Windows 8.1 | .NET 6.0.36 (self-contained) | MKL, default threads | 6118 ms [6114, 6090, 6207] | 1887 ms [1888, 1907, 1876] | 2256 ms [2319, 2256, 2221] | 2254 ms [2271, 2189, 2254] |

* `Parallel.For` runs MKL single threaded inside each loop body (`AdaptiveBlasThreads.Enter(1)` / `Exit()`, the thread
  local MKL setting of 7.4.102); without it, MKL's own threads in each of the parallel bodies oversubscribe the cores.
* Variants measured one after another in the same process influence each other: with MKL, `Parallel.For` after an
  Accelerator variant scattered between 150 and 2000 ms (~165 ms as the first variant of its process).
* With MKL, the Accelerator varies between processes (host: 241 vs. 441 / 464 ms; auto: 342 - 497 ms).
* On ILN25 the only GPU (UHD 770) has no fp64 support: the complex double work of the auto variant stays on the host CPU.
* On iln_server the auto variant runs about as fast as host only: the R7 370 (Pitcairn) has fp64 at 1/16 of its fp32 rate.
* With MKL, the Accelerator on ILN25 loses time to MKL's OpenMP threads waiting actively (spin) after each call: with
  `KMP_BLOCKTIME=0` host (DeviceID = 0) took 258 / 284 ms instead of 402 / 416 ms (2 processes each, a development build of 2026-12-09).
* Cause of the slow Accelerator with MKL (found 2026-12-10): the loop batching of the development builds solves the
  pages of a strip (one 71 x 71 system per sample) in an internal `Parallel.For`. Only its calling thread had the thread
  local MKL count of 1; its helper threads used the global count, so each small page forked a team of all 12 cores (18 % of
  the MKL calls). Fixed in ILNumerics (MKL single threaded on every thread running a page): FPESolve N = 200,
  MKL, ILN25, .NET 10.0.12, 2 processes each: host (DeviceID = 0) 394 / 439 -> 225 / 225 ms, auto (DeviceID = null)
  216 / 234 ms, `Parallel.For` 189 ms. With this fix `KMP_BLOCKTIME=0` made no difference (host 245 / 230 / 220 vs.
  228 / 247 / 220 ms): the blocktime result above was a symptom of the oversubscribed pages. 7.4.102 itself does not batch
  this loop; why its MKL runs are slower than `Parallel.For` is not measured (assumed: the same nested MKL teams).

Plots: [ILN25, managed LAPACK](result_archive/ILN25_managed/FPESolve.svg), [ILN25, MKL](result_archive/ILN25_mkl/FPESolve.svg), [iln_server, managed LAPACK](result_archive/iln_server_managed/FPESolve.svg), [iln_server, MKL](result_archive/iln_server_mkl/FPESolve.svg).
Earlier result: [7.4.100](result_archive/ILN25_managed_1process/FPESolve.svg) (ILN25, managed LAPACK, all variants in 1 process, 5 s warm-up,
15 s: sequential 2761 ms, Accelerator (host) 287 ms, `Parallel.For` 276 ms).

All results are in `result_archive` (one folder per machine and LAPACK setting); the header of each `values.csv` names
the ILNumerics version and the system it was measured on.

## Repeating the experiment / Re-Run
Re-running the project only re-creates the plot. To trigger a new *measurement*, delete the `result` folder.

## Feedback
Please let us know about your findings! Did you observe similar results ? Get in touch and have us take a look: [benchmarks@ilnumerics.net](benchmarks@ilnumerics.net)
