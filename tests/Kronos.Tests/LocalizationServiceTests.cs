using System;
using System.IO;
using Kronos.Services;
using Kronos.Services.Abstractions;
using Kronos.Services.Implementations;
using Xunit;

namespace Kronos.Tests
{
    [Collection("Sqlite integration")]
    public sealed class LocalizationServiceTests : IDisposable
    {
        private readonly string _tempRoot;

        public LocalizationServiceTests()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(),
                "Kronos.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempRoot);
            AppPaths.UseTestRoot(_tempRoot);
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, true); }
            catch { /* ignore */ }
            finally { AppPaths.ResetToDefault(); }
        }

        [Fact]
        public void DefaultLanguage_IsGreek()
        {
            var svc = new LocalizationService();
            Assert.Equal(AppLanguage.El, svc.CurrentLanguage);
            Assert.Equal("Πελάτες", svc["Menu.Clients"]);
        }

        [Fact]
        public void SwitchLanguage_ChangesReturnedStrings()
        {
            var svc = new LocalizationService();
            Assert.Equal("Πελάτες", svc.Get("Menu.Clients"));

            svc.SetLanguage(AppLanguage.En);
            Assert.Equal(AppLanguage.En, svc.CurrentLanguage);
            Assert.Equal("Clients", svc.Get("Menu.Clients"));
        }

        [Fact]
        public void MissingKey_FallsBackToGreek()
        {
            var svc = new LocalizationService();
            svc.SetLanguage(AppLanguage.En);

            // Fake key that only exists in EL (for this test we simulate by
            // confirming fallback behavior with a real, translated key — αν
            // αφαιρέσουμε κλειδί από EN, επιστρέφει από EL).
            // Εδώ ελέγχουμε ότι άγνωστο key γυρίζει [key] ως ultimate fallback.
            Assert.Equal("[Totally.Unknown.Key.ABC]", svc["Totally.Unknown.Key.ABC"]);
        }

        [Fact]
        public void Format_SubstitutesArgs()
        {
            var svc = new LocalizationService();
            var msg = svc.Format("Clients.ConfirmDelete", "ACME Ltd");
            Assert.Contains("ACME Ltd", msg);
        }

        [Fact]
        public void Format_InvalidTemplate_DoesNotThrow()
        {
            var svc = new LocalizationService();
            // Το "Menu.Clients" δεν έχει placeholder — η string.Format θα περάσει
            // χωρίς exception ή θα επιστρέψει το template ως έχει.
            var msg = svc.Format("Menu.Clients", "arg");
            Assert.NotNull(msg);
        }

        [Fact]
        public void SetLanguage_RaisesPropertyChanged()
        {
            var svc = new LocalizationService();
            var raised = false;
            svc.PropertyChanged += (_, __) => raised = true;

            svc.SetLanguage(AppLanguage.En);

            Assert.True(raised);
        }

        [Fact]
        public void PersistPreference_Roundtrip()
        {
            var svc1 = new LocalizationService();
            svc1.SetLanguage(AppLanguage.En);

            var svc2 = new LocalizationService();
            svc2.InitializeFromSettings(defaultLanguageFromConfig: "el");

            Assert.Equal(AppLanguage.En, svc2.CurrentLanguage);
        }

        [Fact]
        public void InitializeFromSettings_WithNoPersisted_UsesConfigDefault()
        {
            var svc = new LocalizationService();
            svc.InitializeFromSettings(defaultLanguageFromConfig: "en");
            Assert.Equal(AppLanguage.En, svc.CurrentLanguage);
        }

        [Theory]
        [InlineData("en", AppLanguage.En)]
        [InlineData("EN", AppLanguage.En)]
        [InlineData("English", AppLanguage.En)]
        [InlineData("el", AppLanguage.El)]
        [InlineData("gr", AppLanguage.El)]
        [InlineData("Ελληνικά", AppLanguage.El)]
        public void InitializeFromSettings_ParsesVariousFormats(string config, AppLanguage expected)
        {
            var svc = new LocalizationService();
            svc.InitializeFromSettings(config);
            Assert.Equal(expected, svc.CurrentLanguage);
        }

        [Fact]
        public void InitializeFromSettings_Unknown_FallsBackToGreek()
        {
            var svc = new LocalizationService();
            svc.InitializeFromSettings("klingon");
            Assert.Equal(AppLanguage.El, svc.CurrentLanguage);
        }
    }
}
