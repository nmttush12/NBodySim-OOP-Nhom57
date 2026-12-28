using System.IO;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using NBodySim.Core.Domain;
using NBodySim.Core.Forces;
using NBodySim.Core.Interfaces;
using NBodySim.Core.Runner;

namespace NBodySim.UI.Services;

/// <summary>
/// Cầu nối giao tiếp an toàn luồng giữa WPF Core Runner và cảnh Three.js 3D trong WebView2 (nguyên lý SRP).
/// </summary>
public sealed class WebView3DBridge
{
    private readonly WebView2 _webView;
    private bool _ready;
    private volatile bool _showOctree;

    public bool IsReady => _ready;

    public WebView3DBridge(WebView2 webView)
    {
        _webView = webView;
    }

    public async Task InitializeAsync(string baseDir, Action onNavigationCompleted)
    {
        await _webView.EnsureCoreWebView2Async();
        string webFolder = Path.Combine(baseDir, "Assets", "web");
        _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
            "nbodysim.local",
            webFolder,
            CoreWebView2HostResourceAccessKind.Allow);

        _webView.NavigationCompleted += (_, _) =>
        {
            _ready = true;
            onNavigationCompleted();
        };
        _webView.Source = new Uri("https://nbodysim.local/index.html");
    }

    public void FocusBody(string? bodyId)
        => PostMessage(new { type = "focusBody", id = bodyId });

    public void SetCameraView(string mode)
        => PostMessage(new { type = "setCameraView", mode });

    public void PushViewerOptions(
        bool useLogScale,
        bool showTrails,
        bool showOrbitGuides,
        bool showLabels,
        bool showVelocity,
        bool showOctree,
        bool showAsteroidBelt)
    {
        _showOctree = showOctree;
        PostMessage(new
        {
            type = "setOptions",
            opts = new
            {
                useLogScale,
                showTrails,
                showOrbitGuides,
                showLabels,
                showVelocity,
                showOctree,
                showAsteroidBelt,
            },
        });
    }

    public void PushFullScene(
        SimulationRunner? runner,
        bool resetTrails,
        IReadOnlyList<CollisionEvent>? collisions = null)
    {
        if (!_ready || runner is null) return;
        var model = runner.Model;

        if (resetTrails)
            PostMessage(new { type = "resetTrails" });

        bool computeOrbitals = model.Bodies.Count <= 25;
        var payload = new
        {
            sceneName = model.Config.ExperimentName,
            step = model.StepCount,
            time = model.CurrentTime,
            bodies = model.Bodies.Select(b => new
            {
                id = b.Id,
                name = b.Name,
                kind = b.BodyKind(),
                mass = b.Mass.SolarMasses,
                pos = new[] { b.Position.X, b.Position.Y, b.Position.Z },
                vel = new[] { b.Velocity.X, b.Velocity.Y, b.Velocity.Z },
                orbital = BuildOrbitalDto(model, b.Id, computeOrbitals),
                radius = b.VisualRadius,
                color = b.ColorHex,
                hasRings = b is Planet p && p.HasRings,
                texture = b is Planet pl ? pl.TextureKey : "sun",
            }),
            octree = BuildOctreePayload(runner.CurrentIntegrator.ForceCalculator),
            collisions = MapCollisions(collisions),
        };

        PostMessage(new { type = "initScene", payload });
    }

    public object CapturePositionFramePayload(
        SimulationModel model,
        IForceCalculator forceCalc,
        IReadOnlyList<CollisionEvent>? collisions = null)
    {
        int n = model.Bodies.Count;
        bool computeOrbitals = n <= 25;
        var positions = new double[n][];
        var velocities = new double[n][];
        var orbitals = new object?[n];

        for (int i = 0; i < n; i++)
        {
            var b = model.Bodies[i];
            positions[i] = [b.Position.X, b.Position.Y, b.Position.Z];
            velocities[i] = [b.Velocity.X, b.Velocity.Y, b.Velocity.Z];
            orbitals[i] = BuildOrbitalDto(model, b.Id, computeOrbitals);
        }

        return new
        {
            step = model.StepCount,
            time = model.CurrentTime,
            positions,
            velocities,
            orbitals,
            octree = BuildOctreePayload(forceCalc),
            collisions = MapCollisions(collisions),
        };
    }

    public void PushPositionFrame(object positionPayload)
        => PostMessage(new { type = "updatePositions", payload = positionPayload });

    public async Task CaptureScreenshotAsync(string pngPath)
    {
        if (!_ready || _webView.CoreWebView2 is null) return;
        await using var fs = File.Create(pngPath);
        await _webView.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);
    }

    private object? BuildOctreePayload(IForceCalculator forceCalc)
    {
        if (!_showOctree || forceCalc is not BarnesHutForceCalculator bh)
            return null;

        return bh.LastOctreeBoxes.Select(box => new
        {
            center = new[] { box.Center.X, box.Center.Y, box.Center.Z },
            half = box.HalfSize,
        }).ToArray();
    }

    private static object? BuildOrbitalDto(SimulationModel model, string bodyId, bool computeOrbitals)
    {
        if (!computeOrbitals || !model.TryComputeOrbitalElements(bodyId, out var oe, out string? primaryId, out double mu))
            return null;

        double? a = double.IsFinite(oe.SemiMajorAxisAu) && oe.SemiMajorAxisAu > 0 ? oe.SemiMajorAxisAu : null;
        double? period = a.HasValue ? oe.OrbitalPeriodYears(mu) : null;

        double? relDist = null;
        double? relVel = null;
        if (!string.IsNullOrEmpty(primaryId))
        {
            var body = model.Bodies.FirstOrDefault(x => string.Equals(x.Id, bodyId, StringComparison.OrdinalIgnoreCase));
            var parent = model.Bodies.FirstOrDefault(x => string.Equals(x.Id, primaryId, StringComparison.OrdinalIgnoreCase));
            if (body is not null && parent is not null)
            {
                relDist = (body.Position - parent.Position).Norm();
                relVel = (body.Velocity - parent.Velocity).Norm();
            }
        }

        return new
        {
            parentId = primaryId,
            a,
            e = oe.Eccentricity,
            period,
            relDist,
            relVel,
        };
    }

    private static object[]? MapCollisions(IReadOnlyList<CollisionEvent>? collisions)
    {
        if (collisions is null || collisions.Count == 0)
            return null;

        return collisions.Select(c => new
        {
            position = new[] { c.Position.X, c.Position.Y, c.Position.Z },
            survivor = c.SurvivorName,
            absorbed = c.AbsorbedName,
        }).ToArray<object>();
    }

    private void PostMessage(object message)
    {
        if (!_ready || _webView.CoreWebView2 is null) return;
        string json = JsonSerializer.Serialize(message);
        _webView.CoreWebView2.PostWebMessageAsJson(json);
    }
}
