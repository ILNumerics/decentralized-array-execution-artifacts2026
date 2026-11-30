using FPESolve;
using ILNumerics;
using ILNumerics.Drawing;
using ILNumerics.Drawing.Plotting;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using static ILNumerics.Globals;
using static ILNumerics.ILMath;

/**
 * FPESolve: execution speed of a real-world application workload (Fokker-Planck equation solver, see FpeSolver.cs)
 *   0: the sequential loop, no Accelerator (baseline)
 *   1: the same, unchanged sequential loop, compiled by ILNumerics Accelerator
 *   2: manual parallelization of the loop with Parallel.For (no Accelerator)
 * Each variant runs for MeasureTimeSpanSeconds after a warm-up; results are checked against the baseline.
 * Times go to result/values.csv, the plot to result/FPESolve.svg (.bmp). Delete the result folder to measure again.
 **/
//ILN(enabled=false)

var exeDir = Path.GetDirectoryName(typeof(FpeSolver).Assembly.Location);
string OutputFolder = Path.GetFullPath(Path.Combine(exeDir, "..", "..", "..", "..", "result"));  // expected output structure: ILNumerics/bin/Release/net10.0/FPESolve.dll
const int MeasureTimeSpanSeconds = 15;
const int WarmupSeconds = 5;
int N = int.TryParse(Environment.GetEnvironmentVariable("FPESOLVE_N"), out var nEnv) && nEnv > 0 ? nEnv : 200;   // frequencies per sample
var valuesFile = Path.Combine(OutputFolder, "values.csv");  // format: MeasurementID, elapsed time [ms], sample exec time [ms]

System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("en-US");  // csv formats on all platforms
// as in the original application: managed LAPACK, single threaded
ILMath.Lapack = new ILNumerics.F2NET.ManagedLAPACK();
Settings.MaxNumberThreads = 1;

if (!tryReadTimes(valuesFile, out Array<double> times)) {
    performMeasurements(valuesFile);
    if (!tryReadTimes(valuesFile, out times)) {
        Console.WriteLine("Unexpected error performing / reading measurement. Giving up.");
        Environment.Exit(1);
    }
}
draw();

#region helper / function definitions
bool tryReadTimes(string filename, out Array<double> result) {
    try {
        result = csvread<double>(File.ReadAllText(filename));
        Console.WriteLine($"Data read from: {filename}. Size: {result.S}");
        return true;
    } catch {
        result = null;
        return false;
    }
}

void performMeasurements(string filename) {
    Directory.CreateDirectory(OutputFolder);
    File.WriteAllText(filename, "");

    Array<complex> reference = FpeSolver.Seq(N);
    measure(filename, 0, () => FpeSolver.Seq(N), reference);
    measure(filename, 1, () => FpeSolver.Acc(N), reference);
    measure(filename, 2, () => FpeSolver.ParFor(N), reference);
}

void measure(string filename, double measureID, Func<RetArray<complex>> action, Array<complex> reference) {
    double tol = 1e-10 * (double)maxall(abs(reference));
    void check(Array<complex> res) {
        double err = (double)maxall(abs(res - reference));
        if (err > tol) throw new InvalidOperationException($"Measurement error: variant {measureID} yields invalid values (max abs error {err}).");
    }
    // warm-up: not recorded; the elapsed time of the samples starts after it
    for (var warmup = DateTime.Now; DateTime.Now < warmup + TimeSpan.FromSeconds(WarmupSeconds);) {
        using (Scope.Enter()) { check(action()); }
    }
    var sw = new Stopwatch();
    for (var start = DateTime.Now; DateTime.Now < start + TimeSpan.FromSeconds(MeasureTimeSpanSeconds);) {
        using (Scope.Enter()) {
            sw.Restart();
            Array<complex> res = action();
            res.Finish();   // wait for (asynchronous) completion of the result
            sw.Stop();
            check(res);
        }
        var now = (DateTime.Now - start).TotalMilliseconds;
        Console.WriteLine($"FPESolve. ID: {measureID}, {now:F0}, {sw.Elapsed.TotalMilliseconds:F1}");
        File.AppendAllText(filename, FormattableString.Invariant($"{measureID}, {now}, {sw.Elapsed.TotalMilliseconds}\r\n"));
    }
}

