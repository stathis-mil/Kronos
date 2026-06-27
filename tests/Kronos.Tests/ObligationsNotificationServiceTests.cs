using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using Kronos.Models;
using Kronos.Services;
using Kronos.Services.Abstractions;
using Kronos.Services.Implementations;
using Kronos.Tests.TestSupport;
using Xunit;

namespace Kronos.Tests
{
    public class ObligationsNotificationServiceTests
    {
        private static ObligationsNotificationService CreateSvc(
            List<Obligation> obligations,
            List<Client>? clients = null,
            Mock<IEmailSender>? email = null,
            NotificationSettings? settings = null)
        {
            var oSvc = new Mock<IObligationsService>();
            oSvc.Setup(x => x.GetAllObligations()).Returns(obligations);

            var cSvc = new Mock<IClientService>();
            cSvc.Setup(x => x.GetAllClients()).Returns(clients ?? new List<Client>());

            if (email is null)
            {
                // Default mock — τα custom mocks τα σεβόμαστε ως έχουν (μην
                // ξαναγράφουμε τυχόν callbacks του caller).
                email = new Mock<IEmailSender>();
                email.SetupGet(e => e.IsConfigured).Returns(true);
                email.Setup(e => e.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
                     .ReturnsAsync(true);
            }

            settings ??= new NotificationSettings
            {
                DaysBeforeDue = 7,
                EmailEnabled = true,
                DefaultRecipient = "ops@example.com",
                CheckIntervalHours = 12,
            };

            return new ObligationsNotificationService(
                oSvc.Object, cSvc.Object, email.Object, Options.Monitor(settings));
        }

        [Fact]
        public async Task CheckAndNotifyAsync_NoItems_ReturnsZero_AndSendsNothing()
        {
            var email = new Mock<IEmailSender>();
            email.SetupGet(e => e.IsConfigured).Returns(true);

            var svc = CreateSvc(new List<Obligation>(), email: email);

            var count = await svc.CheckAndNotifyAsync();

            Assert.Equal(0, count);
            email.Verify(e => e.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Fact]
        public async Task CheckAndNotifyAsync_UpcomingAndOverdue_CountsBoth()
        {
            var obligations = new List<Obligation>
            {
                new() { Id = 1, ClientId = 1, Title = "Οverdue ΦΠΑ",
                        DueDate = DateTime.Today.AddDays(-5), Status = "pending" },
                new() { Id = 2, ClientId = 1, Title = "Upcoming Ε3",
                        DueDate = DateTime.Today.AddDays(3),  Status = "pending" },
                new() { Id = 3, ClientId = 1, Title = "Far future",
                        DueDate = DateTime.Today.AddDays(30), Status = "pending" },
                new() { Id = 4, ClientId = 1, Title = "Completed",
                        DueDate = DateTime.Today.AddDays(-1), Status = "completed" },
            };

            var svc = CreateSvc(obligations);

            var count = await svc.CheckAndNotifyAsync();

            // 1 overdue + 1 upcoming = 2 (η completed αγνοείται, η far future εκτός window)
            Assert.Equal(2, count);
        }

        [Fact]
        public async Task CheckAndNotifyAsync_EmailDisabled_DoesNotSend()
        {
            var email = new Mock<IEmailSender>();
            email.SetupGet(e => e.IsConfigured).Returns(true);

            var obligations = new List<Obligation>
            {
                new() { Id = 1, ClientId = 1, Title = "Οverdue",
                        DueDate = DateTime.Today.AddDays(-1), Status = "pending" },
            };

            var settings = new NotificationSettings
            {
                EmailEnabled = false, DefaultRecipient = "a@b.com", DaysBeforeDue = 7
            };
            var svc = CreateSvc(obligations, email: email, settings: settings);

            await svc.CheckAndNotifyAsync();

            email.Verify(e => e.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Fact]
        public async Task CheckAndNotifyAsync_NoRecipient_DoesNotSend()
        {
            var email = new Mock<IEmailSender>();
            email.SetupGet(e => e.IsConfigured).Returns(true);

            var obligations = new List<Obligation>
            {
                new() { Id = 1, ClientId = 1, Title = "Οverdue",
                        DueDate = DateTime.Today.AddDays(-1), Status = "pending" },
            };

            var settings = new NotificationSettings
            {
                EmailEnabled = true, DefaultRecipient = null, DaysBeforeDue = 7
            };
            var svc = CreateSvc(obligations, email: email, settings: settings);

            await svc.CheckAndNotifyAsync();

            email.Verify(e => e.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Fact]
        public async Task CheckAndNotifyAsync_SendsEmailWithSummary()
        {
            EmailMessage? captured = null;
            var email = new Mock<IEmailSender>();
            email.SetupGet(e => e.IsConfigured).Returns(true);
            email.Setup(e => e.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
                 .Callback<EmailMessage, CancellationToken>((m, _) => captured = m)
                 .ReturnsAsync(true);

            var obligations = new List<Obligation>
            {
                new() { Id = 1, ClientId = 1, Title = "ΦΠΑ Q1",
                        DueDate = DateTime.Today.AddDays(-2), Status = "pending" },
                new() { Id = 2, ClientId = 2, Title = "E3",
                        DueDate = DateTime.Today.AddDays(3),  Status = "pending" },
            };
            var clients = new List<Client>
            {
                new() { Id = 1, Name = "Παπαδόπουλος", AFM = "111" },
                new() { Id = 2, Name = "Smith Ltd",    AFM = "222" },
            };

            var svc = CreateSvc(obligations, clients: clients, email: email);

            await svc.CheckAndNotifyAsync();

            Assert.NotNull(captured);
            Assert.Single(captured!.To);
            Assert.Equal("ops@example.com", captured.To[0]);
            Assert.Contains("ΦΠΑ Q1", captured.BodyHtml);
            Assert.Contains("Smith Ltd", captured.BodyHtml);
            // Τα εκπρόθεσμα εμφανίζονται πριν τα upcoming
            var overdueIdx = captured.BodyHtml.IndexOf("Εκπρόθεσμες", StringComparison.OrdinalIgnoreCase);
            var upcomingIdx = captured.BodyHtml.IndexOf("ημερών", StringComparison.OrdinalIgnoreCase);
            Assert.True(overdueIdx >= 0 && upcomingIdx > overdueIdx);
        }
    }

    public class SmtpEmailSenderTests
    {
        private static SmtpEmailSender Make(EmailSettings s) =>
            new SmtpEmailSender(Options.Monitor(s));

        [Fact]
        public void IsConfigured_FalseWhenHostMissing()
        {
            var sender = Make(new EmailSettings { FromAddress = "a@b.com" });
            Assert.False(sender.IsConfigured);
        }

        [Fact]
        public void IsConfigured_FalseWhenFromMissing()
        {
            var sender = Make(new EmailSettings { SmtpHost = "smtp.example.com" });
            Assert.False(sender.IsConfigured);
        }

        [Fact]
        public void IsConfigured_TrueWhenHostAndFromSet()
        {
            var sender = Make(new EmailSettings
            {
                SmtpHost = "smtp.example.com",
                FromAddress = "a@b.com"
            });
            Assert.True(sender.IsConfigured);
        }

        [Fact]
        public async Task SendAsync_NoRecipients_ReturnsFalse()
        {
            var sender = Make(new EmailSettings
            {
                SmtpHost = "smtp.example.com",
                FromAddress = "a@b.com"
            });
            var ok = await sender.SendAsync(new EmailMessage { To = Array.Empty<string>() });
            Assert.False(ok);
        }

        [Fact]
        public async Task SendAsync_NotConfigured_ReturnsFalse()
        {
            var sender = Make(new EmailSettings());
            var ok = await sender.SendAsync(new EmailMessage
            {
                To = new[] { "x@y.com" }
            });
            Assert.False(ok);
        }
    }
}
