using System.Threading;
using System.Threading.Tasks;

namespace Kronos.Services.Abstractions
{
    public interface IBackupService
    {
        bool ExportToJson(string? filePath = null);
        bool ExportToZip(string? filePath = null);
        bool ImportFromJson(string filePath);
        bool ImportFromZip(string filePath);

        Task<bool> ExportToZipAsync(string? filePath = null, CancellationToken ct = default);
    }
}
