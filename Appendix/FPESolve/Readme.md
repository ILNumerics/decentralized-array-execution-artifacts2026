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
