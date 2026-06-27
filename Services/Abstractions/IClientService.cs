using System.Collections.Generic;
using Kronos.Models;

namespace Kronos.Services.Abstractions
{
    public interface IClientService
    {
        List<Client> GetAllClients();
        Client? GetClientById(int id);
        bool CreateClient(Client client);
        bool UpdateClient(Client client);
        bool DeleteClient(int id);

        /// <summary>SQL-level LIKE search (case-insensitive) με server-side wildcards.</summary>
        List<Client> SearchClients(string? searchTerm, int limit = 500);

        /// <summary>Επιστρέφει σελίδα πελατών + συνολικό count (για pagination UI).</summary>
        (List<Client> Items, int TotalCount) GetClientsPage(int pageIndex, int pageSize, string? searchTerm = null);
    }
}
