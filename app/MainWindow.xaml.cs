#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;

using IniParser;
using IniParser.Exceptions;
using IniParser.Model;

using Legacinator.Core;

using MahApps.Metro.Controls;
using MahApps.Metro.Controls.Dialogs;

using Nefarius.Utilities.DeviceManagement.PnP;

using Serilog;

#if !DEBUG
using Legacinator.Util.Web;
#endif

namespace Legacinator;

/// <summary>
///     Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : MetroWindow
{
    private const string ConfigFileName = "Legacinator.ini";
    private static readonly string WinDir = Environment.GetEnvironmentVariable("WINDIR") ?? @"C:\Windows";

    private static readonly string InfDir = Path.Combine(WinDir, "INF");

    private static readonly TimeSpan RefreshTimeout = TimeSpan.FromSeconds(15);

    private readonly List<Action> _actionsToRun = new();

    private readonly bool _isInUpdaterMode;

    private readonly bool _skipDeviceRefresh;

    private readonly List<Action> _updaterRepairs = new();
    private bool _inspectionIncomplete;

    internal static void ConfigureLogging()
    {
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File("Legacinator.log")
            .CreateLogger();
    }

    public MainWindow() : this(unattended: false) { }

    internal MainWindow(bool unattended)
    {
        // Explicit CLI mode bypasses UI setup and parent-process updater detection.
        if (unattended) return;
        InitializeComponent();
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 32);
        ConfigureLogging();

        try
        {
            using StreamReader reader = new(ConfigFileName);
            IniData config = new FileIniDataParser().ReadData(reader);

            bool.TryParse(config["Detection"]["SkipDeviceRefresh"], out _skipDeviceRefresh);
        }
        catch (FileNotFoundException)
        {
            // The optional file is normally absent until a device refresh times out.
        }
        catch (Exception ex) when (ex is ParsingException or IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "Unable to read {Config}, using defaults", ConfigFileName);
        }

        try
        {
            Process? parent = ParentProcessUtilities.GetParentProcess();

            Log.Logger.Information("Running with parent process: {Parent}", parent);

            if (parent is not null && parent.ProcessName.IndexOf("updater", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _skipDeviceRefresh = _isInUpdaterMode = true;
            }
        }
        catch (Exception ex)
        {
            Log.Logger.Warning(ex, "Failed to get parent process information");
        }
    }

    private readonly List<ScanRow> _rows = new();
    private bool _busy;

    private async void MainWindow_OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= MainWindow_OnLoaded;
        VersionLabel.Text = "v" + FileVersionInfo.GetVersionInfo(
            Assembly.GetExecutingAssembly().Location).FileVersion;
        await RunExclusiveAsync(async () =>
        {
#if !DEBUG
            if (!_isInUpdaterMode && await Updater.IsUpdateAvailableAsync())
            {
                await this.ShowMessageAsync("Update available", "A newer version is available on GitHub.");
                OpenExternal(Constants.LegacinatorReleasesUri);
            }
#endif
            await Refresh();
        });
    }

    private async Task RunExclusiveAsync(Func<Task> work)
    {
        if (_busy) return;

        var previousFocus = Keyboard.FocusedElement as UIElement;
        bool restoreFocus = Recheck.IsKeyboardFocusWithin || Results.IsKeyboardFocusWithin;
        _busy = true;
        Recheck.IsEnabled = Results.IsEnabled = false;
        try
        {
            await work();
        }
        finally
        {
            _busy = false;
            Recheck.IsEnabled = Results.IsEnabled = true;
            if (restoreFocus && IsActive && !_isInUpdaterMode)
            {
                // A cancelled dialog leaves the original control intact. A rescan replaces it.
                if (previousFocus is not { IsVisible: true, IsEnabled: true } || !previousFocus.Focus())
                {
                    Recheck.Focus();
                }
            }
        }
    }

    private async void RecheckClicked(object sender, RoutedEventArgs e) => await RunExclusiveAsync(Refresh);

    private async void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.F5 || IsAnyDialogOpen) return;
        e.Handled = true;
        if (!e.IsRepeat) await RunExclusiveAsync(Refresh);
    }

    private void ShowStatus(string title, string detail, string icon, string brushKey)
    {
        Summary.Text = title;
        Subtitle.Text = detail;
        StatusGlyph.Text = icon;
        StatusGlyph.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        AutomationProperties.SetName(Summary, $"{title}. {detail}");
        if (AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
        {
            UIElementAutomationPeer.CreatePeerForElement(Summary)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }

    internal ScanSnapshot ScanUnattended()
    {
        DetectAll();
        foreach (ScanRow row in _rows)
        {
            Log.Information("{Kind}: {Product} - {Title}", row.Kind, row.Product, row.Title);
        }

        var snapshot = new ScanSnapshot(_rows, _inspectionIncomplete, _updaterRepairs);
        LogScanSummary(snapshot.Issues, _rows.Count - snapshot.Issues);
        return snapshot;
    }

    private void DetectAll()
    {
        _rows.Clear();
        _actionsToRun.Clear();
        _updaterRepairs.Clear();
        _inspectionIncomplete = false;
        DetectHidGuardian();
        DetectScpComponents();
        DetectViGEmBus();
        DetectHidHide();
        DetectBthPS3();
        DetectDsHidMini();
        if (!_isInUpdaterMode) DetectOrphanPackages();
    }

    private async Task Refresh()
    {
        var expanded = _rows.Where(r => r.IsExpanded).Select(r => (r.Product, r.Title)).ToList();
        ScanProgress.Visibility = Visibility.Visible;
        ShowStatus("Scanning…", "Checking devices and driver configurations", "\uE895", "ScanAccent");
        bool timedOut = false;
        try
        {
            Task refreshTask = Task.Run(() =>
            {
                if (!_skipDeviceRefresh) Devcon.RefreshPhantom();
            });
            if (await Task.WhenAny(refreshTask, Task.Delay(RefreshTimeout)) != refreshTask)
            {
                timedOut = true;
                throw new TimeoutException();
            }

            await refreshTask;
            await Task.Run(DetectAll);

            if (_isInUpdaterMode)
            {
                foreach (Action fix in _actionsToRun) fix();
                if (_actionsToRun.Count > 0)
                {
                    await this.ShowMessageAsync("Update finished", "Updater repairs completed successfully.");
                }
                Application.Current.Shutdown(0);
                return;
            }

            foreach (ScanRow row in _rows)
            {
                row.IsExpanded = expanded.Contains((row.Product, row.Title));
            }

            Issues.ItemsSource = Finding.Group(_rows, false).ToList();
            Maintenance.ItemsSource = Finding.Group(_rows, true).ToList();
            int optional = _rows.Count(r => r.Kind == FindingKind.Maintenance);
            int issues = _rows.Count - optional;
            IssueSection.Visibility = issues > 0 ? Visibility.Visible : Visibility.Collapsed;
            MaintenanceSection.Visibility = optional > 0 ? Visibility.Visible : Visibility.Collapsed;
            string detail = optional == 0 ? "No optional maintenance available" :
                optional == 1 ? "1 optional maintenance action" : $"{optional} optional maintenance actions";
            ShowStatus(issues == 0 ? "No issues detected" : issues == 1 ? "1 issue detected" : $"{issues} issues detected",
                detail, issues == 0 ? "\uE73E" : "\uE7BA", issues == 0 ? "ScanSuccess" : "ScanWarning");
            LastChecked.Text = $"Last checked at {DateTime.Now:T}";
            LogScanSummary(issues, optional);
        }
        catch (TimeoutException) when (timedOut)
        {
            await this.ShowMessageAsync("Device refresh timed out",
                "Restart Windows before trying again. Device refresh will be skipped on the next launch.");
            FileIniDataParser parser = new();
            IniData config = new() { ["Detection"] = { ["SkipDeviceRefresh"] = true.ToString() } };
            try
            {
                parser.WriteFile(ConfigFileName, config);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Unable to save device refresh preference");
            }
            Application.Current.Shutdown(-1);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Scan or updater repair failed");
            _rows.Clear();
            _actionsToRun.Clear();
            IssueSection.Visibility = MaintenanceSection.Visibility = Visibility.Collapsed;
            LastChecked.Text = "Last scan failed";
            ShowStatus("Scan incomplete", "Open the log for details, then try Recheck.", "\uE783", "ScanCritical");
            if (_isInUpdaterMode)
            {
                await this.ShowMessageAsync("Update failed", "Check Legacinator.log for details.");
                Application.Current.Shutdown(-2);
            }
        }
        finally
        {
            ScanProgress.Visibility = Visibility.Collapsed;
        }
    }

    private static void LogScanSummary(int issues, int optional)
    {
        Log.Information("Scan complete: {Issues} {IssueLabel:l}, {Optional} maintenance {ActionLabel:l}",
            issues, issues == 1 ? "issue" : "issues", optional, optional == 1 ? "action" : "actions");
    }

    private void AddInspectionWarning(string product)
    {
        _inspectionIncomplete = true;
        const string title = "Some checks failed. Open the log for details.";
        if (!_rows.Any(row => row.Product == product && row.Title == title))
        {
            _rows.Add(new ScanRow(product, title, FindingKind.Warning, null, null));
        }
    }

    private void AddDriver(string product, string title, Func<Task> run, IEnumerable<string> details,
        FindingKind kind = FindingKind.Warning)
    {
        _rows.Add(new ScanRow(product, title, kind, "Remove", run, details,
            $"Remove the matching {product} components and their bound driver packages? " +
            "Devices may stop working until you install a replacement driver or restart Windows."));
    }

    private void AddRepair(string product, string title, Action repair, IEnumerable<string>? paths = null)
    {
        // Only configuration repairs are eligible. The legacy updater queue also deletes tasks.
        _updaterRepairs.Add(repair);
        _rows.Add(new ScanRow(product, title, FindingKind.Critical, "Repair", () => Task.Run(repair), paths,
            $"Rewrite the affected {product} updater configuration? Corrupt settings may be replaced with defaults."));
    }

    private void AddLink(string product, string title, string label, string url)
    {
        _rows.Add(new ScanRow(product, title, FindingKind.Warning, label, () =>
        {
            Process.Start(url);
            return Task.CompletedTask;
        }));
    }

    private void SelectAll(object sender, RoutedEventArgs e)
    {
        var row = (ScanRow)((Button)sender).DataContext;
        bool select = !row.Entries.All(entry => entry.Checked);
        row.SetSelection(select);
    }

    private async void Act(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        var row = (ScanRow)button.DataContext;
        await RunExclusiveAsync(async () =>
        {
            string? prompt = row.Confirmation;
            Func<Task> execute = row.Run;
            string label = row.Button;
            if (row.IsList)
            {
                bool all = button.Tag as string == "All";
                string[] entries = all ? row.Values.ToArray() : row.Selected;
                if (entries.Length == 0) return;
                label = all ? "Clear all" : "Remove selected";
                prompt = $"Remove {entries.Length} of {row.Values.Count} entries from the HidHide list? " +
                    "This changes which applications can see devices. This cannot be undone.";
                execute = () => row.Remove(entries);
            }

            if (prompt != null)
            {
                var choice = await this.ShowMessageAsync($"{row.Product} · {row.Title}", prompt,
                    MessageDialogStyle.AffirmativeAndNegative, new MetroDialogSettings
                    {
                        AffirmativeButtonText = label, NegativeButtonText = "Cancel",
                        DefaultButtonFocus = MessageDialogResult.Negative
                    });
                if (choice != MessageDialogResult.Affirmative) return;
            }

            try
            {
                await execute();
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Action failed for {Product} {Title}", row.Product, row.Title);
                await this.ShowMessageAsync("Action incomplete", ex.Message + " Check Legacinator.log for details.");
            }
            if (prompt != null) await Refresh();
        });
    }

    private void OpenLog(object sender, RoutedEventArgs e)
    {
        OpenExternal(Path.Combine(Environment.SystemDirectory, "notepad.exe"),
            "\"" + Path.GetFullPath("Legacinator.log") + "\"");
    }

    private void About(object sender, RoutedEventArgs e)
    {
        using StreamReader reader = new(Assembly.GetExecutingAssembly().GetManifestResourceStream("LICENSE")!);
        new Window
        {
            Owner = this, Title = "About Legacinator", Width = 560, Height = 470,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new TextBox { Text = reader.ReadToEnd(), IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(18) }
        }.ShowDialog();
    }

    private void QueueAction(Action fix)
    {
        if (_actionsToRun.Contains(fix))
        {
            return;
        }

        _actionsToRun.Add(fix);
    }

    private void OpenGitHub(object sender, RoutedEventArgs e)
    {
        OpenExternal(Constants.LegacinatorRepositoryUri);
    }

    private static void OpenExternal(string path, string arguments = "")
    {
        try
        {
            Process.Start(path, arguments);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Unable to open {Path}", path);
            MessageBox.Show(ex.Message, "Unable to open", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
