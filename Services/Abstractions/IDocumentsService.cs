using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kronos.Models;

namespace Kronos.Services.Abstractions
{
    public interface IDocumentsService
    {
        List<Document> GetAllDocuments();
        List<Document> GetDocumentsByClientId(int clientId);
        Document? GetDocumentById(int id);
        bool UploadDocument(int clientId, string sourceFilePath, string? description = null);

        /// <summary>
        /// Async version του UploadDocument για μεγάλα αρχεία (αποφυγή UI freeze).
        /// </summary>
        Task<bool> UploadDocumentAsync(int clientId, string sourceFilePath, string? description = null, CancellationToken ct = default);

        bool DeleteDocument(int id);
        bool OpenDocument(int id);
    }
}
