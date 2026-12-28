using System.IO;
using System.Windows.Controls;
using NBodySim.Core.Domain;
using ScottPlot;
using ScottPlot.WPF;

namespace NBodySim.UI.Services;

/// <summary>
/// Lớp chuyên trách quản lý, cập nhật và xuất ảnh 4 đồ thị khoa học ScottPlot 5 (nguyên lý SRP).
/// </summary>
public sealed class PlotManager
{
    private readonly WpfPlot _plotEnergy;
    private readonly WpfPlot _plotAngMom;
    private readonly WpfPlot _plotConvergence;
    private readonly WpfPlot _plotBenchmark;
    private readonly TabControl _chartsTab;

    private readonly object _lock = new();
    private readonly List<double> _timeSeries = new();
    private readonly List<double> _logDriftSeries = new();
    private readonly List<double> _logAngMomSeries = new();

    public PlotManager(
        WpfPlot plotEnergy,
        WpfPlot plotAngMom,
        WpfPlot plotConvergence,
        WpfPlot plotBenchmark,
        TabControl chartsTab)
    {
        _plotEnergy = plotEnergy;
        _plotAngMom = plotAngMom;
        _plotConvergence = plotConvergence;
        _plotBenchmark = plotBenchmark;
        _chartsTab = chartsTab;
    }

    public void Initialize()
    {
        StyleDarkPlot(_plotEnergy,
            "Bảo toàn Cơ năng Tương đối |ΔE / E₀| theo Thời gian",
            "Thời gian t (yr)",
            "log10(|ΔE / E₀|)");
        StyleDarkPlot(_plotAngMom,
            "Bảo toàn Mô-men Động lượng |ΔL| theo Thời gian",
            "Thời gian t (yr)",
            "log10(|ΔL|)");
        StyleDarkPlot(_plotConvergence,
            "Đồ thị Hội tụ Log-Log: Bước thời gian Δt vs Sai số (Kepler)",
            "log10(Δt [yr])",
            "log10(Max Position Error [AU])");
        StyleDarkPlot(_plotBenchmark,
            "Benchmark Hiệu năng: Direct O(N²) vs Barnes-Hut O(N log N)",
            "Số thiên thể N",
            "Thời gian trung bình / bước (ms)");
    }

    public void ResetSeries()
    {
        lock (_lock)
        {
            _timeSeries.Clear();
            _logDriftSeries.Clear();
            _logAngMomSeries.Clear();
        }
    }

    public void RecordPoint(SimulationModel model, EnergySnapshot snap)
    {
        double drift = Math.Max(1e-16, snap.RelativeDrift(model.InitialTotalEnergy));
        double dL = Math.Max(1e-16, (snap.AngMom - model.InitialAngularMomentum).Norm());

        lock (_lock)
        {
            _timeSeries.Add(snap.Time);
            _logDriftSeries.Add(Math.Log10(drift));
            _logAngMomSeries.Add(Math.Log10(dL));
            if (_timeSeries.Count > 3000)
            {
                _timeSeries.RemoveAt(0);
                _logDriftSeries.RemoveAt(0);
                _logAngMomSeries.RemoveAt(0);
            }
        }
    }

    public void RefreshEnergy(string solverName)
    {
        double[] ts, logE;
        lock (_lock)
        {
            ts = _timeSeries.ToArray();
            logE = _logDriftSeries.ToArray();
        }

        var plt = _plotEnergy.Plot;
        plt.Clear();
        StyleDarkPlot(_plotEnergy,
            $"Độ lệch Cơ năng |ΔE / E₀| ({solverName})",
            "Thời gian t (yr)",
            "log10(|ΔE / E₀|)");

        if (ts.Length > 0)
        {
            var sig = plt.Add.Scatter(ts, logE);
            sig.Color = ScottPlot.Color.FromHex("#A78BFA");
            sig.LineWidth = 2;
            sig.MarkerSize = 0;
            sig.LegendText = solverName;

            var hLine = plt.Add.HorizontalLine(-6.0);
            hLine.Color = ScottPlot.Color.FromHex("#EF4444");
            hLine.LinePattern = LinePattern.Dashed;
            hLine.LegendText = "Ngưỡng ε = 1e-6";

            plt.ShowLegend(Alignment.LowerRight);
            plt.Axes.AutoScale();
        }
        _plotEnergy.Refresh();
    }

    public void RefreshAngMom(string solverName)
    {
        double[] ts, logL;
        lock (_lock)
        {
            ts = _timeSeries.ToArray();
            logL = _logAngMomSeries.ToArray();
        }

        var plt = _plotAngMom.Plot;
        plt.Clear();
        StyleDarkPlot(_plotAngMom,
            $"Độ lệch Mô-men Động lượng |ΔL| ({solverName})",
            "Thời gian t (yr)",
            "log10(|ΔL|)");

        if (ts.Length > 0)
        {
            var sig = plt.Add.Scatter(ts, logL);
            sig.Color = ScottPlot.Color.FromHex("#C084FC");
            sig.LineWidth = 2;
            sig.MarkerSize = 0;
            sig.LegendText = "|L(t) - L₀|";

            plt.ShowLegend(Alignment.LowerRight);
            plt.Axes.AutoScale();
        }
        _plotAngMom.Refresh();
    }

