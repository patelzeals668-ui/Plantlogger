using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PlantLogger.Application;
using PlantLogger.Desktop.Bridge;
using PlantLogger.Infrastructure;
using Serilog;

namespace PlantLogger.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        var logDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PlantLogger", "logs");
        Directory.CreateDirectory(logDir);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .Enrich.FromLogContext()
            .WriteTo.Console()
            .WriteTo.File(
                Path.Combine(logDir, "plantlogger-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 30,
                shared: true)
            .CreateLogger();

        try
        {
            var services = new ServiceCollection();
            services.AddLogging(b =>
            {
                b.ClearProviders();
                b.AddSerilog(dispose: true);
            });
            services.AddApplication();
            services.AddInfrastructure();
            services.AddSingleton<DesktopBridge>();
            services.AddTransient<MainForm>();

            var provider = services.BuildServiceProvider();
            var form = provider.GetRequiredService<MainForm>();
            System.Windows.Forms.Application.Run(form);
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "PlantLogger terminated unexpectedly");
            MessageBox.Show(ex.Message, "PlantLogger startup error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}
