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
 *   3: as 1, automatic device selection (ILNumerics.Core.Segments.ExecutionContext.Default.DeviceID = null: host and OpenCL devices)
 * Variant 1 runs on the host only (DeviceID = 0, fixed device, the product default).
 * Each variant runs for MeasureTimeSpanSeconds after a warm-up; results are checked against the baseline.
 * Times go to result/values.csv (header lines starting with '#': ILNumerics version, CLR, OS, CPU, devices, LAPACK, settings),
 * the plot to result/FPESolve.svg (.bmp). Delete the result folder to measure again.
 **/
//ILN(enabled=false)

var exeDir = Path.GetDirectoryName(typeof(FpeSolver).Assembly.Location);
// expected output structure: ILNumerics/bin/Release/<tfm>/FPESolve.dll; FPESOLVE_OUT overrides it (published / copied builds)
string OutputFolder = Path.GetFullPath(Environment.GetEnvironmentVariable("FPESOLVE_OUT") ?? Path.Combine(exeDir, "..", "..", "..", "..", "result"));
int MeasureTimeSpanSeconds = envInt("FPESOLVE_MEASURE_S", 15);
int WarmupSeconds = envInt("FPESOLVE_WARMUP_S", 10);
// measurement order of the variants, e.g. "3,1,2,0" (interleave processes with rotated orders)
double[] Variants = (Environment.GetEnvironmentVariable("FPESOLVE_VARIANTS") ?? "0,1,2,3").Split(',').Select(double.Parse).ToArray();
int N = int.TryParse(Environment.GetEnvironmentVariable("FPESOLVE_N"), out var nEnv) && nEnv > 0 ? nEnv : 200;   // frequencies per sample
var valuesFile = Path.Combine(OutputFolder, "values.csv");  // format: '#' header lines, then MeasurementID, elapsed time [ms], sample exec time [ms]

System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("en-US");  // csv formats on all platforms
// LAPACK: as in the original application, the managed implementation, single threaded (default, FPESOLVE_LAPACK=managed),
// or ILNumerics' default (MKL from ILNumerics.Core.Native, default thread settings; FPESOLVE_LAPACK=mkl)
string LapackMode = (Environment.GetEnvironmentVariable("FPESOLVE_LAPACK") ?? "managed").ToLowerInvariant();
if (LapackMode != "mkl") {
    LapackMode = "managed";
    ILMath.Lapack = new ILNumerics.F2NET.ManagedLAPACK();
    Settings.MaxNumberThreads = 1;
}
Console.WriteLine($"FPESolve: N = {N}, LAPACK: {LapackMode} ({ILMath.Lapack.GetType().Name}), CLR {Environment.Version}, MKL threads thread local: {ILNumerics.Core.Native.AdaptiveBlasThreads.ThreadLocal}, variants {string.Join(",", Variants)}");

if (!tryReadTimes(valuesFile, out Array<double> times)) {
    performMeasurements(valuesFile);
    if (!tryReadTimes(valuesFile, out times)) {
        Console.WriteLine("Unexpected error performing / reading measurement. Giving up.");
        Environment.Exit(1);
    }
}
draw();

#region helper / function definitions
static int envInt(string name, int def) => int.TryParse(Environment.GetEnvironmentVariable(name), out var v) && v > 0 ? v : def;

bool tryReadTimes(string filename, out Array<double> result) {
    try {
        // header lines ('#': version and system information) are not part of the values
        var lines = File.ReadAllLines(filename).Where(l => !l.TrimStart().StartsWith("#") && l.Trim().Length > 0);
        result = csvread<double>(string.Join("\r\n", lines));
        Console.WriteLine($"Data read from: {filename}. Size: {result.S}");
        return true;
    } catch {
        result = null;
        return false;
    }
}

void performMeasurements(string filename) {
    Directory.CreateDirectory(OutputFolder);
    File.WriteAllText(filename, runInfo());

    Array<complex> reference = FpeSolver.Seq(N);
    foreach (var id in Variants) {
        switch (id) {
            case 0: measure(filename, 0, () => FpeSolver.Seq(N), reference); break;
            case 1: ILNumerics.Core.Segments.ExecutionContext.Default.DeviceID = 0; measure(filename, 1, () => FpeSolver.Acc(N), reference); break;
            case 2: measure(filename, 2, () => FpeSolver.ParFor(N), reference); break;
            case 3: ILNumerics.Core.Segments.ExecutionContext.Default.DeviceID = null; measure(filename, 3, () => FpeSolver.Acc(N), reference); break;
        }
    }
    ILNumerics.Core.Segments.ExecutionContext.Default.DeviceID = 0;
}

