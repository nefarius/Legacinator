using System;
using System.Windows;

using Legacinator.Core;

using Serilog;

namespace Legacinator;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        LaunchMode mode = Unattended.Parse(e.Args);
        if (mode == LaunchMode.Interactive)
        {
            new SplashScreen("splash.png").Show(true);
            StartupUri = new Uri("MainWindow.xaml", UriKind.Relative);
            return;
        }

        ScanExitCode code = ScanExitCode.Failed;
        try
        {
            Legacinator.MainWindow.ConfigureLogging();
            if (mode == LaunchMode.Invalid)
            {
                Log.Error("Usage: Legacinator.exe --silent [--repair-updaters]");
                code = ScanExitCode.InvalidArguments;
            }
            else
            {
                Log.Information("Starting unattended {Mode}", mode);
                var scanner = new MainWindow(unattended: true);
                code = Unattended.Run(mode, scanner.ScanUnattended);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Unattended scan or repair failed");
        }
        finally
        {
            Log.Information("Unattended exit code {Code}", (int)code);
            Log.CloseAndFlush();
        }

        Shutdown((int)code);
    }
}
