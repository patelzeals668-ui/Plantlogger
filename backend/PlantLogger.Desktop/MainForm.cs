using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using PlantLogger.Application.Interfaces;
using PlantLogger.Application.Services;
using PlantLogger.Desktop.Bridge;

namespace PlantLogger.Desktop;

public sealed class MainForm : Form
{
    private readonly IServiceProvider _services;
    private readonly ILogger<MainForm> _logger;
    private readonly WebView2 _webView = new() { Dock = DockStyle.Fill };
    private string? _virtualHostFolder;

    public MainForm(IServiceProvider services)
    {
        _services = services;
        _logger = services.GetRequiredService<ILogger<MainForm>>();

        Text = "PlantLogger";
        Width = 1440;
        Height = 900;
        MinimumSize = new Size(1280, 720);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(0x14, 0x23, 0x38);

        Controls.Add(_webView);
        Load += async (_, _) => await InitializeAsync();
        FormClosing += async (_, e) => await OnClosingAsync(e);
    }

    private async Task InitializeAsync()
    {
        try
        {
            var userData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PlantLogger", "WebView2");
            Directory.CreateDirectory(userData);

            var env = await CoreWebView2Environment.CreateAsync(null, userData);
            await _webView.EnsureCoreWebView2Async(env);

            var core = _webView.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
#if DEBUG
            core.Settings.AreDevToolsEnabled = true;
#else
            core.Settings.AreDevToolsEnabled = false;
#endif

            // Restrict navigation to local app content
            core.NavigationStarting += (_, args) =>
            {
                if (!IsAllowedNavigation(args.Uri))
                {
                    args.Cancel = true;
                    _logger.LogWarning("Blocked navigation to {Uri}", args.Uri);
                }
            };

            _virtualHostFolder = ResolveFrontendFolder();
            core.SetVirtualHostNameToFolderMapping(
                "plantlogger.local",
                _virtualHostFolder,
                CoreWebView2HostResourceAccessKind.Allow);

            var bridge = _services.GetRequiredService<DesktopBridge>();
            bridge.Attach(_webView);

            core.Navigate("https://plantlogger.local/index.html");
            _logger.LogInformation("WebView2 initialized from {Folder}", _virtualHostFolder);

            // Auto-start logging if configured
            _ = Task.Run(async () =>
            {
                try
                {
                    var store = _services.GetRequiredService<ISecureConfigurationStore>();
                    if (await store.LoadSettingAsync("AutoStartLogging") == "true" &&
                        await store.LoadSettingAsync("SetupComplete") == "true")
                    {
                        await _services.GetRequiredService<IDataLoggingService>().StartAsync();
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Auto-start logging skipped");
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize WebView2");
            MessageBox.Show(
                "PlantLogger could not initialize the WebView2 runtime.\n\n" +
                "Install the Microsoft Edge WebView2 Runtime and try again.\n\n" +
                ex.Message,
                "PlantLogger",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            Close();
        }
    }

    private static bool IsAllowedNavigation(string uri)
    {
        if (string.IsNullOrWhiteSpace(uri)) return false;
        if (uri.StartsWith("https://plantlogger.local/", StringComparison.OrdinalIgnoreCase)) return true;
        if (uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase)) return true;
        if (uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private string ResolveFrontendFolder()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "wwwroot"),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "frontend", "dist")),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "frontend", "dist")),
            Path.Combine(Directory.GetCurrentDirectory(), "frontend", "dist")
        };

        foreach (var path in candidates)
        {
            if (File.Exists(Path.Combine(path, "index.html")))
                return path;
        }

        // Fallback placeholder so the host still opens with a clear message
        var fallback = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PlantLogger", "wwwroot-fallback");
        Directory.CreateDirectory(fallback);
        File.WriteAllText(Path.Combine(fallback, "index.html"), """
            <!DOCTYPE html>
            <html><head><meta charset="utf-8"/><title>PlantLogger</title>
            <style>body{font-family:Segoe UI,sans-serif;background:#F4F7FA;color:#172B42;padding:48px}
            h1{color:#142338}</style></head>
            <body>
            <h1>PlantLogger</h1>
            <p>Frontend assets were not found. Build the React app and copy <code>frontend/dist</code> to the desktop <code>wwwroot</code> folder.</p>
            <pre>cd frontend
            npm run build
            xcopy /E /I /Y dist ..\backend\PlantLogger.Desktop\wwwroot</pre>
            </body></html>
            """);
        return fallback;
    }

    private async Task OnClosingAsync(FormClosingEventArgs e)
    {
        try
        {
            await _services.GetRequiredService<IDataLoggingService>().StopAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error stopping logger on shutdown");
        }
    }
}