void measure(string filename, double measureID, Func<Array<complex>> action, Array<complex> reference) {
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

// version and system information of this run: header lines of values.csv ('#')
string runInfo() {
    string asmVersion(Type t) {
        var a = t.Assembly;
        var v = a.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion ?? a.GetName().Version?.ToString();
        return $"{a.GetName().Name} {v}";
    }
    string tryGet(Func<string> f) { try { return f(); } catch (Exception e) { return $"n/a ({e.GetType().Name})"; } }
    var sb = new System.Text.StringBuilder();
    void line(string key, string value) => sb.Append($"# {key}: {value.Replace("\r", " ").Replace("\n", " ")}\r\n");
    line("FPESolve values", "measurement ID, elapsed time [ms], sample execution time [ms]; IDs: 0 sequential, 1 Accelerator host (DeviceID = 0), 2 Parallel.For, 3 Accelerator auto (DeviceID = null)");
    line("date (UTC)", DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"));
    line("ILNumerics", string.Join(", ", new[] { typeof(ILMath), typeof(Array<>), typeof(ILNumerics.F2NET.ManagedLAPACK) }.Select(asmVersion).Distinct()));
    line("CLR", $"{RuntimeInformation.FrameworkDescription} ({Environment.Version}), {RuntimeInformation.ProcessArchitecture}");
    line("OS", RuntimeInformation.OSDescription);
    line("machine", tryGet(getSystemInfo));
    line("logical processors", Environment.ProcessorCount.ToString());
    line("devices", tryGet(() => string.Join("; ", ILNumerics.Core.DeviceManagement.DeviceManager.GetDevices().Select(d => d.ToString()))));
    line("LAPACK", $"{LapackMode} ({ILMath.Lapack.GetType().Name}), Settings.MaxNumberThreads {Settings.MaxNumberThreads}, MKL threads thread local: {tryGet(() => ILNumerics.Core.Native.AdaptiveBlasThreads.ThreadLocal.ToString())}");
    line("settings", $"N = {N}, warm-up {WarmupSeconds} s, measurement {MeasureTimeSpanSeconds} s per variant, variants {string.Join(",", Variants)}");
    var env = Environment.GetEnvironmentVariables().Keys.OfType<string>()
        .Where(k => k.StartsWith("FPESOLVE_") || k.StartsWith("ILN_") || k.StartsWith("MKL_") || k.StartsWith("KMP_") || k.StartsWith("OMP_"))
        // never license keys, tokens, passwords; no local paths
        .Where(k => k != "FPESOLVE_OUT" && !new[] { "KEY", "LICENSE", "TOKEN", "SECRET", "PASSWORD", "PWD" }.Any(x => k.ToUpperInvariant().Contains(x)))
        .OrderBy(k => k).Select(k => $"{k}={Environment.GetEnvironmentVariable(k)}");
    line("environment", string.Join(" ", env));
    return sb.ToString();
}

static string getSystemInfo() {
    if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) {
        try {
            return @$"{RuntimeInformation.OSDescription}: {Settings.WMIInfo.RamInstalledBytes / (1 << 30)} GB RAM, {Settings.WMIInfo.Processors[0].NumberOfCores}  cores
{Settings.WMIInfo.Processors[0].Name}";
        } catch {   // WMI not accessible (e.g. accounts without the rights): registry and runtime info
            var cpu = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null) as string ?? "Unknown CPU";
            return @$"{RuntimeInformation.OSDescription}: {GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1 << 30)} GB RAM, {Environment.ProcessorCount}  logical cores
{cpu.Trim()}";
        }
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
            new LinePlot(series(1), tag: $"ILNumerics Accelerator v{ILNVersStr}, sequential, host (DeviceID = 0) ", lineWidth: 3, markerStyle: MarkerStyle.Dot, lineColor: Color.Red, lineStyle: DashStyle.Solid),
            new Legend() { Location = new PointF(.9f, .88f), Anchor = new PointF(1, 1) }
        }
    };
    var pc = scene.First<PlotCube>();
    if (!isempty(times[times[full, 0] == 3.0, full])) {   // auto device selection measured
        pc.Add(new LinePlot(series(3), tag: $"ILNumerics Accelerator v{ILNVersStr}, sequential, auto (DeviceID = null) ", lineWidth: 3, markerStyle: MarkerStyle.Diamond, lineColor: Color.DarkOrange, lineStyle: DashStyle.Solid));
        var legend = pc.First<Legend>(); pc.Remove(legend); pc.Add(new Legend() { Location = new PointF(.9f, .88f), Anchor = new PointF(1, 1) });
    }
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
    \fontsize{{-3}}System: {getSystemInfo()}
    LAPACK: {LapackMode}, .NET {Environment.Version}"));
    title.Location = new PointF(.13f, .88f);   // bottom left, below the data
    title.Anchor = new PointF(0, 1);
    // y limits (log10 units): down to the next decade below the data
    var yLogMin = (float)Math.Floor(Math.Log10((double)minall(times[full, 2])));
    pc.Limits.Update(new Vector3(0, yLogMin, 0), 2);

    // medians [ms] per variant -> medians.csv (ID, median, samples)
    using (var w = new StreamWriter(Path.Combine(OutputFolder, "medians.csv"))) {
        foreach (var id in new[] { 0.0, 1.0, 2.0, 3.0 }) {
            var t = times[times[full, 0] == id, 2].ToArray().OrderBy(x => x).ToArray();
            if (t.Length == 0) continue;
            var med = t.Length % 2 == 1 ? t[t.Length / 2] : (t[t.Length / 2 - 1] + t[t.Length / 2]) / 2;
            w.WriteLine(FormattableString.Invariant($"{id}, {med:F1}, {t.Length}"));
            Console.WriteLine(FormattableString.Invariant($"median ID {id}: {med:F1} ms ({t.Length} samples)"));
        }
    }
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
