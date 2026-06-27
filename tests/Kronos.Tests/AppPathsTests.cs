using System;
using System.IO;
using Kronos.Services;

namespace Kronos.Tests;

// Σειριοποίηση με τα integration tests: μοιράζονται το static AppPaths state.
[Collection("Sqlite integration")]
public class AppPathsTests
{
    [Fact]
    public void AppDataRoot_IsUnderLocalAppData()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Assert.StartsWith(localAppData, AppPaths.AppDataRoot, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(AppPaths.AppFolderName, AppPaths.AppDataRoot);
    }

    [Fact]
    public void SubDirectories_AreUnderAppDataRoot()
    {
        Assert.StartsWith(AppPaths.AppDataRoot, AppPaths.DataDir);
        Assert.StartsWith(AppPaths.AppDataRoot, AppPaths.DocumentsDir);
        Assert.StartsWith(AppPaths.AppDataRoot, AppPaths.BackupsDir);
        Assert.StartsWith(AppPaths.AppDataRoot, AppPaths.LogsDir);
    }

    [Fact]
    public void DbPath_IsUnderDataDir()
    {
        Assert.StartsWith(AppPaths.DataDir, AppPaths.DbPath);
        Assert.EndsWith(".db", AppPaths.DbPath);
    }

    [Fact]
    public void ConnectionString_PointsToDbPath()
    {
        Assert.Contains(AppPaths.DbPath, AppPaths.ConnectionString);
        Assert.Contains("Version=3", AppPaths.ConnectionString);
    }

    [Fact]
    public void EnsureDirectories_CreatesAllRequiredFolders()
    {
        AppPaths.EnsureDirectories();

        Assert.True(Directory.Exists(AppPaths.AppDataRoot));
        Assert.True(Directory.Exists(AppPaths.DataDir));
        Assert.True(Directory.Exists(AppPaths.DocumentsDir));
        Assert.True(Directory.Exists(AppPaths.BackupsDir));
        Assert.True(Directory.Exists(AppPaths.LogsDir));
    }
}
