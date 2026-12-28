using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using NBodySim.Core.Domain;
using NBodySim.Core.Exceptions;

namespace NBodySim.UI;

public partial class AddBodyDialog : Window
{
    public CelestialBody? CreatedBody { get; private set; }

    public AddBodyDialog()
    {
        InitializeComponent();
    }

    private void BtnTemplateComet_Click(object sender, RoutedEventArgs e)
    {
        TxtName.Text = "Sao chổi Halley";
        CmbKind.SelectedIndex = 0;
        TxtMass.Text = "1e-12";
        TxtColor.Text = "#38BDF8";
        TxtRadius.Text = "0.14";
        TxtPosX.Text = "0.59";
        TxtPosY.Text = "0";
        TxtPosZ.Text = "0.08";
        TxtVelX.Text = "0";
        TxtVelY.Text = "11.45";
        TxtVelZ.Text = "0.45";
    }

    private void BtnTemplatePlanet_Click(object sender, RoutedEventArgs e)
    {
        TxtName.Text = "Hành tinh Mới";
        CmbKind.SelectedIndex = 0;
        TxtMass.Text = "5e-5";
        TxtColor.Text = "#A78BFA";
        TxtRadius.Text = "0.18";
        TxtPosX.Text = "2.4";
        TxtPosY.Text = "0";
        TxtPosZ.Text = "0";
        TxtVelX.Text = "0";
        TxtVelY.Text = "4.05";
        TxtVelZ.Text = "0.15";
    }

    private void BtnTemplateStar_Click(object sender, RoutedEventArgs e)
    {
        TxtName.Text = "Sao lùn Xâm nhập";
        CmbKind.SelectedIndex = 1;
        TxtMass.Text = "0.35";
        TxtColor.Text = "#F97316";
        TxtRadius.Text = "0.45";
        TxtPosX.Text = "-4.5";
        TxtPosY.Text = "3.0";
        TxtPosZ.Text = "0.5";
        TxtVelX.Text = "2.6";
        TxtVelY.Text = "-1.2";
        TxtVelZ.Text = "0";
    }

    private void BtnConfirm_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string name = TxtName.Text.Trim();
            string kind = (CmbKind.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Planet";
            double massVal = ParseDouble(TxtMass.Text, "Khối lượng");
            double visualRadius = ParseDouble(TxtRadius.Text, "Bán kính hiển thị");
            string color = string.IsNullOrWhiteSpace(TxtColor.Text) ? "#38BDF8" : TxtColor.Text.Trim();

            var pos = new Vector3D(
                ParseDouble(TxtPosX.Text, "X"),
                ParseDouble(TxtPosY.Text, "Y"),
                ParseDouble(TxtPosZ.Text, "Z"));
            var vel = new Vector3D(
                ParseDouble(TxtVelX.Text, "Vx"),
                ParseDouble(TxtVelY.Text, "Vy"),
                ParseDouble(TxtVelZ.Text, "Vz"));

            string id = $"custom_{DateTime.UtcNow:HHmmssfff}";
            var mass = new Mass(massVal);

            CreatedBody = string.Equals(kind, "Star", StringComparison.OrdinalIgnoreCase)
                ? new Star(id, name, mass, pos, vel, 0.8, color, visualRadius)
                : new Planet(id, name, mass, pos, vel, 4.26e-5, false, "rocky", color, visualRadius);

            DialogResult = true;
            Close();
        }
        catch (NBodySimulationException ex)
        {
            TxtErr.Text = ex.Message;
        }
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private static double ParseDouble(string text, string fieldName)
    {
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
            throw new OutOfDomainParameterException(fieldName, $"Giá trị '{text}' của '{fieldName}' không hợp lệ.");
        return val;
    }
}
