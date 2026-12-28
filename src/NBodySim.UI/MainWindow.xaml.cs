using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NBodySim.Core.Domain;
using NBodySim.Core.Exceptions;
using NBodySim.Core.Interfaces;
using NBodySim.Core.Runner;
using NBodySim.IO;
using NBodySim.UI.Services;

namespace NBodySim.UI;

public partial class MainWindow : Window, ISimulationObserver
{
    private readonly string _baseDir;
    private readonly string _configPath;
    private readonly IPresetRepository _presetRepository;
    private readonly ISolverFactory _solverFactory;
    private readonly BenchmarkRunner _benchmarkRunner;
    private readonly CsvExporter _csvExporter;

    private readonly PlotManager _plots;
    private readonly WebView3DBridge _viewer3D;
    private readonly ObservableCollection<TelemetryDisplayRow> _telemetryRows = new();

    private SimulationConfig _config;
    private SimulationRunner? _runner;
    private CancellationTokenSource? _runCts;
    private bool _isInitializingUi = true;
    private bool _warnedHighDrift;
    private volatile int _stepDelayMs = 16;
    private volatile int _stepsPerBatch = 1;
    private long _lastUiUpdateTick;

    public MainWindow(
        string baseDir,
        string configPath,
        IPresetRepository presetRepository,
        ISolverFactory solverFactory,
        BenchmarkRunner benchmarkRunner,
        CsvExporter csvExporter)
    {
        InitializeComponent();

        _baseDir = baseDir;
        _configPath = configPath;
        _presetRepository = presetRepository;
        _solverFactory = solverFactory;
        _benchmarkRunner = benchmarkRunner;
        _csvExporter = csvExporter;
        _config = new SimulationConfig();

        _plots = new PlotManager(PlotEnergy, PlotAngMom, PlotConvergence, PlotBenchmark, ChartsTab);
        _viewer3D = new WebView3DBridge(SolarWebView);
        GridTelemetry.ItemsSource = _telemetryRows;

        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            InitializeComboBoxes();
            LoadInitialConfigAndPreset();
            _plots.Initialize();
            SetRunningUiState(false);

            await _viewer3D.InitializeAsync(_baseDir, () =>
            {
                PushViewerOptions();
                _viewer3D.PushFullScene(_runner, resetTrails: true);
            });

            _isInitializingUi = false;
            PushViewerOptions();
            _viewer3D.PushFullScene(_runner, resetTrails: true);
        }
        catch (Exception ex)
        {
            ShowErrorAlert($"Lỗi khởi tạo ứng dụng: {ex.Message}");
        }
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        StopBackgroundRun();
        _runner?.Unsubscribe(this);
        _runner?.Unsubscribe(_csvExporter);
    }

    private void InitializeComboBoxes()
    {
        CmbIntegrator.ItemsSource = _solverFactory.AvailableIntegrators.ToList();
        CmbForceCalc.ItemsSource = _solverFactory.AvailableForceCalculators.ToList();

        string presetsDir = Path.Combine(_baseDir, "data", "presets");
        if (Directory.Exists(presetsDir))
            CmbPreset.ItemsSource = _presetRepository.ListPresets(presetsDir);
    }

    private void LoadInitialConfigAndPreset()
    {
        if (File.Exists(_configPath))
            _config = _presetRepository.LoadConfig(_configPath);

        string presetFull = Path.IsPathRooted(_config.PresetPath)
            ? _config.PresetPath
            : Path.Combine(_baseDir, _config.PresetPath);

        if (File.Exists(presetFull))
        {
            LoadPresetFromPath(presetFull);
            if (CmbPreset.ItemsSource is IEnumerable<PresetDescriptor> list)
            {
                var match = list.FirstOrDefault(p =>
                    string.Equals(Path.GetFullPath(p.FilePath), Path.GetFullPath(presetFull), StringComparison.OrdinalIgnoreCase));
                if (match is not null)
                    CmbPreset.SelectedItem = match;
            }
        }
        else if (CmbPreset.Items.Count > 0)
        {
            CmbPreset.SelectedIndex = 0;
            if (CmbPreset.SelectedItem is PresetDescriptor pd)
                LoadPresetFromPath(pd.FilePath);
        }
    }

    private void LoadPresetFromPath(string filePath)
    {
        StopBackgroundRun();
        _runner?.Unsubscribe(this);
        _runner?.Unsubscribe(_csvExporter);

        SimulationModel model = _presetRepository.LoadPreset(filePath);
        _config = model.Config.Clone();
        _config.EnableCollisions = ChkCollisions?.IsChecked == true;
        model.Config.EnableCollisions = _config.EnableCollisions;
        _config.PresetPath = Path.GetRelativePath(_baseDir, filePath).Replace('\\', '/');

        BindConfigToInputs(_config);
        SetupRunnerWithModel(model);
        SetOkAlert($"✓ Đã nạp '{_config.ExperimentName}' ({model.Bodies.Count} thiên thể).");
    }

    private void SetupRunnerWithModel(SimulationModel model)
    {
        IIntegrator solver = _solverFactory.CreateIntegrator(_config);
        _runner = new SimulationRunner(model, solver);
        _csvExporter.CaptureInitial(model);
        _runner.Subscribe(_csvExporter);
        _runner.Subscribe(this);
        _warnedHighDrift = false;

        var initialSnap = model.ComputeSnapshot(0.0);
        _plots.ResetSeries();
        _telemetryRows.Clear();
        RebuildFocusButtons(model);
        _plots.RecordPoint(model, initialSnap);
        AddTelemetryRow($"[t=0] {model.Config.IntegratorId}", initialSnap);
        _plots.RefreshEnergy(solver.Name);
        _plots.RefreshAngMom(solver.Name);
        _viewer3D.PushFullScene(_runner, resetTrails: true);
        UpdateStatusBar();
    }

    private void BindConfigToInputs(SimulationConfig cfg)
    {
        _isInitializingUi = true;
        CmbIntegrator.SelectedItem = cfg.IntegratorId;
        CmbForceCalc.SelectedItem = cfg.ForceCalcId;
        TxtDt.Text = cfg.StepSizeDt.ToString("G", CultureInfo.InvariantCulture);
        TxtEps.Text = cfg.SofteningEps.ToString("G", CultureInfo.InvariantCulture);
        TxtTheta.Text = cfg.BarnesHutTheta.ToString("G", CultureInfo.InvariantCulture);
        TxtMaxSteps.Text = cfg.MaxSteps.ToString(CultureInfo.InvariantCulture);
        TxtGravityG.Text = cfg.GravityG.ToString("G10", CultureInfo.InvariantCulture);
        TxtSeed.Text = cfg.RandomSeed.ToString(CultureInfo.InvariantCulture);
        _isInitializingUi = false;
    }

    private SimulationConfig ReadConfigFromInputs()
    {
        var cfg = _config.Clone();
        cfg.IntegratorId = CmbIntegrator.SelectedItem?.ToString() ?? cfg.IntegratorId;
        cfg.ForceCalcId = CmbForceCalc.SelectedItem?.ToString() ?? cfg.ForceCalcId;
        cfg.StepSizeDt = ParseDouble(TxtDt.Text, "Bước thời gian Δt");
        cfg.SofteningEps = ParseDouble(TxtEps.Text, "Làm mềm ε_soft");
        cfg.BarnesHutTheta = ParseDouble(TxtTheta.Text, "Góc mở θ");
        cfg.MaxSteps = ParseInt(TxtMaxSteps.Text, "Số bước tối đa N_max");
        cfg.GravityG = ParseDouble(TxtGravityG.Text, "Hằng số G");
        cfg.RandomSeed = ParseInt(TxtSeed.Text, "PRNG Seed");
        cfg.EnableCollisions = ChkCollisions?.IsChecked == true;
        cfg.Validate();
        return cfg;
    }

    private void RebuildFocusButtons(SimulationModel model)
    {
        FocusBarPanel.Children.Clear();
        FocusBarPanel.Children.Add(new TextBlock
        {
            Text = "Focus 3D:",
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = new SolidColorBrush(Color.FromRgb(166, 157, 196)),
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 8, 0),
        });

        var freeBtn = new Button { Content = "Toàn hệ", Style = (Style)FindResource("FocusChip") };
        freeBtn.Click += (_, _) => _viewer3D.FocusBody(null);
        FocusBarPanel.Children.Add(freeBtn);

        if (model.Bodies.Count <= 20)
        {
            foreach (var b in model.Bodies)
            {
                string id = b.Id;
                var btn = new Button { Content = b.Name, Style = (Style)FindResource("FocusChip") };
                btn.Click += (_, _) => _viewer3D.FocusBody(id);
                FocusBarPanel.Children.Add(btn);
            }
        }
    }

    private void PushViewerOptions()
    {
        _viewer3D.PushViewerOptions(
            ChkLogScale?.IsChecked == true,
            ChkTrails?.IsChecked == true,
            ChkOrbitGuides?.IsChecked == true,
            ChkLabels?.IsChecked == true,
            ChkVelocity?.IsChecked == true,
            ChkOctree?.IsChecked == true,
            ChkAsteroidBelt?.IsChecked == true);
    }

    // =========================================================================
    // ISimulationObserver (CORE -> UI)
    // =========================================================================
    public void OnStepCompleted(SimulationModel model, EnergySnapshot snapshot)
    {
        if (_runner is null) return;
        bool isSingleStep = _runCts is null;
        var collisions = _runner.LastCollisions;
        bool hasCollisions = collisions.Count > 0;

        if (isSingleStep || hasCollisions || model.Bodies.Count <= 25 || snapshot.StepIndex % 2 == 0)
            _plots.RecordPoint(model, snapshot);

        long now = Environment.TickCount64;
        if (!isSingleStep && !hasCollisions && now - _lastUiUpdateTick < 24)
            return;

        _lastUiUpdateTick = now;

        object? posPayload = hasCollisions
            ? null
            : _viewer3D.CapturePositionFramePayload(model, _runner.CurrentIntegrator.ForceCalculator);
        double relDrift = snapshot.RelativeDrift(model.InitialTotalEnergy);
        string solverName = _runner.CurrentIntegrator.Name;

        Dispatcher.BeginInvoke(() =>
        {
            if (hasCollisions)
            {
                RebuildFocusButtons(model);
                _viewer3D.PushFullScene(_runner, resetTrails: false, collisions);
                var first = collisions[0];
                SetWarnAlert($"💥 Va chạm hợp nhất: '{first.SurvivorName}' hấp thụ '{first.AbsorbedName}' (m={first.MergedMassSolar:E3} M☉).");
            }
            else if (posPayload is not null)
            {
                _viewer3D.PushPositionFrame(posPayload);
            }

            _plots.RefreshActiveLiveTab(solverName);

            if (isSingleStep || hasCollisions || snapshot.StepIndex % 25 == 0)
                AddTelemetryRow($"Bước {snapshot.StepIndex}", snapshot);

            if (!hasCollisions && relDrift > 0.01 && !_warnedHighDrift)
            {
                _warnedHighDrift = true;
                SetWarnAlert($"⚠ Cảnh báo: Độ lệch cơ năng đạt {relDrift:E2} (>1%) — hãy giảm Δt hoặc đổi sang Verlet/Yoshida4/RK4/RKF45.");
            }
            UpdateStatusBar();
        });
    }

    public void OnReset(SimulationModel model)
    {
        var snap = model.ComputeSnapshot(0.0);
        Dispatcher.BeginInvoke(() =>
        {
            _warnedHighDrift = false;
            _plots.ResetSeries();
            _telemetryRows.Clear();
            _plots.RecordPoint(model, snap);
            AddTelemetryRow("[Reset t=0]", snap);
            string solverName = _runner?.CurrentIntegrator.Name ?? "Solver";
            _plots.RefreshEnergy(solverName);
            _plots.RefreshAngMom(solverName);
            RebuildFocusButtons(model);
            _viewer3D.PushFullScene(_runner, resetTrails: true);
            UpdateStatusBar();
        });
    }

    public void OnFault(NBodySimulationException exception)
    {
        Dispatcher.BeginInvoke(() =>
        {
            StopBackgroundRun();
            ShowErrorAlert($"[{exception.ErrorCode}] {exception.Message}");
        });
    }

    // =========================================================================
    // BUTTON & CONTROL HANDLERS
    // =========================================================================
    private void CmbPreset_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializingUi) return;
        if (CmbPreset.SelectedItem is PresetDescriptor pd)
        {
            try { LoadPresetFromPath(pd.FilePath); }
            catch (NBodySimulationException ex) { ShowErrorAlert($"[{ex.ErrorCode}] {ex.Message}"); }
        }
    }

    private void SolverSelection_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializingUi || _runner is null) return;
        try
        {
            _config = ReadConfigFromInputs();
            IIntegrator newSolver = _solverFactory.CreateIntegrator(_config);
            _runner.SetIntegrator(newSolver);
            SetOkAlert($"✓ Hoán đổi Runtime sang: {newSolver.Name} × {newSolver.ForceCalculator.Name}");
            UpdateStatusBar();
        }
        catch (NBodySimulationException ex)
        {
            ShowErrorAlert($"[{ex.ErrorCode}] {ex.Message}");
        }
    }

    private void BtnApplyParams_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _config = ReadConfigFromInputs();
            if (CmbPreset.SelectedItem is PresetDescriptor pd)
            {
                StopBackgroundRun();
                _runner?.Unsubscribe(this);
                _runner?.Unsubscribe(_csvExporter);
                _config.ExperimentName = pd.DisplayName;
                SimulationModel model = _presetRepository.LoadPreset(pd.FilePath, _config);
                SetupRunnerWithModel(model);
                SetOkAlert($"✓ Đã áp dụng tham số mới (Δt={_config.StepSizeDt} yr, ε={_config.SofteningEps} AU, Seed={_config.RandomSeed}).");
            }
        }
        catch (NBodySimulationException ex)
        {
            ShowErrorAlert($"[{ex.ErrorCode}] {ex.Message}");
        }
    }

    private void BtnGenerateCluster_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            StopBackgroundRun();
            _config = ReadConfigFromInputs();
            int n = ParseInt(TxtPlummerN.Text, "Số thiên thể Plummer N");
            _config.ExperimentName = $"PlummerCluster_N{n}_Seed{_config.RandomSeed}";

            _runner?.Unsubscribe(this);
            _runner?.Unsubscribe(_csvExporter);
            var model = PlummerClusterGenerator.GenerateCluster(n, _config);
            SetupRunnerWithModel(model);
            SetOkAlert($"✓ Đã sinh cụm Plummer N={n} tái lập theo Seed={_config.RandomSeed}.");
        }
        catch (NBodySimulationException ex)
        {
            ShowErrorAlert($"[{ex.ErrorCode}] {ex.Message}");
        }
    }

    private void BtnPlay_Click(object sender, RoutedEventArgs e)
    {
        if (_runner is null || _runCts is not null) return;
        try
        {
            _config = ReadConfigFromInputs();
            _runner.Model.Config.StepSizeDt = _config.StepSizeDt;
            _runner.Model.Config.MaxSteps = _config.MaxSteps;
            _runner.Model.Config.EnableCollisions = _config.EnableCollisions;
            _runCts = new CancellationTokenSource();
            var ct = _runCts.Token;

            SetRunningUiState(true);
            SetOkAlert($"▶ Đang mô phỏng: {_runner.CurrentIntegrator.Name} × {_runner.CurrentIntegrator.ForceCalculator.Name}");
            _ = Task.Run(async () =>
            {
                try
                {
                    await _runner.RunAsync(_config.MaxSteps, () => _stepDelayMs, () => _stepsPerBatch, ct);
                }
                catch (OperationCanceledException)
                {
                    _ = Dispatcher.BeginInvoke(() => SetOkAlert("⏸ Đã tạm dừng mô phỏng an toàn."));
                }
                catch (NBodySimulationException ex)
                {
                    _ = Dispatcher.BeginInvoke(() => ShowErrorAlert($"[{ex.ErrorCode}] {ex.Message}"));
                }
                catch (Exception ex)
                {
                    _ = Dispatcher.BeginInvoke(() => ShowErrorAlert($"Lỗi luồng mô phỏng: {ex.Message}"));
                }
                finally
                {
                    _ = Dispatcher.BeginInvoke(() =>
                    {
                        _runCts = null;
                        SetRunningUiState(false);
                        _plots.RefreshActiveLiveTab(_runner.CurrentIntegrator.Name);
                        UpdateStatusBar();
                    });
                }
            }, ct);
        }
        catch (NBodySimulationException ex)
        {
            ShowErrorAlert($"[{ex.ErrorCode}] {ex.Message}");
        }
    }

    private void BtnPause_Click(object sender, RoutedEventArgs e)
    {
        StopBackgroundRun();
        SetOkAlert("⏸ Đã tạm dừng mô phỏng. Có thể nhấn Step để chạy từng bước.");
    }

    private void BtnStep_Click(object sender, RoutedEventArgs e)
    {
        if (_runner is null) return;
        StopBackgroundRun();
        try
        {
            _config = ReadConfigFromInputs();
            _runner.Model.Config.StepSizeDt = _config.StepSizeDt;
            _runner.Model.Config.EnableCollisions = _config.EnableCollisions;
            var snap = _runner.StepOnce();
            SetOkAlert($"⏭ Step k={snap.StepIndex} | t={snap.Time:F4} yr | |ΔE/E₀|={snap.RelativeDrift(_runner.Model.InitialTotalEnergy):E3}");
        }
        catch (NBodySimulationException ex)
        {
            ShowErrorAlert($"[{ex.ErrorCode}] {ex.Message}");
        }
    }

    private void BtnReset_Click(object sender, RoutedEventArgs e)
    {
        if (_runner is null) return;
        StopBackgroundRun();
        _runner.Reset();
        SetOkAlert("↺ Đã đặt lại trạng thái t = 0 chuẩn điều kiện đầu.");
    }

    private void BtnReverseTime_Click(object sender, RoutedEventArgs e)
    {
        if (_runner is null) return;
        StopBackgroundRun();
        _runner.ReverseVelocities();
        _viewer3D.PushFullScene(_runner, resetTrails: false);
        UpdateStatusBar();
        SetOkAlert("⇄ Đã đảo chiều toàn bộ vận tốc (v → -v). Nhấn Chạy để kiểm chứng tính thuận nghịch thời gian!");
    }

    private void BtnAddBody_Click(object sender, RoutedEventArgs e)
    {
        if (_runner is null) return;
        StopBackgroundRun();
        var dlg = new AddBodyDialog { Owner = this };
        if (dlg.ShowDialog() == true && dlg.CreatedBody is { } body)
        {
            try
            {
                _runner.AddBody(body);
                _csvExporter.CaptureInitial(_runner.Model);
                RebuildFocusButtons(_runner.Model);
                _viewer3D.PushFullScene(_runner, resetTrails: false);
                _viewer3D.FocusBody(body.Id);
                UpdateStatusBar();
                SetOkAlert($"✓ Đã thêm '{body.Name}' vào mô phỏng (N = {_runner.Model.Bodies.Count}).");
            }
            catch (NBodySimulationException ex)
            {
                ShowErrorAlert($"[{ex.ErrorCode}] {ex.Message}");
            }
        }
    }

    private void BtnEditBodies_Click(object sender, RoutedEventArgs e)
    {
        if (_runner is null) return;
        StopBackgroundRun();
        var dlg = new EditBodyDialog(_runner) { Owner = this };
        dlg.ShowDialog();
        if (dlg.HasChanges)
        {
            _csvExporter.CaptureInitial(_runner.Model);
            RebuildFocusButtons(_runner.Model);
            _viewer3D.PushFullScene(_runner, resetTrails: false);
            UpdateStatusBar();
            SetOkAlert($"✓ Đã đồng bộ chỉnh sửa thiên thể (N = {_runner.Model.Bodies.Count}).");
        }
    }

    private void BtnSavePreset_Click(object sender, RoutedEventArgs e)
    {
        if (_runner is null) return;
        try
        {
            string presetsDir = Path.Combine(_baseDir, "data", "presets");
            Directory.CreateDirectory(presetsDir);
            string fileName = $"custom_{DateTime.Now:yyyyMMdd_HHmmss}.json";
            string filePath = Path.Combine(presetsDir, fileName);
            string displayName = $"[Custom] {_config.ExperimentName} (N={_runner.Model.Bodies.Count})";

            _presetRepository.SavePreset(
                _runner.Model,
                filePath,
                displayName,
                "Tùy chỉnh Sandbox",
                $"Lưu trực tiếp từ Workbench lúc {DateTime.Now:HH:mm:ss}.");

            _isInitializingUi = true;
            var presets = _presetRepository.ListPresets(presetsDir);
            CmbPreset.ItemsSource = presets;
            var savedItem = presets.FirstOrDefault(p =>
                string.Equals(Path.GetFullPath(p.FilePath), Path.GetFullPath(filePath), StringComparison.OrdinalIgnoreCase));
            if (savedItem is not null)
                CmbPreset.SelectedItem = savedItem;
            _isInitializingUi = false;

            SetOkAlert($"💾 Đã lưu kịch bản mới: data/presets/{fileName}");
        }
        catch (Exception ex)
        {
            ShowErrorAlert($"Lỗi lưu Preset: {ex.Message}");
        }
    }

    private void BtnOpenOutputs_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string outDir = Path.Combine(_baseDir, "outputs");
            Directory.CreateDirectory(outDir);
            Process.Start(new ProcessStartInfo("explorer.exe", outDir) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowErrorAlert($"Không mở được thư mục outputs: {ex.Message}");
        }
    }

    private void BtnCam3D_Click(object sender, RoutedEventArgs e) => _viewer3D.SetCameraView("3d");
    private void BtnCamTop_Click(object sender, RoutedEventArgs e) => _viewer3D.SetCameraView("top");
    private void BtnCamSide_Click(object sender, RoutedEventArgs e) => _viewer3D.SetCameraView("side");

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBox) return;

        if (e.Key == Key.Space)
        {
            if (_runCts is not null) BtnPause_Click(sender, e);
            else BtnPlay_Click(sender, e);
            e.Handled = true;
        }
        else if (e.Key == Key.Right)
        {
            BtnStep_Click(sender, e);
            e.Handled = true;
        }
        else if (e.Key == Key.R)
        {
            BtnReset_Click(sender, e);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            _viewer3D.FocusBody(null);
            e.Handled = true;
        }
    }

    private void SldSpeed_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TxtSpeedVal is null) return;
        int val = (int)Math.Round(e.NewValue);
        TxtSpeedVal.Text = $"{val}x";
        if (val <= 20)
        {
            _stepDelayMs = Math.Max(0, 32 - val * 2);
            _stepsPerBatch = 1;
        }
        else
        {
            _stepDelayMs = 0;
            _stepsPerBatch = 1 + (val - 20) / 3;
        }
    }

    private void ViewOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializingUi) return;
        PushViewerOptions();
    }

    private void CollisionOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializingUi || _runner is null) return;
        bool enabled = ChkCollisions?.IsChecked == true;
        _config.EnableCollisions = enabled;
        _runner.Model.Config.EnableCollisions = enabled;
        SetOkAlert(enabled
            ? "💥 Đã BẬT cơ chế Va chạm & Hợp nhất thiên thể (bảo toàn động lượng)."
            : "✓ Đã TẮT va chạm hợp nhất.");
    }

    private void ChartsTab_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializingUi) return;
        _plots.RefreshActiveLiveTab(_runner?.CurrentIntegrator.Name ?? "Solver");
    }

    // =========================================================================
    // MULTI-SOLVER COMPARISON & EMPIRICAL CONVERGENCE + BENCHMARK
    // =========================================================================
    private async void BtnCompareSolvers_Click(object sender, RoutedEventArgs e)
    {
        if (_runner is null) return;
        StopBackgroundRun();
        SetBusyUiState(true);
        try
        {
            var baseModel = _runner.Model;
            var cfgBase = ReadConfigFromInputs();
            int steps = Math.Min(1500, Math.Max(200, cfgBase.MaxSteps));
            string fcId = cfgBase.ForceCalcId;
            string[] ids = ["ExplicitEuler", "VelocityVerlet", "Yoshida4", "RK4", "RKF45"];
            string[] colors = ["#F97316", "#2DD4BF", "#A78BFA", "#60A5FA", "#F472B6"];

            SetOkAlert($"⚡ Đang chạy đối chứng song song 5 bộ giải ({steps} bước)...");
            ChartsTab.SelectedIndex = 0;

            var results = await Task.Run(() =>
            {
                var list = new List<(string Name, double[] T, double[] LogE, double TotalMs, double MaxDrift, double FinalE, string Color)>();
                for (int idx = 0; idx < ids.Length; idx++)
                {
                    var cfg = cfgBase.Clone();
                    cfg.IntegratorId = ids[idx];
                    cfg.ForceCalcId = fcId;
                    var model = new SimulationModel(baseModel.Bodies, cfg);
                    var solver = _solverFactory.CreateIntegrator(cfg);

                    var ts = new double[steps];
                    var logEs = new double[steps];
                    double maxDrift = 0.0;
                    var sw = Stopwatch.StartNew();
                    for (int k = 0; k < steps; k++)
                    {
                        solver.Step(model, cfg.StepSizeDt);
                        var snap = model.ComputeSnapshot(0.0);
                        double d = Math.Max(1e-16, snap.RelativeDrift(model.InitialTotalEnergy));
                        if (d > maxDrift) maxDrift = d;
                        ts[k] = snap.Time;
                        logEs[k] = Math.Log10(d);
                    }
                    sw.Stop();
                    list.Add((solver.Name, ts, logEs, sw.Elapsed.TotalMilliseconds, maxDrift, model.ComputeSnapshot(0.0).TotalEnergy(), colors[idx]));
                }
                return list;
            });

            _plots.RenderSolverComparison(steps, cfgBase.StepSizeDt,
                results.Select(r => (r.Name, r.T, r.LogE, r.Color)).ToList());

            _telemetryRows.Clear();
            foreach (var r in results)
            {
                _telemetryRows.Add(new TelemetryDisplayRow(
                    r.Name,
                    $"{steps * cfgBase.StepSizeDt:F2}",
                    $"{r.FinalE:F5}",
                    $"{r.MaxDrift:E2}",
                    $"{r.TotalMs:F1} ms"));
            }

            SetOkAlert("✓ Hoàn tất so sánh Euler vs Verlet vs Yoshida4 vs RK4 vs RKF45.");
        }
        catch (Exception ex)
        {
            ShowErrorAlert($"Lỗi khi so sánh phương pháp: {ex.Message}");
        }
        finally
        {
            SetBusyUiState(false);
        }
    }

    private async void BtnRunBenchmark_Click(object sender, RoutedEventArgs e)
    {
        StopBackgroundRun();
        SetBusyUiState(true);
        SetOkAlert("📊 Đang chạy kiểm chứng Hội tụ O(hᵖ) (4 PP) & Benchmark 4 cỡ N={100,500,1500,2500}...");

        try
        {
            var data = await Task.Run(() =>
            {
                double[] dts = [0.008, 0.004, 0.002, 0.001];
                string[] solvers = ["ExplicitEuler", "VelocityVerlet", "Yoshida4", "RK4"];
                string[] colors = ["#F97316", "#2DD4BF", "#A78BFA", "#60A5FA"];
                var conv = new List<(string Label, double[] LogH, double[] LogErr, double Slope, string ColorHex)>();

                for (int s = 0; s < solvers.Length; s++)
                {
                    var lh = new double[dts.Length];
                    var le = new double[dts.Length];
                    for (int i = 0; i < dts.Length; i++)
                    {
                        var (err, _) = _benchmarkRunner.MeasureCircularTwoBodyError(solvers[s], dts[i], 1.0);
                        lh[i] = Math.Log10(dts[i]);
                        le[i] = Math.Log10(Math.Max(1e-15, err));
                    }
                    double slope = BenchmarkResult.ComputeConvergenceOrderP(Math.Pow(10, le[2]), Math.Pow(10, le[3]));
                    conv.Add((solvers[s], lh, le, slope, colors[s]));
                }

                int[] sizes = [100, 500, 1500, 2500];
                var directMs = new double[sizes.Length];
                var bhMs = new double[sizes.Length];
                var benchResults = new List<BenchmarkResult>();

                for (int i = 0; i < sizes.Length; i++)
                {
                    var cfg = new SimulationConfig { StepSizeDt = 0.004, SofteningEps = 0.12, BarnesHutTheta = 0.70, RandomSeed = 20260409 };
                    var cluster = PlummerClusterGenerator.GenerateCluster(sizes[i], cfg);
                    int steps = sizes[i] >= 1500 ? 3 : 8;

                    var rDirect = _benchmarkRunner.RunSingleBenchmark(cluster, "VelocityVerlet", "DirectSum", steps);
                    var rBh = _benchmarkRunner.RunSingleBenchmark(cluster, "VelocityVerlet", "BarnesHut", steps);
                    directMs[i] = rDirect.MsPerStep;
                    bhMs[i] = rBh.MsPerStep;
                    benchResults.Add(rDirect);
                    benchResults.Add(rBh);
                }

                return (conv, sizes: sizes.Select(n => (double)n).ToArray(), directMs, bhMs, benchResults);
            });

            _plots.RenderConvergenceAndBenchmark(data.conv, data.sizes, data.directMs, data.bhMs);

            _telemetryRows.Clear();
            foreach (var br in data.benchResults)
            {
                _telemetryRows.Add(new TelemetryDisplayRow(
                    $"{br.ForceCalculatorName} (N={br.BodyCount})",
                    $"{br.Steps} bước",
                    "Plummer",
                    $"{br.MaxRelativeEnergyDrift:E2}",
                    $"{br.MsPerStep:F2} ms"));
            }

            SetOkAlert("✓ Hoàn tất kiểm chứng bậc hội tụ (4 PP) & Benchmark 4 cỡ N.");
        }
        catch (Exception ex)
        {
            ShowErrorAlert($"Lỗi chạy Benchmark: {ex.Message}");
        }
        finally
        {
            SetBusyUiState(false);
        }
    }

    private async void BtnExportAll_Click(object sender, RoutedEventArgs e)
    {
        if (_runner is null) return;
        try
        {
            string outDir = Path.Combine(_baseDir, "outputs");
            Directory.CreateDirectory(outDir);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");

            _csvExporter.ExportToCsv(Path.Combine(outDir, $"nbody_{stamp}.csv"));
            _plots.ExportAllChartsPng(outDir, stamp, _runner.CurrentIntegrator.Name);
            _presetRepository.SaveConfig(_config, Path.Combine(outDir, $"config_{stamp}.json"));
            await _viewer3D.CaptureScreenshotAsync(Path.Combine(outDir, $"scene3d_{stamp}.png"));

            SetOkAlert($"✓ Đã xuất đủ CSV, 4 ảnh đồ thị PNG, ảnh 3D & JSON vào: outputs/");
            TxtSyncInfo.Text = $"Đã xuất: nbody_{stamp}.csv";
        }
        catch (Exception ex)
        {
            ShowErrorAlert($"Lỗi xuất kết quả: {ex.Message}");
        }
    }

    // =========================================================================
    // HELPERS
    // =========================================================================
    private void StopBackgroundRun()
    {
        if (_runCts is not null)
        {
            _runCts.Cancel();
            _runCts = null;
        }
        SetRunningUiState(false);
    }

    private void SetRunningUiState(bool isRunning)
    {
        BtnPlay.IsEnabled = !isRunning;
        BtnPause.IsEnabled = isRunning;
    }

    private void SetBusyUiState(bool isBusy)
    {
        BtnCompareSolvers.IsEnabled = !isBusy;
        BtnRunBenchmark.IsEnabled = !isBusy;
        BtnPlay.IsEnabled = !isBusy;
        BtnStep.IsEnabled = !isBusy;
        BtnAddBody.IsEnabled = !isBusy;
        BtnEditBodies.IsEnabled = !isBusy;
    }

    private void AddTelemetryRow(string label, EnergySnapshot snap)
    {
        if (_runner is null) return;
        _telemetryRows.Insert(0, new TelemetryDisplayRow(
            label,
            $"{snap.Time:F3}",
            $"{snap.TotalEnergy():F5}",
            $"{snap.RelativeDrift(_runner.Model.InitialTotalEnergy):E2}",
            $"{snap.StepElapsedMs:F3}"));

        while (_telemetryRows.Count > 120)
            _telemetryRows.RemoveAt(_telemetryRows.Count - 1);

        TxtSyncInfo.Text = $"CSV Synced ({_csvExporter.RowCount} dòng)";
    }

    private void UpdateStatusBar()
    {
        if (_runner is null) return;
        var m = _runner.Model;
        TxtStatusLeft.Text =
            $"t = {m.CurrentTime:F4} yr | Bước k = {m.StepCount} | N = {m.Bodies.Count} | Solver: {_runner.CurrentIntegrator.Name} × {_runner.CurrentIntegrator.ForceCalculator.Name}";
    }

    private void SetOkAlert(string msg)
    {
        StatusAlertBox.Background = new SolidColorBrush(Color.FromRgb(26, 20, 56));
        StatusAlertBox.BorderBrush = new SolidColorBrush(Color.FromRgb(139, 92, 246));
        TxtAlertMessage.Foreground = new SolidColorBrush(Color.FromRgb(221, 214, 254));
        TxtAlertMessage.Text = msg;
    }

    private void SetWarnAlert(string msg)
    {
        StatusAlertBox.Background = new SolidColorBrush(Color.FromRgb(69, 26, 3));
        StatusAlertBox.BorderBrush = new SolidColorBrush(Color.FromRgb(245, 158, 11));
        TxtAlertMessage.Foreground = new SolidColorBrush(Color.FromRgb(253, 230, 138));
        TxtAlertMessage.Text = msg;
    }

    private void ShowErrorAlert(string msg)
    {
        StatusAlertBox.Background = new SolidColorBrush(Color.FromRgb(69, 10, 10));
        StatusAlertBox.BorderBrush = new SolidColorBrush(Color.FromRgb(239, 68, 68));
        TxtAlertMessage.Foreground = new SolidColorBrush(Color.FromRgb(254, 202, 202));
        TxtAlertMessage.Text = $"✗ {msg}";
    }

    private static double ParseDouble(string text, string fieldName)
    {
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
            throw new OutOfDomainParameterException(fieldName, $"Giá trị '{text}' của '{fieldName}' không phải số hợp lệ.");
        return val;
    }

    private static int ParseInt(string text, string fieldName)
    {
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int val))
            throw new OutOfDomainParameterException(fieldName, $"Giá trị '{text}' của '{fieldName}' phải là số nguyên.");
        return val;
    }

    public sealed record TelemetryDisplayRow(
        string Label,
        string TimeText,
        string EnergyText,
        string DriftText,
        string MsText);
}
