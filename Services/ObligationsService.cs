using System;
using System.Collections.Generic;
using System.Data.SQLite;
using Kronos.Models;

namespace Kronos.Services
{
    public class ObligationsService
    {
        public static List<Obligation> GetAllObligations()
        {
            var obligations = new List<Obligation>();
            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            var query = @"SELECT o.Id, o.ClientId, o.Title, o.Category, o.DueDate, o.Status, o.Notes, o.CreatedAt,
                         c.Name FROM Obligations o
                         LEFT JOIN Clients c ON o.ClientId = c.Id
                         ORDER BY o.DueDate";
            using var command = new SQLiteCommand(query, connection);
            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                obligations.Add(new Obligation
                {
                    Id = reader.GetInt32(0),
                    ClientId = reader.GetInt32(1),
                    Title = reader.GetString(2),
                    Category = reader.GetString(3),
                    DueDate = reader.GetDateTime(4),
                    Status = reader.GetString(5),
                    Notes = reader.IsDBNull(6) ? null : reader.GetString(6),
                    CreatedAt = reader.GetDateTime(7),
                    Client = new Client { Name = reader.IsDBNull(8) ? "" : reader.GetString(8) }
                });
            }

            return obligations;
        }

        public static List<Obligation> GetObligationsByClientId(int clientId)
        {
            var obligations = new List<Obligation>();
            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            var query = @"SELECT Id, ClientId, Title, Category, DueDate, Status, Notes, CreatedAt 
                         FROM Obligations WHERE ClientId = @clientId ORDER BY DueDate";
            using var command = new SQLiteCommand(query, connection);
            command.Parameters.AddWithValue("@clientId", clientId);
            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                obligations.Add(new Obligation
                {
                    Id = reader.GetInt32(0),
                    ClientId = reader.GetInt32(1),
                    Title = reader.GetString(2),
                    Category = reader.GetString(3),
                    DueDate = reader.GetDateTime(4),
                    Status = reader.GetString(5),
                    Notes = reader.IsDBNull(6) ? null : reader.GetString(6),
                    CreatedAt = reader.GetDateTime(7)
                });
            }

            return obligations;
        }

        public static Obligation? GetObligationById(int id)
        {
            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            var query = "SELECT Id, ClientId, Title, Category, DueDate, Status, Notes, CreatedAt FROM Obligations WHERE Id = @id";
            using var command = new SQLiteCommand(query, connection);
            command.Parameters.AddWithValue("@id", id);
            using var reader = command.ExecuteReader();

            if (reader.Read())
            {
                return new Obligation
                {
                    Id = reader.GetInt32(0),
                    ClientId = reader.GetInt32(1),
                    Title = reader.GetString(2),
                    Category = reader.GetString(3),
                    DueDate = reader.GetDateTime(4),
                    Status = reader.GetString(5),
                    Notes = reader.IsDBNull(6) ? null : reader.GetString(6),
                    CreatedAt = reader.GetDateTime(7)
                };
            }

            return null;
        }

        public static bool CreateObligation(Obligation obligation)
        {
            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            var query = @"INSERT INTO Obligations (ClientId, Title, Category, DueDate, Status, Notes) 
                         VALUES (@clientId, @title, @category, @dueDate, @status, @notes)";
            using var command = new SQLiteCommand(query, connection);
            command.Parameters.AddWithValue("@clientId", obligation.ClientId);
            command.Parameters.AddWithValue("@title", obligation.Title);
            command.Parameters.AddWithValue("@category", obligation.Category);
            command.Parameters.AddWithValue("@dueDate", obligation.DueDate);
            command.Parameters.AddWithValue("@status", obligation.Status);
            command.Parameters.AddWithValue("@notes", obligation.Notes ?? (object)DBNull.Value);

            try
            {
                command.ExecuteNonQuery();
                var newId = (int)connection.LastInsertRowId;
                AuditService.Log(AuditService.ActionCreate, "Obligation", newId,
                    $"clientId={obligation.ClientId};title={obligation.Title};category={obligation.Category}");
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error creating obligation for client {ClientId}", obligation.ClientId);
                return false;
            }
        }

        public static bool UpdateObligation(Obligation obligation)
        {
            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            var query = @"UPDATE Obligations SET ClientId = @clientId, Title = @title, Category = @category, 
                         DueDate = @dueDate, Status = @status, Notes = @notes WHERE Id = @id";
            using var command = new SQLiteCommand(query, connection);
            command.Parameters.AddWithValue("@id", obligation.Id);
            command.Parameters.AddWithValue("@clientId", obligation.ClientId);
            command.Parameters.AddWithValue("@title", obligation.Title);
            command.Parameters.AddWithValue("@category", obligation.Category);
            command.Parameters.AddWithValue("@dueDate", obligation.DueDate);
            command.Parameters.AddWithValue("@status", obligation.Status);
            command.Parameters.AddWithValue("@notes", obligation.Notes ?? (object)DBNull.Value);

            try
            {
                command.ExecuteNonQuery();
                AuditService.Log(AuditService.ActionUpdate, "Obligation", obligation.Id,
                    $"title={obligation.Title};status={obligation.Status}");
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error updating obligation {ObligationId}", obligation.Id);
                return false;
            }
        }

        public static bool DeleteObligation(int id)
        {
            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            var query = "DELETE FROM Obligations WHERE Id = @id";
            using var command = new SQLiteCommand(query, connection);
            command.Parameters.AddWithValue("@id", id);

            try
            {
                command.ExecuteNonQuery();
                AuditService.Log(AuditService.ActionDelete, "Obligation", id);
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error deleting obligation {ObligationId}", id);
                return false;
            }
        }

        public static bool UpdateStatus(int id, string status)
        {
            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            var query = "UPDATE Obligations SET Status = @status WHERE Id = @id";
            using var command = new SQLiteCommand(query, connection);
            command.Parameters.AddWithValue("@id", id);
            command.Parameters.AddWithValue("@status", status);

            try
            {
                command.ExecuteNonQuery();
                AuditService.Log(AuditService.ActionUpdate, "Obligation", id,
                    $"status={status}");
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error updating status for obligation {ObligationId} -> {Status}", id, status);
                return false;
            }
        }
    }
}

