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
/// E2E πλοήγηση στον κατάλογο πελατών· τρέχει μόνο με filter
/// <c>E2E=Extended</c> (CI: main / workflow_dispatch), όχι στα default PR/Develop smoke.
/// </summary>
[Trait("Category", "E2E")]
[Trait("E2E", "Extended")]
public sealed class ClientsPageE2ETests : IDisposable
{
    private readonly ITestOutputHelper _out;
    private readonly string _dataRoot;

    public ClientsPageE2ETests(ITestOutputHelper output)
    {
        _out = output;
        _dataRoot = Path.Combine(Path.GetTempPath(), "kronos-e2e-clients-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dataRoot);
    }

    [Fact]
    public void After_Login_Can_Open_Clients_Page()
    {
        if (!OperatingSystem.IsWindows())
            return;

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
            E2EUiHelpers.LoginAsAdmin(login!, automation);

            var main = E2EUiHelpers.WaitMainWindowDesktop(automation);
            Assert.NotNull(main);
            Assert.Contains("Kronos", main!.Title, StringComparison.Ordinal);

            var clientsNav = main.FindFirstDescendant(automation.ConditionFactory.ByAutomationId("KronosNav_Clients"));
            Assert.NotNull(clientsNav);
            clientsNav!.AsButton().Invoke();

            var pageFound = false;
            for (var j = 0; j < 50; j++)
            {
                if (main.FindFirstDescendant(automation.ConditionFactory.ByAutomationId("KronosPage_Clients")) is not null)
                {
                    pageFound = true;
                    break;
                }
                Thread.Sleep(300);
            }
            Assert.True(pageFound, "KronosPage_Clients δεν εμφανίστηκε.");
        }
        finally
        {
            try
            {
                if (!app.HasExited)
                    app.Kill();
            }
            catch
            { /* */ }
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
        { /* */ }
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

        public void Dispose() => Environment.SetEnvironmentVariable(_k, _old);
    }
}
