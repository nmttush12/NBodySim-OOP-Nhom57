using System.IO;
using System.Windows;
using NBodySim.Core.Interfaces;
using NBodySim.Core.Patterns;
using NBodySim.Core.Runner;
using NBodySim.IO;

namespace NBodySim.UI;

/// <summary>
/// Composition Root duy nhất lắp ráp phụ thuộc (DIP / Constructor Injection) giữa Core, IO và WPF UI.
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        string baseDir = AppContext.BaseDirectory;
        IPresetRepository presetRepository = new JsonPresetRepository();
        ISolverFactory solverFactory = new DefaultSolverFactory();
        var benchmarkRunner = new BenchmarkRunner(solverFactory);
        var csvExporter = new CsvExporter();

        string configPath = Path.Combine(baseDir, "data", "config.json");
        var window = new MainWindow(baseDir, configPath, presetRepository, solverFactory, benchmarkRunner, csvExporter);
        window.Show();
    }
}
