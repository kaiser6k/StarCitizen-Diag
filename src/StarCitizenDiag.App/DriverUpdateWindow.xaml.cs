using System.Text;
using System.Windows;
using System.Windows.Controls;
using StarCitizenDiag.App.Services;
using StarCitizenDiag.Core;

namespace StarCitizenDiag.App;

public partial class DriverUpdateWindow : Window
{
    private readonly FixActions _fixes;
    private readonly IReadOnlyList<GpuInfo> _gpus;

    public DriverUpdateWindow(FixActions fixes, IReadOnlyList<GpuInfo> gpus, IReadOnlyList<PnpError> pnpErrors)
    {
        InitializeComponent();
        _fixes = fixes;
        _gpus = gpus;
        InfoBox.Text = BuildInfo(gpus, pnpErrors);
        BuildButtons();
    }

    private static string BuildInfo(IReadOnlyList<GpuInfo> gpus, IReadOnlyList<PnpError> pnpErrors)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Detected graphics adapters:");
        if (gpus.Count == 0)
            sb.AppendLine("  None detected.");
        foreach (var gpu in gpus)
        {
            var dateText = gpu.DriverDate is DateTime d ? d.ToString("yyyy-MM-dd") : "unknown date";
            var ageText = gpu.AgeDays >= 0 ? $", {gpu.AgeDays} days old" : "";
            sb.AppendLine($"  {gpu.Name} [{gpu.Vendor}, {gpu.Kind}]");
            sb.AppendLine($"     driver {gpu.DriverVersion}  {dateText}{ageText}  [{gpu.Status}]");
        }
        sb.AppendLine();
        sb.AppendLine("Device Manager driver errors:");
        if (pnpErrors.Count == 0)
            sb.AppendLine("  None reported.");
        foreach (var err in pnpErrors)
            sb.AppendLine($"  {err.Name} - code {err.Code}: {PnpErrorText.Describe(err.Code)}");
        sb.AppendLine();
        sb.AppendLine("Every button asks before it opens or installs anything.");
        return sb.ToString();
    }

    private void BuildButtons()
    {
        var vendors = _gpus.Select(g => g.Vendor).Where(v => v != "Unknown").Distinct().ToList();
        if (vendors.Count == 0)
            vendors = ["NVIDIA", "AMD", "Intel"];

        foreach (var vendor in vendors)
        {
            var label = vendor + " driver download page";
            if (vendor == "Intel")
                label = "Intel Arc / Iris Xe driver download page";
            if (vendor == "AMD")
                label = "AMD driver download page (Auto-Detect and Install)";
            var url = GpuClassifier.VendorDriverUrl(vendor);
            if (url is null)
                continue;
            var button = MakeButton(label);
            button.Click += (_, _) => _fixes.OpenConfirmedUrl(url, label);
            VendorButtons.Children.Add(button);
        }

        if (vendors.Contains("NVIDIA"))
        {
            var button = MakeButton("Install NVIDIA App (winget)");
            button.Click += (_, _) => _fixes.InstallVendorUpdater(
                "NVIDIA App", "Nvidia.NvidiaApp", "https://www.nvidia.com/en-us/software/nvidia-app/");
            UpdaterButtons.Children.Add(button);
        }
        if (vendors.Contains("Intel"))
        {
            var button = MakeButton("Install Intel Driver and Support Assistant (winget)");
            button.Click += (_, _) => _fixes.InstallVendorUpdater(
                "Intel Driver and Support Assistant",
                "Intel.IntelDriverAndSupportAssistant",
                "https://www.intel.com/content/www/us/en/support/detect.html");
            UpdaterButtons.Children.Add(button);
        }
        if (vendors.Contains("AMD"))
        {
            var button = MakeButton("AMD Auto-Detect and Install (official AMD page)");
            button.Click += (_, _) => _fixes.OpenConfirmedUrl(
                "https://www.amd.com/en/support/download/drivers.html",
                "the official AMD driver download page");
            UpdaterButtons.Children.Add(button);
        }
    }

    private static Button MakeButton(string text) => new()
    {
        Content = text,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        Margin = new Thickness(0, 0, 0, 8)
    };

    private void OptionalUpdates_Click(object sender, RoutedEventArgs e) => _fixes.OpenWindowsOptionalUpdates();
    private void DeviceManager_Click(object sender, RoutedEventArgs e) => _fixes.OpenDeviceManager();
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
