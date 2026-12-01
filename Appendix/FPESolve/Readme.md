# FPESolve - Fokker-Planck Equation Solver

A real-world application workload: a Fokker-Planck equation (FPE), solved via matrix continued fractions.
One sample computes the full application loop: `n = 200` frequencies, each solving 31 continued-fraction terms
with `linsolve` on `[71 x 71]` complex matrices and collecting a `[36 x n]` complex result.

The benchmark compares three ways of executing the identical numerical code (see `ILNumerics/FpeSolver.cs`):

* **sequential, no Accelerator**: the plain loop over all frequencies (baseline),
* **ILNumerics Accelerator**: the same, *unchanged* sequential loop, compiled by [ILNumerics Accelerator](https://ilnumerics.net/ilnumerics-accelerator-compiler.html),
* **manual `Parallel.For`**: the loop parallelized by hand over the frequencies.

As in the original application, LAPACK is the managed implementation (`ILNumerics.F2NET.ManagedLAPACK`) and
`Settings.MaxNumberThreads = 1`. The results of all variants are checked against the baseline.

![FPESolve.svg](result_7.4.100/FPESolve.svg)

Measurement `result_7.4.100/` (Windows 11, Intel Core i7-12700K, 12 cores / 20 threads, 64 GB RAM;
ILNumerics 7.4.100, .NET 10; run from code, not in Docker; 5 s warm-up, 15 s measurement per variant),
time per sample (one full application loop, 200 frequencies):

| variant | samples | median [ms] | min [ms] | max [ms] | speed-up (median) |
|---|---:|---:|---:|---:|---:|
| sequential, no Accelerator | 6 | 2754 | 2724 | 2781 | 1.0x |
| ILNumerics Accelerator, sequential | 53 | 287 | 270 | 306 | **9.6x** |
| manual `Parallel.For` | 54 | 276 | 236 | 349 | **10.0x** |

* The ILNumerics Accelerator runs the *unchanged* sequential loop 9.6x faster than without it. This is on par
  with the loop parallelized by hand, which is only 4% faster in the median.
* The Accelerator's samples vary less: 270–306 ms, against 236–349 ms for `Parallel.For`.
* `Parallel.For` changes the code (the loop body becomes a lambda with its own `Scope`, writing into a
  shared result buffer) and requires a loop body that is safe to run in parallel. The Accelerator reaches the
  same speed from the sequential code, without changes.

## Benchmark Structure
Everything is handled from `ILNumerics\FPESolve.csproj`. Each variant runs a 5 s warm-up and is then measured
for 15 s. The time of each sample is written to `result\values.csv`; afterwards the plot is generated from it.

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
dotnet run -c Release
```

The environment variable `FPESOLVE_N` changes the number of frequencies per sample (default: 200).

## Results
The benchmark places its results into a new folder `Appendix\FPESolve\result`:
* values.csv - measurement values (measurement ID, elapsed time [ms], sample execution time [ms]); ID 0: sequential, 1: Accelerator, 2: `Parallel.For`
* FPESolve.bmp and FPESolve.svg - the plot

## Repeating the experiment / Re-Run
Re-running the project only re-creates the plot. To trigger a new *measurement*, delete the `result` folder.

## Feedback
Please let us know about your findings! Did you observe similar results ? Get in touch and have us take a look: [benchmarks@ilnumerics.net](benchmarks@ilnumerics.net)
