using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using FlaUI.Core.AutomationElements;
using FlaUI.UIA3;
using Xunit;
using Xunit.Abstractions;

namespace Kronos.E2E;

/// <summary>
/// UI smoke: WPF app, login, main window. Windows only.
/// <see cref="Kronos.Services.DatabaseService"/>: <c>KRONOS_E2E=1</c> = χωρίς αλλαγή κωδικού.
/// </summary>
[Trait("Category", "E2E")]
public sealed class LoginSmokeTests : IDisposable
{
    private readonly ITestOutputHelper _out;
    private readonly string _dataRoot;

    public LoginSmokeTests(ITestOutputHelper output)
    {
        _out = output;
        _dataRoot = Path.Combine(Path.GetTempPath(), "kronos-e2e-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dataRoot);
    }

    [Fact]
    [Trait("E2E", "Smoke")]
    public void After_Login_Main_Window_Appears()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var exe = E2EUiHelpers.ResolveKronosExe();
        if (!File.Exists(exe))
        {
            _out.WriteLine("Skip: Kronos.exe not found at " + exe);
            return;
        }

        using var _ = new EnvOverride("KRONOS_DATA_ROOT", _dataRoot);
        using var __ = new EnvOverride("KRONOS_E2E", "1");

        using var app = FlaUI.Core.Application.Launch(
            new ProcessStartInfo
            {
                FileName = exe,
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(exe),
            });

        using var automation = new UIA3Automation();
        try
        {
            var login = E2EUiHelpers.WaitLoginWindow(app, automation, TimeSpan.FromSeconds(55));
            Assert.NotNull(login);
            Assert.Equal("Kronos — Σύνδεση", login!.Title);
            E2EUiHelpers.LoginAsAdmin(login, automation);

            var main = E2EUiHelpers.WaitMainWindowDesktop(automation);
            Assert.NotNull(main);
            Assert.Contains("Kronos", main!.Title, StringComparison.Ordinal);
        }
        finally
        {
            try
            {
                if (!app.HasExited)
                    app.Kill();
            }
            catch
            {
                // ignore
            }
        }
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_dataRoot))
                Directory.Delete(_dataRoot, true);
        }
        catch
        {
            // ignore
        }
    }

    private sealed class EnvOverride : IDisposable
    {
        private readonly string _k;
        private readonly string? _old;

        public EnvOverride(string k, string v)
        {
            _k = k;
            _old = Environment.GetEnvironmentVariable(k);
            Environment.SetEnvironmentVariable(k, v);
        }

        public void Dispose()
        {
            Environment.SetEnvironmentVariable(_k, _old);
        }
    }
}
