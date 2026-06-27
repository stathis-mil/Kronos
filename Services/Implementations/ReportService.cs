using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Kronos.Services.Abstractions;

namespace Kronos.Services.Implementations
{
    public sealed class ReportService : IReportService
    {
        private readonly IClientService _clients;
        private readonly IObligationsService _obligations;
        private readonly IDocumentsService _documents;

        public ReportService(
            IClientService clients,
            IObligationsService obligations,
            IDocumentsService documents)
        {
            _clients = clients;
            _obligations = obligations;
            _documents = documents;

            // QuestPDF απαιτεί ρητή δήλωση license (Community License είναι δωρεάν
            // για open-source/εταιρείες ≤ 1M $ τζίρου). Ορίζεται global μία φορά.
            QuestPDF.Settings.License = LicenseType.Community;
        }

        public List<ClientReportRow> BuildClientsReport()
        {
            var today = DateTime.Today;
            var clients = _clients.GetAllClients();
            var obligations = _obligations.GetAllObligations();
            var documents = _documents.GetAllDocuments();

            var obligationsByClient = obligations.GroupBy(o => o.ClientId)
                .ToDictionary(g => g.Key, g => g.ToList());
            var documentsByClient = documents.GroupBy(d => d.ClientId)
                .ToDictionary(g => g.Key, g => g.Count());

            var rows = new List<ClientReportRow>(clients.Count);

            foreach (var c in clients)
            {
                obligationsByClient.TryGetValue(c.Id, out var clientObligations);
                clientObligations ??= new();

                var pending = clientObligations.Count(o => !IsCompleted(o));
                var completed = clientObligations.Count(IsCompleted);
                var overdue = clientObligations.Count(o => !IsCompleted(o) && o.DueDate.Date < today);
                documentsByClient.TryGetValue(c.Id, out var docCount);

                rows.Add(new ClientReportRow
                {
                    ClientId = c.Id,
                    Name = c.Name,
                    AFM = c.AFM ?? string.Empty,
                    Email = c.Email,
                    Phone = c.Phone,
                    PendingObligations = pending,
                    CompletedObligations = completed,
                    OverdueObligations = overdue,
                    DocumentsCount = docCount,
                });
            }

            return rows.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public List<ObligationReportRow> BuildObligationsReport(DateTime fromInclusive, DateTime toInclusive, int? clientId = null)
        {
            if (toInclusive < fromInclusive)
            {
                (fromInclusive, toInclusive) = (toInclusive, fromInclusive);
            }

            var today = DateTime.Today;
            var clients = _clients.GetAllClients().ToDictionary(c => c.Id);
            var obligations = _obligations.GetAllObligations();

            var filtered = obligations
                .Where(o => o.DueDate.Date >= fromInclusive.Date && o.DueDate.Date <= toInclusive.Date)
                .Where(o => !clientId.HasValue || clientId.Value <= 0 || o.ClientId == clientId.Value);

            return filtered
                .Select(o =>
                {
                    clients.TryGetValue(o.ClientId, out var client);
                    return new ObligationReportRow
                    {
                        ObligationId = o.Id,
                        ClientName = client?.Name ?? "(άγνωστος)",
                        ClientAFM = client?.AFM ?? string.Empty,
                        Title = o.Title,
                        Category = o.Category,
                        DueDate = o.DueDate,
                        Status = o.Status,
                        IsOverdue = !IsCompleted(o) && o.DueDate.Date < today,
                        Notes = o.Notes,
                    };
                })
                .OrderBy(r => r.DueDate)
                .ToList();
        }

        public int WriteCsv(string filePath, IEnumerable<string[]> rowsIncludingHeader)
        {
            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            // UTF-8 with BOM + ';' separator — ανοίγει σωστά στο Ελληνικό Excel
            // χωρίς να ανακατεύονται τα κόμματα των αριθμών.
            using var writer = new StreamWriter(filePath, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            int count = 0;
            foreach (var row in rowsIncludingHeader)
            {
                writer.WriteLine(string.Join(";", row.Select(EscapeCsv)));
                count++;
            }
            return count;
        }

        // --- PDF export ---

        public void WriteClientsPdf(string filePath, List<ClientReportRow> rows, string? title = null)
        {
            EnsureDirectoryFor(filePath);
            var docTitle = title ?? "Αναφορά Πελατών";

            Document.Create(container =>
            {
                container.Page(page =>
                {
                    ApplyPageDefaults(page);
                    page.Header().Element(c => ComposeHeader(c, docTitle, subtitle: $"Σύνολο: {rows.Count} πελάτες"));
                    page.Content().PaddingVertical(10).Element(c =>
                    {
                        c.Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(3);  // Όνομα
                                cols.RelativeColumn(2);  // ΑΦΜ
                                cols.RelativeColumn(3);  // Email
                                cols.RelativeColumn(2);  // Τηλέφωνο
                                cols.ConstantColumn(55); // Εκκρ.
                                cols.ConstantColumn(55); // Ολοκλ.
                                cols.ConstantColumn(55); // Εκπρ.
                                cols.ConstantColumn(55); // Έγγραφα
                            });

                            table.Header(header =>
                            {
                                foreach (var title in new[] { "Όνομα", "ΑΦΜ", "Email", "Τηλέφωνο", "Εκκρ.", "Ολοκλ.", "Εκπρ.", "Έγγραφα" })
                                {
                                    header.Cell().Element(c => c.Background(Colors.Grey.Lighten3).PaddingVertical(4).PaddingHorizontal(4))
                                          .Text(title).SemiBold().FontSize(9);
                                }
                            });

                            foreach (var r in rows)
                            {
                                BodyCell(table, r.Name);
                                BodyCell(table, r.AFM);
                                BodyCell(table, r.Email ?? "-");
                                BodyCell(table, r.Phone ?? "-");
                                BodyCell(table, r.PendingObligations.ToString());
                                BodyCell(table, r.CompletedObligations.ToString());
                                BodyCell(table, r.OverdueObligations.ToString(),
                                    r.OverdueObligations > 0 ? Colors.Red.Medium : Colors.Grey.Darken2);
                                BodyCell(table, r.DocumentsCount.ToString());
                            }
                        });
                    });

                    page.Footer().Element(ComposeFooter);
                });
            }).GeneratePdf(filePath);

