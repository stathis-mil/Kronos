using System;
using System.Collections.Generic;
using Moq;
using Kronos.Models;
using Kronos.Services.Abstractions;
using Kronos.Services.Implementations;
using Xunit;

namespace Kronos.Tests
{
    public class NotificationServiceTests
    {
        private static Obligation Ob(int id, int clientId, string title, DateTime due, string status = "pending")
            => new Obligation { Id = id, ClientId = clientId, Title = title, DueDate = due, Status = status };

        private static NotificationService CreateService(
            List<Obligation> obligations,
            List<Client>? clients = null,
            List<Document>? documents = null)
        {
            var obMock = new Mock<IObligationsService>();
            obMock.Setup(o => o.GetAllObligations()).Returns(obligations);

            var clMock = new Mock<IClientService>();
            clMock.Setup(c => c.GetAllClients()).Returns(clients ?? new List<Client>());

            var docMock = new Mock<IDocumentsService>();
            docMock.Setup(d => d.GetAllDocuments()).Returns(documents ?? new List<Document>());

            return new NotificationService(clMock.Object, obMock.Object, docMock.Object);
        }

        [Fact]
        public void GetOverdue_ReturnsOnlyPast_NonCompleted_SortedByDueDate()
        {
            var today = DateTime.Today;
            var data = new List<Obligation>
            {
                Ob(1, 1, "Παλιά ΦΠΑ", today.AddDays(-10)),
                Ob(2, 1, "Σήμερα",    today),
                Ob(3, 1, "Μέλλον",    today.AddDays(5)),
                Ob(4, 1, "Ολοκλ. παλιό", today.AddDays(-20), "completed"),
                Ob(5, 1, "Παλαιότερη", today.AddDays(-30)),
            };

            var svc = CreateService(data);

            var overdue = svc.GetOverdueObligations();

            Assert.Equal(2, overdue.Count);
            Assert.Equal(5, overdue[0].Id);
            Assert.Equal(1, overdue[1].Id);
        }

        [Fact]
        public void GetUpcoming_WithDefault7Days_IncludesToday()
        {
            var today = DateTime.Today;
            var data = new List<Obligation>
            {
                Ob(1, 1, "Σήμερα",  today),
                Ob(2, 1, "Αύριο",   today.AddDays(1)),
                Ob(3, 1, "+6",      today.AddDays(6)),
                Ob(4, 1, "+7",      today.AddDays(7)),
                Ob(5, 1, "+8",      today.AddDays(8)),
                Ob(6, 1, "Χθες",    today.AddDays(-1)),
                Ob(7, 1, "Ολοκλ.",  today.AddDays(2), "completed"),
            };

            var svc = CreateService(data);

            var upcoming = svc.GetUpcomingObligations(7);

            Assert.Equal(4, upcoming.Count);
            Assert.DoesNotContain(upcoming, o => o.Id == 5);
            Assert.DoesNotContain(upcoming, o => o.Id == 6);
            Assert.DoesNotContain(upcoming, o => o.Id == 7);
            Assert.Equal(1, upcoming[0].Id);
        }

        [Fact]
        public void Summary_AggregatesKpisCorrectly()
        {
            var today = DateTime.Today;
            var obligations = new List<Obligation>
            {
                Ob(1, 1, "Overdue", today.AddDays(-1)),
                Ob(2, 1, "Today",   today),
                Ob(3, 1, "NextWeek", today.AddDays(3)),
                Ob(4, 1, "FarFuture", today.AddDays(45)),
                Ob(5, 1, "Completed", today.AddDays(-5), "completed"),
            };
            var clients = new List<Client>
            {
                new Client { Id = 1, Name = "A" }, new Client { Id = 2, Name = "B" }
            };
            var documents = new List<Document>
            {
                new Document { Id = 1, ClientId = 1, FileName = "f1.pdf" },
                new Document { Id = 2, ClientId = 1, FileName = "f2.pdf" },
                new Document { Id = 3, ClientId = 2, FileName = "f3.pdf" },
            };

            var svc = CreateService(obligations, clients, documents);
            var s = svc.GetDashboardSummary(upcomingDays: 30);

            Assert.Equal(2, s.TotalClients);
            Assert.Equal(3, s.TotalDocuments);
            Assert.Equal(4, s.PendingObligations);
            Assert.Equal(1, s.CompletedObligations);
            Assert.Equal(1, s.OverdueObligations);
            Assert.Equal(1, s.DueTodayObligations);
            Assert.Equal(2, s.DueThisWeekObligations);
            Assert.Equal(2, s.Upcoming.Count);
            Assert.Single(s.Overdue);
        }

        [Fact]
        public void StatusCompletedIsCaseInsensitive()
        {
            var today = DateTime.Today;
            var data = new List<Obligation>
            {
                Ob(1, 1, "x", today.AddDays(-1), "COMPLETED"),
                Ob(2, 1, "y", today.AddDays(-1), "Completed"),
                Ob(3, 1, "z", today.AddDays(-1), "pending"),
            };

            var svc = CreateService(data);
            var overdue = svc.GetOverdueObligations();

            Assert.Single(overdue);
            Assert.Equal(3, overdue[0].Id);
        }
    }
}
