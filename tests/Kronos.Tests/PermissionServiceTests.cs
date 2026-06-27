using System.ComponentModel;
using Moq;
using Kronos.Models;
using Kronos.Services.Abstractions;
using Kronos.Services.Implementations;
using Xunit;

namespace Kronos.Tests
{
    public class PermissionServiceTests
    {
        private static PermissionService Svc(string? role, out Mock<IAuthService> auth)
        {
            auth = new Mock<IAuthService>();
            auth.SetupGet(a => a.CurrentUser).Returns(role is null
                ? (User?)null
                : new User { Id = 1, Username = "u", PasswordHash = "x", Role = role });
            return new PermissionService(auth.Object);
        }

        [Fact]
        public void Admin_HasAllPermissions()
        {
            var svc = Svc(Roles.Admin, out _);
            foreach (Permission p in System.Enum.GetValues<Permission>())
                Assert.True(svc.Can(p), $"admin should have {p}");
            Assert.True(svc.IsAdmin);
        }

        [Fact]
        public void Accountant_CannotDeleteClients_ButCanCreate()
        {
            var svc = Svc(Roles.Accountant, out _);
            Assert.True(svc.Can(Permission.ClientsCreate));
            Assert.True(svc.Can(Permission.ClientsEdit));
            Assert.False(svc.Can(Permission.ClientsDelete));
            Assert.False(svc.IsAdmin);
        }

        [Fact]
        public void Accountant_CannotAccessAdminTools()
        {
            var svc = Svc(Roles.Accountant, out _);
            Assert.False(svc.Can(Permission.DatabaseExplorer));
            Assert.False(svc.Can(Permission.UserManagement));
            Assert.False(svc.Can(Permission.AuditLogView));
        }

        [Fact]
        public void Viewer_OnlyHasReadPermissions()
        {
            var svc = Svc(Roles.Viewer, out _);
            Assert.True(svc.Can(Permission.ClientsView));
            Assert.True(svc.Can(Permission.ObligationsView));
            Assert.True(svc.Can(Permission.DocumentsView));
            Assert.True(svc.Can(Permission.ReportsView));

            Assert.False(svc.Can(Permission.ClientsCreate));
            Assert.False(svc.Can(Permission.ClientsEdit));
            Assert.False(svc.Can(Permission.ClientsDelete));
            Assert.False(svc.Can(Permission.DocumentsUpload));
            Assert.False(svc.Can(Permission.BackupsExport));
        }

        [Fact]
        public void NoUser_HasNoPermissions()
        {
            var svc = Svc(null, out _);
            foreach (Permission p in System.Enum.GetValues<Permission>())
                Assert.False(svc.Can(p));
            Assert.Null(svc.CurrentRole);
            Assert.False(svc.IsAdmin);
        }

        [Fact]
        public void UnknownRole_HasNoPermissions()
        {
            var svc = Svc("ceo", out _);
            Assert.False(svc.Can(Permission.ClientsView));
        }

        [Fact]
        public void Role_IsCaseInsensitive()
        {
            var svc = Svc("ADMIN", out _);
            Assert.True(svc.IsAdmin);
            Assert.True(svc.Can(Permission.DatabaseExplorer));
        }

        [Fact]
        public void Refresh_RaisesPropertyChanged()
        {
            var svc = Svc(Roles.Accountant, out _);
            var raised = 0;
            ((INotifyPropertyChanged)svc).PropertyChanged += (_, __) => raised++;

            svc.Refresh();

            Assert.True(raised > 0);
        }
    }
}
