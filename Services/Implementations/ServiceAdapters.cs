using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kronos.Models;
using Kronos.Services.Abstractions;

namespace Kronos.Services.Implementations
{
    // Οι παρακάτω adapter classes είναι λεπτοί wrappers γύρω από τα υπάρχοντα
    // static services. Επιτρέπουν:
    //   1. Constructor injection στους ViewModels (αντί static calls).
    //   2. Mock-able testing (π.χ. Moq) χωρίς εξάρτηση από SQLite.
    //   3. Σταδιακή μετάβαση: σε επόμενη iteration θα μεταφέρουμε την λογική
    //      μέσα σε instance classes και θα καταργήσουμε τα static.

    public sealed class AuthServiceAdapter : IAuthService
    {
        public User? CurrentUser => AuthService.CurrentUser;
        public bool Login(string username, string password) => AuthService.Login(username, password);
        public LoginResult TryLogin(string username, string password) => AuthService.TryLogin(username, password);
        public bool VerifyCurrentUserPassword(string password) => AuthService.VerifyCurrentUserPassword(password);
        public bool Register(string username, string password, string role = "accountant", bool mustChangePassword = false)
            => AuthService.Register(username, password, role, mustChangePassword);
        public bool ChangePassword(string oldPassword, string newPassword, out string error)
            => AuthService.ChangePassword(oldPassword, newPassword, out error);
        public void Logout() => AuthService.Logout();
        public bool IsAdmin() => AuthService.IsAdmin();
    }

    public sealed class ClientServiceAdapter : IClientService
    {
        public List<Client> GetAllClients()
        {
            using var _ = AppTelemetry.StartActivity("Clients.GetAll");
            return ClientService.GetAllClients();
        }
        public Client? GetClientById(int id)
        {
            using var a = AppTelemetry.StartActivity("Clients.GetById");
            AppTelemetry.AddTag(a, "client.id", id);
            return ClientService.GetClientById(id);
        }
        public bool CreateClient(Client client)
        {
            using var _ = AppTelemetry.StartActivity("Clients.Create");
            return ClientService.CreateClient(client);
        }
        public bool UpdateClient(Client client)
        {
            using var a = AppTelemetry.StartActivity("Clients.Update");
            AppTelemetry.AddTag(a, "client.id", client.Id);
            return ClientService.UpdateClient(client);
        }
        public bool DeleteClient(int id)
        {
            using var a = AppTelemetry.StartActivity("Clients.Delete");
            AppTelemetry.AddTag(a, "client.id", id);
            return ClientService.DeleteClient(id);
        }
        public List<Client> SearchClients(string? searchTerm, int limit = 500)
        {
            using var a = AppTelemetry.StartActivity("Clients.Search");
            AppTelemetry.AddTag(a, "search.limit", limit);
            AppTelemetry.AddTag(a, "search.hasTerm", !string.IsNullOrWhiteSpace(searchTerm));
            return ClientService.SearchClients(searchTerm, limit);
        }
        public (List<Client> Items, int TotalCount) GetClientsPage(int pageIndex, int pageSize, string? searchTerm = null)
        {
            using var a = AppTelemetry.StartActivity("Clients.GetPage");
            AppTelemetry.AddTag(a, "page.index", pageIndex);
            AppTelemetry.AddTag(a, "page.size", pageSize);
            return ClientService.GetClientsPage(pageIndex, pageSize, searchTerm);
        }
    }

    public sealed class ObligationsServiceAdapter : IObligationsService
    {
        public List<Obligation> GetAllObligations() => ObligationsService.GetAllObligations();
        public List<Obligation> GetObligationsByClientId(int clientId) => ObligationsService.GetObligationsByClientId(clientId);
        public Obligation? GetObligationById(int id) => ObligationsService.GetObligationById(id);
        public bool CreateObligation(Obligation obligation) => ObligationsService.CreateObligation(obligation);
        public bool UpdateObligation(Obligation obligation) => ObligationsService.UpdateObligation(obligation);
        public bool DeleteObligation(int id) => ObligationsService.DeleteObligation(id);
        public bool UpdateStatus(int id, string status) => ObligationsService.UpdateStatus(id, status);
    }

    public sealed class DocumentsServiceAdapter : IDocumentsService
    {
        public List<Document> GetAllDocuments() => DocumentsService.GetAllDocuments();
        public List<Document> GetDocumentsByClientId(int clientId) => DocumentsService.GetDocumentsByClientId(clientId);
        public Document? GetDocumentById(int id) => DocumentsService.GetDocumentById(id);
        public bool UploadDocument(int clientId, string sourceFilePath, string? description = null)
            => DocumentsService.UploadDocument(clientId, sourceFilePath, description);

        public async Task<bool> UploadDocumentAsync(int clientId, string sourceFilePath, string? description = null, CancellationToken ct = default)
        {
            // Μεταφέρουμε το sync upload σε thread pool ώστε να μην μπλοκάρει το UI.
            // Σε επόμενη iteration θα γραφτεί πλήρες async I/O path με FileStream.CopyToAsync.
            return await Task.Run(() => DocumentsService.UploadDocument(clientId, sourceFilePath, description), ct)
                .ConfigureAwait(false);
        }

        public bool DeleteDocument(int id) => DocumentsService.DeleteDocument(id);
        public bool OpenDocument(int id) => DocumentsService.OpenDocument(id);
    }

    public sealed class BackupServiceAdapter : IBackupService
    {
        public bool ExportToJson(string? filePath = null)
        {
            using var _ = AppTelemetry.StartActivity("Backup.ExportToJson");
            return BackupService.ExportToJson(filePath);
        }
        public bool ExportToZip(string? filePath = null)
        {
            using var _ = AppTelemetry.StartActivity("Backup.ExportToZip");
            return BackupService.ExportToZip(filePath);
        }
        public bool ImportFromJson(string filePath)
        {
            using var _ = AppTelemetry.StartActivity("Backup.ImportFromJson");
            return BackupService.ImportFromJson(filePath);
        }

        public bool ImportFromZip(string filePath)
        {
            using var _ = AppTelemetry.StartActivity("Backup.ImportFromZip");
            return BackupService.ImportFromZip(filePath);
        }

        public async Task<bool> ExportToZipAsync(string? filePath = null, CancellationToken ct = default)
        {
            using var activity = AppTelemetry.StartActivity("Backup.ExportToZipAsync");
            try
            {
                return await BackupService.ExportToZipAsync(filePath, ct).ConfigureAwait(false);
            }
            catch (System.Exception ex)
            {
                AppTelemetry.RecordException(activity, ex);
                throw;
            }
        }
    }
}
