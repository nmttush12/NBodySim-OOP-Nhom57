using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NBodySim.Core.Domain;
using NBodySim.Core.Exceptions;
using NBodySim.Core.Runner;

namespace NBodySim.UI;

public partial class EditBodyDialog : Window
{
    private readonly SimulationRunner _runner;
    public bool HasChanges { get; private set; }

    public EditBodyDialog(SimulationRunner runner)
    {
        InitializeComponent();
        _runner = runner;
        ReloadBodyList();
    }

    private void ReloadBodyList(string? selectId = null)
    {
        var items = _runner.Model.Bodies.ToList();
        CmbBody.ItemsSource = items;
        if (items.Count == 0) return;

        var match = selectId is not null
            ? items.FirstOrDefault(b => string.Equals(b.Id, selectId, StringComparison.OrdinalIgnoreCase))
            : null;
        CmbBody.SelectedItem = match ?? items[0];
    }

    private void CmbBody_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CmbBody.SelectedItem is not CelestialBody b) return;
        TxtMass.Text = b.Mass.SolarMasses.ToString("G10", CultureInfo.InvariantCulture);
        TxtPosX.Text = b.Position.X.ToString("G8", CultureInfo.InvariantCulture);
        TxtPosY.Text = b.Position.Y.ToString("G8", CultureInfo.InvariantCulture);
        TxtPosZ.Text = b.Position.Z.ToString("G8", CultureInfo.InvariantCulture);
        TxtVelX.Text = b.Velocity.X.ToString("G8", CultureInfo.InvariantCulture);
        TxtVelY.Text = b.Velocity.Y.ToString("G8", CultureInfo.InvariantCulture);
        TxtVelZ.Text = b.Velocity.Z.ToString("G8", CultureInfo.InvariantCulture);
    }

    private void BtnMassDouble_Click(object sender, RoutedEventArgs e) => ScaleField(TxtMass, 2.0);
    private void BtnMassHalf_Click(object sender, RoutedEventArgs e) => ScaleField(TxtMass, 0.5);

    private void BtnVelSlow_Click(object sender, RoutedEventArgs e)
    {
        ScaleField(TxtVelX, 0.7);
        ScaleField(TxtVelY, 0.7);
        ScaleField(TxtVelZ, 0.7);
    }

    private void BtnVelFast_Click(object sender, RoutedEventArgs e)
    {
        ScaleField(TxtVelX, 1.35);
        ScaleField(TxtVelY, 1.35);
        ScaleField(TxtVelZ, 1.35);
    }

    private static void ScaleField(TextBox tb, double factor)
    {
        if (double.TryParse(tb.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
            tb.Text = (val * factor).ToString("G10", CultureInfo.InvariantCulture);
    }

    private void BtnApply_Click(object sender, RoutedEventArgs e)
    {
        if (CmbBody.SelectedItem is not CelestialBody b) return;
        try
        {
            var m = new Mass(ParseDouble(TxtMass.Text, "Khối lượng"));
            var pos = new Vector3D(
                ParseDouble(TxtPosX.Text, "X"),
                ParseDouble(TxtPosY.Text, "Y"),
                ParseDouble(TxtPosZ.Text, "Z"));
            var vel = new Vector3D(
                ParseDouble(TxtVelX.Text, "Vx"),
                ParseDouble(TxtVelY.Text, "Vy"),
                ParseDouble(TxtVelZ.Text, "Vz"));

            _runner.UpdateBodyProperties(b.Id, m, pos, vel);
            HasChanges = true;
            ReloadBodyList(b.Id);
            SetStatus($"✓ Đã cập nhật thông số '{b.Name}'.", false);
        }
        catch (NBodySimulationException ex)
        {
            SetStatus($"✗ {ex.Message}", true);
        }
    }

    private void BtnDelete_Click(object sender, RoutedEventArgs e)
    {
        if (CmbBody.SelectedItem is not CelestialBody b) return;
        try
        {
            string removedName = b.Name;
            if (_runner.RemoveBody(b.Id))
            {
                HasChanges = true;
                ReloadBodyList();
                SetStatus($"✓ Đã xóa '{removedName}' (còn {_runner.Model.Bodies.Count} thiên thể).", false);
            }
        }
        catch (NBodySimulationException ex)
        {
            SetStatus($"✗ {ex.Message}", true);
        }
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = HasChanges;
        Close();
    }

    private void SetStatus(string msg, bool isError)
    {
        TxtStatus.Foreground = new SolidColorBrush(isError
            ? Color.FromRgb(252, 165, 165)
            : Color.FromRgb(134, 239, 172));
        TxtStatus.Text = msg;
    }

    private static double ParseDouble(string text, string fieldName)
    {
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
            throw new OutOfDomainParameterException(fieldName, $"Giá trị '{text}' của '{fieldName}' không hợp lệ.");
        return val;
    }
}
