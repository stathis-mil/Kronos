using System;
using System.Collections.Generic;
using System.IO;
using Moq;
using Kronos.Models;
using Kronos.Services.Abstractions;
using Kronos.Services.Implementations;
using Xunit;

namespace Kronos.Tests
{
    public class ReportServicePdfTests : IDisposable
    {
        private readonly string _tempDir;

        public ReportServicePdfTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(),
                "Kronos.Tests.Pdf", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true); }
            catch { /* ignore */ }
        }

        private static ReportService CreateSvc()
        {
            var clients = new Mock<IClientService>();
            clients.Setup(c => c.GetAllClients()).Returns(new List<Client>());
            var obligations = new Mock<IObligationsService>();
            obligations.Setup(o => o.GetAllObligations()).Returns(new List<Obligation>());
            var documents = new Mock<IDocumentsService>();
            documents.Setup(d => d.GetAllDocuments()).Returns(new List<Document>());
            return new ReportService(clients.Object, obligations.Object, documents.Object);
        }

        [Fact]
        public void WriteClientsPdf_EmptyRows_ProducesValidPdf()
        {
            var svc = CreateSvc();
            var path = Path.Combine(_tempDir, "empty_clients.pdf");

            svc.WriteClientsPdf(path, new List<ClientReportRow>());

            Assert.True(File.Exists(path));
            AssertValidPdfFile(path);
        }

        [Fact]
        public void WriteClientsPdf_WithRows_ProducesValidPdf()
        {
            var svc = CreateSvc();
            var path = Path.Combine(_tempDir, "clients.pdf");

            var rows = new List<ClientReportRow>
            {
                new() { ClientId = 1, Name = "Παπαδόπουλος Α.Ε.", AFM = "123456789",
                        Email = "a@b.gr", Phone = "2101234567",
                        PendingObligations = 2, CompletedObligations = 1, OverdueObligations = 0, DocumentsCount = 4 },
                new() { ClientId = 2, Name = "Smith Ltd",        AFM = "987654321",
                        Email = "x@y.com", Phone = "2109999999",
                        PendingObligations = 1, CompletedObligations = 3, OverdueObligations = 2, DocumentsCount = 1 },
            };

            svc.WriteClientsPdf(path, rows, title: "Test Clients Report");

            Assert.True(File.Exists(path));
            Assert.True(new FileInfo(path).Length > 500,
                "PDF should be non-trivial size when rows are present");
            AssertValidPdfFile(path);
        }

        [Fact]
        public void WriteObligationsPdf_WithDateRange_ProducesValidPdf()
        {
            var svc = CreateSvc();
            var path = Path.Combine(_tempDir, "obligations.pdf");

            var rows = new List<ObligationReportRow>
            {
                new() { ObligationId = 10, ClientName = "Δημητρίου", ClientAFM = "111222333",
                        Title = "ΦΠΑ 1ου τριμήνου", Category = "ΦΠΑ",
                        DueDate = new DateTime(2026, 4, 30), Status = "pending", IsOverdue = false },
                new() { ObligationId = 11, ClientName = "Smith Ltd", ClientAFM = "987654321",
                        Title = "Ε3", Category = "Εισόδημα",
                        DueDate = new DateTime(2026, 3, 31), Status = "pending", IsOverdue = true },
            };

            svc.WriteObligationsPdf(path, rows, new DateTime(2026, 1, 1), new DateTime(2026, 6, 30));

            Assert.True(File.Exists(path));
            AssertValidPdfFile(path);
        }

        [Fact]
        public void WriteClientsPdf_CreatesMissingDirectory()
        {
            var svc = CreateSvc();
            var nested = Path.Combine(_tempDir, "new", "sub", "dir");
            var path = Path.Combine(nested, "clients.pdf");

            svc.WriteClientsPdf(path, new List<ClientReportRow>());

            Assert.True(File.Exists(path));
        }

        private static void AssertValidPdfFile(string path)
        {
            using var fs = File.OpenRead(path);
            var header = new byte[5];
            fs.Read(header, 0, 5);
            // Τα PDF αρχεία ξεκινούν με το magic "%PDF-"
            Assert.Equal((byte)'%', header[0]);
            Assert.Equal((byte)'P', header[1]);
            Assert.Equal((byte)'D', header[2]);
            Assert.Equal((byte)'F', header[3]);
            Assert.Equal((byte)'-', header[4]);
        }
    }
}
