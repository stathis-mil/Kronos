using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Moq;
using Kronos.Models;
using Kronos.Services.Abstractions;
using Kronos.Services.Implementations;
using Xunit;

namespace Kronos.Tests
{
    public class ReportServiceTests
    {
        private static ReportService Build(
            List<Client>? clients = null,
            List<Obligation>? obligations = null,
            List<Document>? documents = null)
        {
            var cl = new Mock<IClientService>();
            cl.Setup(c => c.GetAllClients()).Returns(clients ?? new List<Client>());
            var ob = new Mock<IObligationsService>();
            ob.Setup(o => o.GetAllObligations()).Returns(obligations ?? new List<Obligation>());
            var doc = new Mock<IDocumentsService>();
            doc.Setup(d => d.GetAllDocuments()).Returns(documents ?? new List<Document>());

            return new ReportService(cl.Object, ob.Object, doc.Object);
        }

        [Fact]
        public void ClientsReport_CountsPendingCompletedOverdueDocs_PerClient()
        {
            var today = DateTime.Today;
            var clients = new List<Client>
            {
                new Client { Id = 1, Name = "Β Πελάτης", AFM = "111" },
                new Client { Id = 2, Name = "Α Πελάτης", AFM = "222" },
            };
            var obligations = new List<Obligation>
            {
                new Obligation { Id = 1, ClientId = 1, DueDate = today.AddDays(-2), Status = "pending" },
                new Obligation { Id = 2, ClientId = 1, DueDate = today.AddDays(3),  Status = "pending" },
                new Obligation { Id = 3, ClientId = 1, DueDate = today.AddDays(-5), Status = "completed" },
                new Obligation { Id = 4, ClientId = 2, DueDate = today.AddDays(10), Status = "pending" },
            };
            var docs = new List<Document>
            {
                new Document { Id = 1, ClientId = 1, FileName = "a" },
                new Document { Id = 2, ClientId = 1, FileName = "b" },
            };

            var rows = Build(clients, obligations, docs).BuildClientsReport();

            Assert.Equal(2, rows.Count);
            // sorted by name, "Α" πριν το "Β" στα Greek collation
            Assert.Equal("Α Πελάτης", rows[0].Name);
            Assert.Equal(1, rows[0].PendingObligations);
            Assert.Equal(0, rows[0].OverdueObligations);
            Assert.Equal(0, rows[0].CompletedObligations);
            Assert.Equal(0, rows[0].DocumentsCount);

            Assert.Equal("Β Πελάτης", rows[1].Name);
            Assert.Equal(2, rows[1].PendingObligations);
            Assert.Equal(1, rows[1].OverdueObligations);
            Assert.Equal(1, rows[1].CompletedObligations);
            Assert.Equal(2, rows[1].DocumentsCount);
        }

        [Fact]
        public void ObligationsReport_FiltersByDateAndClient()
        {
            var today = DateTime.Today;
            var clients = new List<Client>
            {
                new Client { Id = 1, Name = "Χ", AFM = "111" },
                new Client { Id = 2, Name = "Ψ", AFM = "222" },
            };
            var obligations = new List<Obligation>
            {
                new Obligation { Id = 1, ClientId = 1, Title = "Μέσα α", DueDate = today, Status = "pending" },
                new Obligation { Id = 2, ClientId = 1, Title = "Έξω παλιό", DueDate = today.AddDays(-100), Status = "pending" },
                new Obligation { Id = 3, ClientId = 2, Title = "Μέσα β", DueDate = today.AddDays(5), Status = "pending" },
                new Obligation { Id = 4, ClientId = 1, Title = "Ληξιπρ.", DueDate = today.AddDays(-1), Status = "pending" },
            };

            var svc = Build(clients, obligations);

            var all = svc.BuildObligationsReport(today.AddDays(-10), today.AddDays(10));
            Assert.Equal(3, all.Count);
            Assert.Equal(4, all[0].ObligationId); // -1 πρώτο sortεται
            Assert.True(all[0].IsOverdue);
            Assert.False(all[1].IsOverdue);

            var onlyClient1 = svc.BuildObligationsReport(today.AddDays(-10), today.AddDays(10), clientId: 1);
            Assert.Equal(2, onlyClient1.Count);
            Assert.All(onlyClient1, r => Assert.Equal("Χ", r.ClientName));
        }

        [Fact]
        public void ObligationsReport_SwapsFromToIfReversed()
        {
            var today = DateTime.Today;
            var clients = new List<Client> { new Client { Id = 1, Name = "A", AFM = "1" } };
            var obligations = new List<Obligation>
            {
                new Obligation { Id = 1, ClientId = 1, DueDate = today, Status = "pending" },
            };

            var svc = Build(clients, obligations);

            var result = svc.BuildObligationsReport(today.AddDays(5), today.AddDays(-5));

            Assert.Single(result);
        }

        [Fact]
        public void WriteCsv_UsesUtf8BomAndSemicolon_EscapesSpecials()
        {
            var svc = Build();
            var path = Path.Combine(Path.GetTempPath(), $"rs-{Guid.NewGuid():N}.csv");

            try
            {
                var rows = new List<string[]>
                {
                    new[] { "Επωνυμία", "ΑΦΜ", "Σημ." },
                    new[] { "Α;Β",     "123",  "κείμενο με \"εισαγ.\" και ; ερωτ." },
                    new[] { "Simple",  "456",  "ok" },
                };

                var count = svc.WriteCsv(path, rows);
                Assert.Equal(3, count);

                var bytes = File.ReadAllBytes(path);
                // UTF-8 BOM: EF BB BF
                Assert.True(bytes.Length >= 3);
                Assert.Equal(0xEF, bytes[0]);
                Assert.Equal(0xBB, bytes[1]);
                Assert.Equal(0xBF, bytes[2]);

                var text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
                var lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                Assert.Equal(3, lines.Length);
                Assert.Equal("Επωνυμία;ΑΦΜ;Σημ.", lines[0]);
                Assert.Contains("\"Α;Β\"", lines[1]);
                Assert.Contains("\"\"εισαγ.\"\"", lines[1]);
                Assert.Equal("Simple;456;ok", lines[2]);
            }
            finally
            {
                try { File.Delete(path); } catch { /* ignore */ }
            }
        }
    }
}
