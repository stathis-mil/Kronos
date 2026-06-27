using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.UIA3;

namespace Kronos.E2E;

/// <summary>Κοινό FlaUI login + main window (desktop scope) για E2E tests.</summary>
internal static class E2EUiHelpers
{
    public static string ResolveKronosExe()
    {
        var env = Environment.GetEnvironmentVariable("KRONOS_E2E_EXE");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env))
            return env;

        var testAsm = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        var root = Path.GetFullPath(Path.Combine(testAsm, "..", "..", "..", "..", ".."));
        var cfg = Environment.GetEnvironmentVariable("BUILD_CONFIGURATION");
        if (string.IsNullOrEmpty(cfg))
            cfg = "Debug";
        return Path.GetFullPath(Path.Combine(root, "bin", cfg, "net8.0-windows", "Kronos.exe"));
    }

    public static Window? WaitLoginWindow(FlaUI.Core.Application app, UIA3Automation a, TimeSpan t)
    {
        var end = DateTime.UtcNow + t;
        while (DateTime.UtcNow < end)
        {
            try
            {
                foreach (var w in app.GetAllTopLevelWindows(a))
                {
                    if (w is Window win
                        && win.Title.Contains("Σύνδεση", StringComparison.Ordinal)
                        && (string.IsNullOrEmpty(win.AutomationId) || win.AutomationId == "KronosLoginWindow"))
                    {
                        return win;
                    }
                }
            }
            catch
            { /* */ }
            Thread.Sleep(300);
        }
        return null;
    }

    /// <summary>Περιμένει το κύριο παράθυρο μέσα από το root του desktop (ίδιο pattern με login smoke CI).</summary>
    public static Window? WaitMainWindowDesktop(UIA3Automation automation, int iterations = 60, int sleepMs = 500)
    {
        var desk = automation.GetDesktop();
        for (var i = 0; i < iterations; i++)
        {
            var main = desk
                .FindFirstDescendant(automation.ConditionFactory.ByAutomationId("KronosMainWindow"))
                ?.AsWindow();
            if (main is not null)
                return main;
            Thread.Sleep(sleepMs);
        }
        return null;
    }

    public static void LoginAsAdmin(AutomationElement loginRoot, UIA3Automation automation)
    {
        var user = loginRoot.FindFirstDescendant(automation.ConditionFactory.ByAutomationId("KronosLogin_Username"))?.AsTextBox();
        var pass = loginRoot.FindFirstDescendant(automation.ConditionFactory.ByAutomationId("KronosLogin_Password"));
        var go = loginRoot.FindFirstDescendant(automation.ConditionFactory.ByAutomationId("KronosLogin_Submit"))?.AsButton();
        if (user is null || pass is null || go is null)
            throw new InvalidOperationException("Λείπει στοιχείο login (username/password/submit).");

        user.Text = "admin";
        pass.Focus();
        Thread.Sleep(150);
        Keyboard.Type("admin123");
        go.Invoke();
    }
}
