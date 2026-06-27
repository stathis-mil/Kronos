using System.Collections.Generic;
using Kronos.Models;

namespace Kronos.Services.Abstractions
{
    public interface IObligationsService
    {
        List<Obligation> GetAllObligations();
        List<Obligation> GetObligationsByClientId(int clientId);
        Obligation? GetObligationById(int id);
        bool CreateObligation(Obligation obligation);
        bool UpdateObligation(Obligation obligation);
        bool DeleteObligation(int id);
        bool UpdateStatus(int id, string status);
    }
}
