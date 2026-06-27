using System;
using System.Collections.Generic;
using System.Linq;
using Moq;
using Kronos.Models;
using Kronos.Services;
using Kronos.Services.Abstractions;
using Kronos.ViewModels;
using Xunit;

namespace Kronos.Tests
{
    public class ClientViewModelTests
    {
        private static List<Client> SampleClients() => new()
        {
            new Client { Id = 1, Name = "Παπαδόπουλος Α.Ε.", AFM = "123456789", Email = "info@papa.gr" },
            new Client { Id = 2, Name = "Smith Ltd",        AFM = "987654321", Email = "hello@smith.com" },
            new Client { Id = 3, Name = "Δημητρίου",        AFM = "555111222", Email = "dim@mail.gr" },
        };

        private static ClientViewModel CreateVm(
            out Mock<IClientService> clients,
            out Mock<IDialogService> dialog)
        {
            clients = new Mock<IClientService>();
            var data = SampleClients();

            // Ίδιο filter με in-memory: Name/AFM/Email, σελιδοποίηση
            clients.Setup(c => c.GetClientsPage(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string?>()))
                   .Returns<int, int, string?>((pageIndex, pageSize, term) =>
                   {
                       IEnumerable<Client> q = data;
                       if (!string.IsNullOrWhiteSpace(term))
                       {
                           q = data.Where(x =>
                               (x.Name  != null && x.Name.Contains(term,  StringComparison.OrdinalIgnoreCase)) ||
                               (x.AFM   != null && x.AFM.Contains(term,   StringComparison.OrdinalIgnoreCase)) ||
                               (x.Email != null && x.Email.Contains(term, StringComparison.OrdinalIgnoreCase)));
                       }
                       var list = q.ToList();
                       var total = list.Count;
                       var page = list.Skip(pageIndex * pageSize).Take(pageSize).ToList();
                       return (page, total);
                   });

            dialog = new Mock<IDialogService>();
            return new ClientViewModel(clients.Object, dialog.Object, new AppSettings());
        }

        [Fact]
        public void Constructor_LoadsClientsFromService()
        {
            var vm = CreateVm(out var clients, out _);

            Assert.Equal(3, vm.FilteredClients.Count);
            clients.Verify(c => c.GetClientsPage(0, It.IsAny<int>(), null), Times.AtLeastOnce);
        }

        [Fact]
        public void SearchText_FiltersByName_CaseInsensitive()
        {
            var vm = CreateVm(out _, out _);

            vm.SearchText = "papa";

            Assert.Single(vm.FilteredClients);
            Assert.Equal("Παπαδόπουλος Α.Ε.", vm.FilteredClients[0].Name);
        }

        [Fact]
        public void SearchText_FiltersByAfm()
        {
            var vm = CreateVm(out _, out _);

            vm.SearchText = "987654321";

            Assert.Single(vm.FilteredClients);
            Assert.Equal("Smith Ltd", vm.FilteredClients[0].Name);
        }

        [Fact]
        public void SearchText_FiltersByEmail()
        {
            var vm = CreateVm(out _, out _);

            vm.SearchText = "@mail.gr";

            Assert.Single(vm.FilteredClients);
            Assert.Equal("Δημητρίου", vm.FilteredClients[0].Name);
        }

        [Fact]
        public void SearchText_NoMatches_EmptyFilteredCollection()
        {
            var vm = CreateVm(out _, out _);

            vm.SearchText = "nonexistent-xyz-123";

            Assert.Empty(vm.FilteredClients);
        }

        [Fact]
        public void Delete_WhenUserConfirms_CallsDeleteAndReloads()
        {
            var vm = CreateVm(out var clients, out var dialog);
            vm.SelectedClient = vm.FilteredClients[0];

            dialog.Setup(d => d.Confirm(It.IsAny<string>(), It.IsAny<string>())).Returns(true);
            clients.Setup(c => c.DeleteClient(1)).Returns(true);

            vm.DeleteCommand.Execute(null);

            clients.Verify(c => c.DeleteClient(1), Times.Once);
            // Reload: GetClientsPage μετά τη διαγραφή.
            clients.Verify(c => c.GetClientsPage(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string?>()), Times.AtLeast(2));
        }

        [Fact]
        public void Delete_WhenUserDeclines_DoesNotCallService()
        {
            var vm = CreateVm(out var clients, out var dialog);
            vm.SelectedClient = vm.FilteredClients[0];

            dialog.Setup(d => d.Confirm(It.IsAny<string>(), It.IsAny<string>())).Returns(false);

            vm.DeleteCommand.Execute(null);

            clients.Verify(c => c.DeleteClient(It.IsAny<int>()), Times.Never);
        }

        [Fact]
        public void Delete_WhenNoSelection_DoesNothing()
        {
            var vm = CreateVm(out var clients, out var dialog);
            vm.SelectedClient = null;

            vm.DeleteCommand.Execute(null);

            dialog.Verify(d => d.Confirm(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
            clients.Verify(c => c.DeleteClient(It.IsAny<int>()), Times.Never);
        }

        [Fact]
        public void Delete_WhenServiceFails_ShowsErrorDialog()
        {
            var vm = CreateVm(out var clients, out var dialog);
            vm.SelectedClient = vm.FilteredClients[1];

            dialog.Setup(d => d.Confirm(It.IsAny<string>(), It.IsAny<string>())).Returns(true);
            clients.Setup(c => c.DeleteClient(2)).Returns(false);

            vm.DeleteCommand.Execute(null);

            dialog.Verify(d => d.ShowError(It.IsAny<string>(), It.IsAny<string?>()), Times.Once);
        }
    }
}