            AppLog.Info("PDF clients report written: {Path} ({Rows} rows)", filePath, rows.Count);
        }

        public void WriteObligationsPdf(string filePath, List<ObligationReportRow> rows,
            DateTime fromInclusive, DateTime toInclusive, string? title = null)
        {
            EnsureDirectoryFor(filePath);
            var docTitle = title ?? "Αναφορά Υποχρεώσεων";
            var subtitle = $"Περίοδος: {fromInclusive:dd/MM/yyyy} – {toInclusive:dd/MM/yyyy}  •  Εγγραφές: {rows.Count}";

            Document.Create(container =>
            {
                container.Page(page =>
                {
                    ApplyPageDefaults(page);
                    page.Header().Element(c => ComposeHeader(c, docTitle, subtitle));
                    page.Content().PaddingVertical(10).Element(c =>
                    {
                        c.Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(3);   // Πελάτης
                                cols.RelativeColumn(2);   // ΑΦΜ
                                cols.RelativeColumn(3);   // Τίτλος
                                cols.RelativeColumn(2);   // Κατηγορία
                                cols.ConstantColumn(75);  // Λήξη
                                cols.ConstantColumn(70);  // Κατάσταση
                            });

                            table.Header(header =>
                            {
                                foreach (var title in new[] { "Πελάτης", "ΑΦΜ", "Τίτλος", "Κατηγορία", "Λήξη", "Κατάσταση" })
                                {
                                    header.Cell().Element(c => c.Background(Colors.Grey.Lighten3).PaddingVertical(4).PaddingHorizontal(4))
                                          .Text(title).SemiBold().FontSize(9);
                                }
                            });

                            foreach (var r in rows)
                            {
                                BodyCell(table, r.ClientName);
                                BodyCell(table, r.ClientAFM);
                                BodyCell(table, r.Title);
                                BodyCell(table, r.Category);
                                BodyCell(table, r.DueDate.ToString("dd/MM/yyyy"),
                                    r.IsOverdue ? Colors.Red.Medium : Colors.Grey.Darken2);
                                BodyCell(table, r.Status);
                            }
                        });
                    });
                    page.Footer().Element(ComposeFooter);
                });
            }).GeneratePdf(filePath);

            AppLog.Info("PDF obligations report written: {Path} ({Rows} rows)", filePath, rows.Count);
        }

        private static void ApplyPageDefaults(PageDescriptor page)
        {
            page.Size(PageSizes.A4);
            page.Margin(25);
            page.PageColor(Colors.White);
            page.DefaultTextStyle(x => x.FontSize(9).FontFamily(Fonts.Calibri));
        }

        private static void ComposeHeader(IContainer container, string title, string? subtitle)
        {
            container.Column(col =>
            {
                col.Item().Text(title).FontSize(18).Bold().FontColor(Colors.Red.Darken2);
                if (!string.IsNullOrWhiteSpace(subtitle))
                    col.Item().Text(subtitle).FontSize(9).FontColor(Colors.Grey.Darken2);
                col.Item().PaddingTop(5).LineHorizontal(0.8f).LineColor(Colors.Grey.Lighten2);
            });
        }

        private static void ComposeFooter(IContainer container)
        {
            container.Row(row =>
            {
                row.RelativeItem().Text($"Kronos • Παραγωγή: {DateTime.Now:dd/MM/yyyy HH:mm}")
                   .FontSize(8).FontColor(Colors.Grey.Darken1);
                row.ConstantItem(100).AlignRight().Text(x =>
                {
                    x.DefaultTextStyle(s => s.FontSize(8).FontColor(Colors.Grey.Darken1));
                    x.Span("Σελίδα ");
                    x.CurrentPageNumber();
                    x.Span(" / ");
                    x.TotalPages();
                });
            });
        }

        private static void BodyCell(TableDescriptor table, string text, string? colorHex = null)
        {
            table.Cell().Element(c => c.PaddingVertical(3).PaddingHorizontal(4).BorderBottom(0.3f).BorderColor(Colors.Grey.Lighten2))
                .Text(text).FontColor(colorHex ?? Colors.Grey.Darken3);
        }

        private static void EnsureDirectoryFor(string filePath)
        {
            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
        }

        private static bool IsCompleted(Models.Obligation o) =>
            string.Equals(o.Status, "completed", StringComparison.OrdinalIgnoreCase);

        private static string EscapeCsv(string? value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            var needsQuote = value.Contains(';') || value.Contains('"') || value.Contains('\n') || value.Contains('\r');
            var escaped = value.Replace("\"", "\"\"");
            return needsQuote ? $"\"{escaped}\"" : escaped;
        }
    }
}
