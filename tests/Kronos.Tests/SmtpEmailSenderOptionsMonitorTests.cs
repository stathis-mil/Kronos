using Microsoft.Extensions.Options;
using Kronos.Services;
using Kronos.Services.Implementations;
using Kronos.Tests.TestSupport;
using Xunit;

namespace Kronos.Tests
{
    /// <summary>
    /// Ελέγχει ότι το <see cref="SmtpEmailSender"/> βλέπει live τις αλλαγές
    /// ρυθμίσεων μέσω <see cref="IOptionsMonitor{TOptions}"/> — δηλαδή χωρίς
    /// restart της εφαρμογής.
    /// </summary>
    public class SmtpEmailSenderOptionsMonitorTests
    {
        [Fact]
        public void IsConfigured_ReflectsLatestOptionsSnapshot()
        {
            var monitor = new TestOptionsMonitor<EmailSettings>(new EmailSettings());
            var sender = new SmtpEmailSender(monitor);

            Assert.False(sender.IsConfigured);

            monitor.Push(new EmailSettings
            {
                SmtpHost = "smtp.example.com",
                FromAddress = "notifier@example.com",
                SmtpPort = 587,
                UseSsl = true,
            });

            Assert.True(sender.IsConfigured);
        }

        [Fact]
        public void IsConfigured_GoesBackToFalse_WhenSettingsCleared()
        {
            var monitor = new TestOptionsMonitor<EmailSettings>(new EmailSettings
            {
                SmtpHost = "smtp.example.com",
                FromAddress = "from@example.com",
            });
            var sender = new SmtpEmailSender(monitor);
            Assert.True(sender.IsConfigured);

            monitor.Push(new EmailSettings { SmtpHost = null, FromAddress = string.Empty });
            Assert.False(sender.IsConfigured);
        }

    }
}