    public void RefreshActiveLiveTab(string solverName)
    {
        if (_chartsTab.SelectedIndex == 0) RefreshEnergy(solverName);
        else if (_chartsTab.SelectedIndex == 1) RefreshAngMom(solverName);
    }

    public void RenderSolverComparison(
        int steps,
        double dt,
        IReadOnlyList<(string Name, double[] T, double[] LogE, string ColorHex)> curves)
    {
        var plt = _plotEnergy.Plot;
        plt.Clear();
        StyleDarkPlot(_plotEnergy, $"So sánh Độ lệch Cơ năng ({steps} bước, Δt={dt} yr)", "Thời gian t (yr)", "log10(|ΔE / E₀|)");

        foreach (var c in curves)
        {
            var sc = plt.Add.Scatter(c.T, c.LogE);
            sc.Color = ScottPlot.Color.FromHex(c.ColorHex);
            sc.LineWidth = 2.2f;
            sc.MarkerSize = 0;
            sc.LegendText = c.Name;
        }

        var thr = plt.Add.HorizontalLine(-6.0);
        thr.Color = ScottPlot.Color.FromHex("#EF4444");
        thr.LinePattern = LinePattern.Dashed;
        thr.LegendText = "Ngưỡng ε = 1e-6";
        plt.ShowLegend(Alignment.LowerRight);
        plt.Axes.AutoScale();
        _plotEnergy.Refresh();
        _chartsTab.SelectedIndex = 0;
    }

    public void RenderConvergenceAndBenchmark(
        IReadOnlyList<(string Label, double[] LogH, double[] LogErr, double Slope, string ColorHex)> convCurves,
        double[] sizes,
        double[] directMs,
        double[] bhMs)
    {
        var pc = _plotConvergence.Plot;
        pc.Clear();
        StyleDarkPlot(_plotConvergence, "Hội tụ Log-Log Thực nghiệm (2-Vật thể Kepler)", "log10(Δt [yr])", "log10(Max Error [AU])");
        foreach (var item in convCurves)
        {
            var sc = pc.Add.Scatter(item.LogH, item.LogErr);
            sc.Color = ScottPlot.Color.FromHex(item.ColorHex);
            sc.LineWidth = 2.4f;
            sc.MarkerSize = 7;
            sc.LegendText = $"{item.Label} (p ≈ {item.Slope:F2})";
        }
        var epsLine = pc.Add.HorizontalLine(-6.0);
        epsLine.Color = ScottPlot.Color.FromHex("#EF4444");
        epsLine.LinePattern = LinePattern.Dashed;
        epsLine.LegendText = "Ngưỡng ε = 1e-6";
        pc.ShowLegend(Alignment.LowerRight);
        pc.Axes.AutoScale();
        _plotConvergence.Refresh();

        var pb = _plotBenchmark.Plot;
        pb.Clear();
        StyleDarkPlot(_plotBenchmark, "Benchmark Thực nghiệm: Direct O(N²) vs Barnes-Hut O(N log N)", "Số thiên thể N", "Thời gian / bước (ms)");
        var sd = pb.Add.Scatter(sizes, directMs);
        sd.Color = ScottPlot.Color.FromHex("#EF4444");
        sd.LineWidth = 2.4f;
        sd.MarkerSize = 7;
        sd.LegendText = "Direct Sum O(N²)";

        var sb = pb.Add.Scatter(sizes, bhMs);
        sb.Color = ScottPlot.Color.FromHex("#A78BFA");
        sb.LineWidth = 2.4f;
        sb.MarkerSize = 7;
        sb.LegendText = "Barnes-Hut Octree O(N log N)";
        pb.ShowLegend(Alignment.UpperLeft);
        pb.Axes.AutoScale();
        _plotBenchmark.Refresh();

        _chartsTab.SelectedIndex = 2;
    }

    public void ExportAllChartsPng(string outDir, string stamp, string activeSolverName)
    {
        RefreshEnergy(activeSolverName);
        RefreshAngMom(activeSolverName);
        _plotEnergy.Plot.SavePng(Path.Combine(outDir, $"chart_energy_{stamp}.png"), 1200, 720);
        _plotAngMom.Plot.SavePng(Path.Combine(outDir, $"chart_angmom_{stamp}.png"), 1200, 720);
        _plotConvergence.Plot.SavePng(Path.Combine(outDir, $"chart_convergence_{stamp}.png"), 1200, 720);
        _plotBenchmark.Plot.SavePng(Path.Combine(outDir, $"chart_benchmark_{stamp}.png"), 1200, 720);
    }

    private static void StyleDarkPlot(WpfPlot wpfPlot, string title, string xLabel, string yLabel)
    {
        var plt = wpfPlot.Plot;
        plt.FigureBackground.Color = ScottPlot.Color.FromHex("#110E22");
        plt.DataBackground.Color = ScottPlot.Color.FromHex("#090714");
        plt.Axes.Color(ScottPlot.Color.FromHex("#D8CCF8"));
        plt.Grid.MajorLineColor = ScottPlot.Color.FromHex("#241D44");
        plt.Title(title);
        plt.XLabel(xLabel);
        plt.YLabel(yLabel);
        wpfPlot.Refresh();
    }
}
