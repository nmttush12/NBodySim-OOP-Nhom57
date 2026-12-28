using System.Globalization;
using System.Text;
using NBodySim.Core.Domain;
using NBodySim.Core.Exceptions;
using NBodySim.Core.Interfaces;

namespace NBodySim.IO;

/// <summary>
/// Observer ghi đệm và xuất chuỗi số liệu thực nghiệm ra tệp .csv chuẩn hóa, khớp 100% dữ liệu Model &amp; UI.
/// </summary>
public sealed class CsvExporter : ISimulationObserver
{
    private readonly object _lock = new();
    private readonly List<TelemetryRow> _rows = new();
    private double _initialEnergy;

    public IReadOnlyList<TelemetryRow> Rows
    {
        get
        {
            lock (_lock)
                return _rows.ToArray();
        }
    }

    public int RowCount
    {
        get
        {
            lock (_lock)
                return _rows.Count;
        }
    }

    public void CaptureInitial(SimulationModel model)
    {
        lock (_lock)
        {
            _rows.Clear();
            _initialEnergy = model.InitialTotalEnergy;
            var snap = model.ComputeSnapshot(0.0);
            AppendSnapshotUnsafe(snap);
        }
    }

    public void OnStepCompleted(SimulationModel model, EnergySnapshot snapshot)
    {
        // Bảo vệ tuyệt đối: không cho phép ghi NaN/Infinity ra tệp CSV
        if (!double.IsFinite(snapshot.TotalEnergy()) || !double.IsFinite(snapshot.RelativeDrift(_initialEnergy)))
            throw new NumericalInstabilityException("Không thể ghi giá trị NaN/Infinity vào tệp CSV.");

        lock (_lock)
        {
            AppendSnapshotUnsafe(snapshot);
        }
    }

    public void OnReset(SimulationModel model)
    {
        CaptureInitial(model);
    }

    public void OnFault(NBodySimulationException exception)
    {
        // Không ghi tiếp dữ liệu lỗi vào bộ đệm CSV
    }

    private void AppendSnapshotUnsafe(EnergySnapshot s)
    {
        _rows.Add(new TelemetryRow(
            s.StepIndex,
            s.Time,
            s.Kinetic,
            s.Potential,
            s.TotalEnergy(),
            s.RelativeDrift(_initialEnergy),
            s.LinearMom.Norm(),
            s.AngMom.Norm(),
            s.StepElapsedMs));
    }

    public void ExportToCsv(string filePath)
    {
        TelemetryRow[] snapshotRows;
        lock (_lock)
        {
            snapshotRows = _rows.ToArray();
        }

        string? dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var sb = new StringBuilder();
        sb.AppendLine("Step,Time_yr,Kinetic_E,Potential_E,Total_E,RelEnergyDrift,LinearMom_Norm,AngularMom_Norm,StepTime_ms");
        foreach (var r in snapshotRows)
        {
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "{0},{1:G10},{2:G10},{3:G10},{4:G10},{5:E8},{6:E8},{7:E8},{8:F4}",
                r.Step, r.TimeYr, r.Kinetic, r.Potential, r.TotalEnergy, r.RelativeDrift, r.LinearMomNorm, r.AngularMomNorm, r.StepMs));
        }
        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
    }

    public sealed record TelemetryRow(
        int Step,
        double TimeYr,
        double Kinetic,
        double Potential,
        double TotalEnergy,
        double RelativeDrift,
        double LinearMomNorm,
        double AngularMomNorm,
        double StepMs);
}
