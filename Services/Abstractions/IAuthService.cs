using Kronos.Models;

namespace Kronos.Services.Abstractions
{
    public interface IAuthService
    {
        User? CurrentUser { get; }
        bool Login(string username, string password);
        LoginResult TryLogin(string username, string password);
        bool VerifyCurrentUserPassword(string password);
        bool Register(string username, string password, string role = "accountant", bool mustChangePassword = false);
        bool ChangePassword(string oldPassword, string newPassword, out string error);
        void Logout();
        bool IsAdmin();
    }
}
