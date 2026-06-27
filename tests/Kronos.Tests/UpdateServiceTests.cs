using System.Threading.Tasks;
using Kronos.Services;
using Kronos.Services.Implementations;
using Xunit;

namespace Kronos.Tests
{
    public class UpdateServiceTests
    {
        [Fact]
        public void IsConfigured_FalseWhenNoFeedUrl()
        {
            var svc = new VelopackUpdateService(new UpdateSettings { FeedUrl = null });
            Assert.False(svc.IsConfigured);
        }

        [Fact]
        public void IsConfigured_FalseWhenFeedUrlIsEmpty()
        {
            var svc = new VelopackUpdateService(new UpdateSettings { FeedUrl = "   " });
            Assert.False(svc.IsConfigured);
        }

        [Fact]
        public async Task CheckForUpdate_NoManager_ReturnsFalse()
        {
            var svc = new VelopackUpdateService(new UpdateSettings { FeedUrl = null });
            var result = await svc.CheckForUpdateAsync();
            Assert.False(result.UpdateAvailable);
        }

        [Fact]
        public async Task DownloadUpdate_WithoutCheck_ReturnsFalse()
        {
            var svc = new VelopackUpdateService(new UpdateSettings { FeedUrl = null });
            var ok = await svc.DownloadUpdateAsync();
            Assert.False(ok);
        }

        [Fact]
        public void ApplyAndRestart_NoPendingUpdate_DoesNotThrow()
        {
            var svc = new VelopackUpdateService(new UpdateSettings());
            var ex = Record.Exception(() => svc.ApplyAndRestart());
            Assert.Null(ex);
        }
    }
}
