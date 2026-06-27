using Kronos.Models;
using Kronos.Services.Abstractions;
using Kronos.ViewModels;
using Moq;
using Xunit;

namespace Kronos.Tests
{
    public class LoginViewModelTests
    {
        private static LoginViewModel CreateVm(
            out Mock<IAuthService> auth,
            out Mock<IDialogService> dialog,
            out Mock<ILocalizationService> loc)
        {
            auth = new Mock<IAuthService>();
            dialog = new Mock<IDialogService>();
            loc = new Mock<ILocalizationService>();
            loc.Setup(l => l.Get(It.IsAny<string>())).Returns((string k) => k);
            loc.Setup(l => l.Format(It.IsAny<string>(), It.IsAny<object[]>()))
                .Returns((string k, object[] a) => a.Length == 0 ? k : string.Format(k, a));
            return new LoginViewModel(auth.Object, dialog.Object, loc.Object);
        }

        [Fact]
        public void ExecuteLogin_WithEmptyUsername_SetsErrorMessage()
        {
            var vm = CreateVm(out var auth, out _, out _);
            vm.Username = "";
            vm.Password = "some";

            vm.LoginCommand.Execute(null);

            Assert.Equal("Login.ErrorEmpty", vm.ErrorMessage);
            auth.Verify(a => a.TryLogin(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public void ExecuteLogin_WithEmptyPassword_SetsErrorMessage()
        {
            var vm = CreateVm(out var auth, out _, out _);
            vm.Username = "admin";
            vm.Password = "   ";

            vm.LoginCommand.Execute(null);

            Assert.Equal("Login.ErrorEmpty", vm.ErrorMessage);
            auth.Verify(a => a.TryLogin(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public void ExecuteLogin_WithInvalidCredentials_SetsInvalidCredentialsMessage()
        {
            var vm = CreateVm(out var auth, out _, out _);
            auth.Setup(a => a.TryLogin("user", "bad"))
                .Returns(new LoginResult(false, LoginFailureReason.BadCredentials));
            vm.Username = "user";
            vm.Password = "bad";

            vm.LoginCommand.Execute(null);

            Assert.Equal("Login.Error", vm.ErrorMessage);
        }

        [Fact]
        public void PropertyChanged_FiresForUsername()
        {
            var vm = CreateVm(out _, out _, out _);
            string? changed = null;
            vm.PropertyChanged += (_, e) => changed = e.PropertyName;

            vm.Username = "alice";

            Assert.Equal(nameof(vm.Username), changed);
            Assert.Equal("alice", vm.Username);
        }
    }
}