static string getSystemInfo() {
    if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) {
        return @$"{RuntimeInformation.OSDescription}: {Settings.WMIInfo.RamInstalledBytes / (1 << 30)} GB RAM, {Settings.WMIInfo.Processors[0].NumberOfCores}  cores
{Settings.WMIInfo.Processors[0].Name}";
    } else {
        var cpu = File.ReadLines("/proc/cpuinfo").FirstOrDefault(l => l.StartsWith("model name", StringComparison.OrdinalIgnoreCase))?.Split(':', 2)[1].Trim() ?? "Unknown CPU";
        return @$"{RuntimeInformation.OSDescription}: {GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1 << 30)} GB RAM, {Environment.ProcessorCount}  cores
{cpu}";
    }
}

// the samples of one measurement for a line plot: [elapsed time in s; exec time in ms]
RetArray<float> series(double measureID) {
    using var _ = Scope.Enter();
    Array<float> s = tosingle(times[times[full, 0] == measureID, "1,2"]);
    s[full, 0] = s[full, 0] / 1000f;   // ms -> s
    return s.T;
}

void draw() {
    Console.WriteLine("Generating plots.");
    var font = new ILNumerics.Drawing.Compat.Font("Linux Libertine", 13.0f);
    Label.DefaultFont = font;
    var v = FileVersionInfo.GetVersionInfo(typeof(Array<>).Assembly.Location);
    var ILNVersStr = $"{v.FileMajorPart}.{v.FileMinorPart}.{v.FileBuildPart}";

    var scene = new Scene {
        new PlotCube(twoDMode: true) {
            new LinePlot(series(0), tag: $"ILNumerics v{ILNVersStr}, sequential, no Accelerator ", lineWidth: 3, markerStyle: MarkerStyle.Dot, lineColor: Color.Black, lineStyle: DashStyle.Dashed),
            new LinePlot(series(2), tag: "manual Parallel.For ", lineWidth: 3, markerStyle: MarkerStyle.Square, lineColor: Color.Blue, lineStyle: DashStyle.Solid),
            new LinePlot(series(1), tag: $"ILNumerics Accelerator v{ILNVersStr}, sequential ", lineWidth: 3, markerStyle: MarkerStyle.Dot, lineColor: Color.Red, lineStyle: DashStyle.Solid),
            new Legend() { Location = new PointF(.9f, .88f), Anchor = new PointF(1, 1) }
        }
    };
    var pc = scene.First<PlotCube>();
    pc.Axes.XAxis.Label.Font = font;
    pc.Axes.XAxis.Ticks.DefaultLabel.Font = font;
    pc.Axes.YAxis.Label.Font = font;
    pc.Axes.YAxis.Ticks.DefaultLabel.Font = font;
    pc.Axes.XAxis.Label.Text = "Elapsed time [s]";
    pc.ScaleModes.YAxisScale = AxisScale.Logarithmic;
    pc.Axes.YAxis.Label.Text = "Exec time [ms]";
    foreach (var lineplot in pc.Find<LinePlot>()) {
        lineplot.Marker.Size = 13;
    }
    var title = pc.Add(new Title(
    @$"\bfExecution speed: Fokker-Planck equation solver\reset
    {N} frequencies, 31 linsolve on [71,71] complex each
    \fontsize{{-3}}System: {getSystemInfo()}"));
    title.Location = new PointF(.13f, .88f);   // bottom left, below the data
    title.Anchor = new PointF(0, 1);
    // y limits (log10 units): down to the next decade below the data
    var yLogMin = (float)Math.Floor(Math.Log10((double)minall(times[full, 2])));
    pc.Limits.Update(new Vector3(0, yLogMin, 0), 2);

    scene.Configure();
    var gdi = new GDIDriver(1500, 1000);
    gdi.Scene = scene;
    gdi.Render();
    gdi.BackBuffer.SaveBitmap(Path.Combine(OutputFolder, "FPESolve.bmp"));

    using var outStream = new FileStream(Path.Combine(OutputFolder, "FPESolve.svg"), FileMode.Create);
    new SVGDriver(outStream, 1500, 1000, scene: scene).Render();

    Console.WriteLine("Generating plots completed. Results are found in: " + OutputFolder);
}
#endregion
