using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using Kronos.Models;

namespace Kronos.Services
{
    public class DocumentsService
    {
        private static string DocumentsPath => AppPaths.DocumentsDir;

        public static List<Document> GetAllDocuments()
        {
            var documents = new List<Document>();
            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            var query = @"SELECT d.Id, d.ClientId, d.FileName, d.FilePath, d.UploadDate, d.Description,
                         c.Name FROM Documents d
                         LEFT JOIN Clients c ON d.ClientId = c.Id
                         ORDER BY d.UploadDate DESC";
            using var command = new SQLiteCommand(query, connection);
            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                documents.Add(new Document
                {
                    Id = reader.GetInt32(0),
                    ClientId = reader.GetInt32(1),
                    FileName = reader.GetString(2),
                    FilePath = reader.GetString(3),
                    UploadDate = reader.GetDateTime(4),
                    Description = reader.IsDBNull(5) ? null : reader.GetString(5),
                    Client = new Client { Name = reader.IsDBNull(6) ? "" : reader.GetString(6) }
                });
            }

            return documents;
        }

        public static List<Document> GetDocumentsByClientId(int clientId)
        {
            var documents = new List<Document>();
            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            var query = @"SELECT Id, ClientId, FileName, FilePath, UploadDate, Description 
                         FROM Documents WHERE ClientId = @clientId ORDER BY UploadDate DESC";
            using var command = new SQLiteCommand(query, connection);
            command.Parameters.AddWithValue("@clientId", clientId);
            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                documents.Add(new Document
                {
                    Id = reader.GetInt32(0),
                    ClientId = reader.GetInt32(1),
                    FileName = reader.GetString(2),
                    FilePath = reader.GetString(3),
                    UploadDate = reader.GetDateTime(4),
                    Description = reader.IsDBNull(5) ? null : reader.GetString(5)
                });
            }

            return documents;
        }

        public static Document? GetDocumentById(int id)
        {
            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            var query = "SELECT Id, ClientId, FileName, FilePath, UploadDate, Description FROM Documents WHERE Id = @id";
            using var command = new SQLiteCommand(query, connection);
            command.Parameters.AddWithValue("@id", id);
            using var reader = command.ExecuteReader();

            if (reader.Read())
            {
                return new Document
                {
                    Id = reader.GetInt32(0),
                    ClientId = reader.GetInt32(1),
                    FileName = reader.GetString(2),
                    FilePath = reader.GetString(3),
                    UploadDate = reader.GetDateTime(4),
                    Description = reader.IsDBNull(5) ? null : reader.GetString(5)
                };
            }

            return null;
        }

        public static bool UploadDocument(int clientId, string sourceFilePath, string? description = null)
        {
            try
            {
                if (!File.Exists(sourceFilePath))
                {
                    AppLog.Warn("UploadDocument: source file not found {Source}", sourceFilePath);
                    return false;
                }

                // Σημείωση: το source path το επιλέγει ο χρήστης μέσω OpenFileDialog,
                // άρα μπορεί να είναι οπουδήποτε στο filesystem (Desktop, Downloads, κλπ).
                // Ο έλεγχος για path traversal γίνεται στο destination path παρακάτω.

                // Check file size (max 100MB)
                var fileInfo = new FileInfo(sourceFilePath);
                const long maxFileSize = 100 * 1024 * 1024; // 100MB
                if (fileInfo.Length > maxFileSize)
                {
                    AppLog.Warn("UploadDocument: file too large {Size} bytes (max {Max})", fileInfo.Length, maxFileSize);
                    return false;
                }

                var fileName = Path.GetFileName(sourceFilePath);
                
                // Validate filename
                if (!ValidationHelper.IsValidFileName(fileName))
                {
                    AppLog.Warn("UploadDocument: invalid filename {FileName}", fileName);
                    return false;
                }

                var clientDir = Path.Combine(DocumentsPath, clientId.ToString());
                if (!Directory.Exists(clientDir))
                {
                    Directory.CreateDirectory(clientDir);
                }

                var uniqueFileName = $"{DateTime.Now:yyyyMMdd_HHmmss}_{fileName}";
                var destFilePath = Path.Combine(clientDir, uniqueFileName);
                
                // Validate destination path
                if (!ValidationHelper.IsValidFilePath(destFilePath, DocumentsPath))
                {
                    AppLog.Warn("UploadDocument: invalid destination path {Path}", destFilePath);
                    return false;
                }

                File.Copy(sourceFilePath, destFilePath, true);

                using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
                connection.Open();

                var query = @"INSERT INTO Documents (ClientId, FileName, FilePath, Description) 
                             VALUES (@clientId, @fileName, @filePath, @description)";
                using var command = new SQLiteCommand(query, connection);
                command.Parameters.AddWithValue("@clientId", clientId);
                command.Parameters.AddWithValue("@fileName", fileName);
                command.Parameters.AddWithValue("@filePath", destFilePath);
                command.Parameters.AddWithValue("@description", description ?? (object)DBNull.Value);

                command.ExecuteNonQuery();
                var newId = (int)connection.LastInsertRowId;
                AuditService.Log(AuditService.ActionCreate, "Document", newId,
                    $"clientId={clientId};fileName={fileName}");
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error uploading document for client {ClientId}", clientId);
                return false;
            }
        }

        public static bool DeleteDocument(int id)
        {
            try
            {
                var document = GetDocumentById(id);
                if (document == null || !File.Exists(document.FilePath))
                {
                    AppLog.Warn("DeleteDocument: document {Id} not found or file missing", id);
                    return false;
                }

                // Validate file path before deletion
                if (!ValidationHelper.IsValidFilePath(document.FilePath, DocumentsPath))
                {
                    AppLog.Warn("DeleteDocument: invalid file path {Path}", document.FilePath);
                    return false;
                }

                File.Delete(document.FilePath);

                using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
                connection.Open();

                var query = "DELETE FROM Documents WHERE Id = @id";
                using var command = new SQLiteCommand(query, connection);
                command.Parameters.AddWithValue("@id", id);
                command.ExecuteNonQuery();

                AuditService.Log(AuditService.ActionDelete, "Document", id,
                    $"fileName={document.FileName}");
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error deleting document {DocumentId}", id);
                return false;
            }
        }

        public static bool OpenDocument(int id)
        {
            var document = GetDocumentById(id);
            if (document == null || !File.Exists(document.FilePath))
            {
                AppLog.Warn("OpenDocument: document {Id} not found or file missing", id);
                return false;
            }

            try
            {
                // Validate file path before opening
                if (!ValidationHelper.IsValidFilePath(document.FilePath, DocumentsPath))
                {
                    AppLog.Warn("OpenDocument: invalid file path {Path}", document.FilePath);
                    return false;
                }

                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = document.FilePath,
                    UseShellExecute = true
                });
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error opening document {DocumentId}", id);
                return false;
            }
        }
    }
}

