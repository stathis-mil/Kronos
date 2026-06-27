using System;
using System.Data.SQLite;
using Kronos.Models;

namespace Kronos.Services
{
    public class AuthService
    {
        private static User? _currentUser;

        /// <summary>Ορίστε από DI registration — κοινό singleton <see cref="AppSettings"/>.</summary>
        public static AppSettings? AppSettings { get; set; }

        private static SecuritySettings Sec => AppSettings?.Security ?? new SecuritySettings();

        public static User? CurrentUser => _currentUser;

        public static bool Login(string username, string password) =>
            TryLogin(username, password).Success;

        public static LoginResult TryLogin(string username, string password)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                return new LoginResult(false, LoginFailureReason.InvalidInput);
            }

            username = username.Trim();

            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            const string query = @"
                SELECT Id, Username, PasswordHash, Role, CreatedAt, MustChangePassword, PasswordChangedAt,
                       IFNULL(FailedLoginCount, 0), LockoutUntilUtc
                FROM Users WHERE Username = @username";
            using var command = new SQLiteCommand(query, connection);
            command.Parameters.AddWithValue("@username", username);

            using var reader = command.ExecuteReader();
            if (!reader.Read())
            {
                System.Threading.Thread.Sleep(100 + System.Random.Shared.Next(0, 90));
                AuditService.Log(AuditService.ActionLoginFailed, "User",
                    details: $"username={username};reason=not_found");
                return new LoginResult(false, LoginFailureReason.BadCredentials);
            }

            var lockoutRaw = reader.IsDBNull(8) ? null : reader.GetString(8);
            if (ParseUtc(lockoutRaw) is { } untilLock && DateTime.UtcNow < untilLock)
            {
                AuditService.Log(AuditService.ActionLoginFailed, "User",
                    details: $"username={username};reason=lockout");
                return new LoginResult(false, LoginFailureReason.AccountLocked);
            }

            if (reader.IsDBNull(2))
            {
                AuditService.Log(AuditService.ActionLoginFailed, "User",
                    details: $"username={username};reason=null_hash");
                return new LoginResult(false, LoginFailureReason.BadCredentials);
            }

            var userId = reader.GetInt32(0);
            var storedHash = reader.GetString(2);
            var failedCount = reader.GetInt32(7);

            if (!BCrypt.Net.BCrypt.Verify(password, storedHash))
            {
                RecordFailedAttempt(connection, userId, failedCount);
                AuditService.Log(AuditService.ActionLoginFailed, "User", details: $"username={username}");
                return new LoginResult(false, LoginFailureReason.BadCredentials);
            }

            ClearFailedAttempt(connection, userId);

            _currentUser = new User
            {
                Id = userId,
                Username = reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                PasswordHash = storedHash,
                Role = reader.IsDBNull(3) ? "accountant" : reader.GetString(3),
                CreatedAt = reader.IsDBNull(4) ? DateTime.Now : reader.GetDateTime(4),
                MustChangePassword = !reader.IsDBNull(5) && reader.GetInt32(5) == 1,
                PasswordChangedAt = reader.IsDBNull(6) ? (DateTime?)null : reader.GetDateTime(6)
            };

            AuditService.Log(AuditService.ActionLogin, "User", _currentUser.Id);
            return new LoginResult(true, LoginFailureReason.None);
        }

        private static DateTime? ParseUtc(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            if (DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt))
            {
                if (dt.Kind == DateTimeKind.Unspecified) return DateTime.SpecifyKind(dt, DateTimeKind.Utc);
                return dt.ToUniversalTime();
            }
            return null;
        }

        private static void RecordFailedAttempt(SQLiteConnection connection, int userId, int previousFailed)
        {
            var max = Sec.MaxFailedLoginAttempts;
            if (max <= 0) return; // απενεργοποιημένο lockout

            var next = previousFailed + 1;
            var lockMin = Math.Max(1, Sec.LockoutDurationMinutes);

            if (next >= max)
            {
                var until = DateTime.UtcNow.AddMinutes(lockMin).ToString("o");
                using var u = new SQLiteCommand(
                    @"UPDATE Users SET FailedLoginCount = 0, LockoutUntilUtc = @l WHERE Id = @id", connection);
                u.Parameters.AddWithValue("@l", until);
                u.Parameters.AddWithValue("@id", userId);
                u.ExecuteNonQuery();
                AppLog.Warn("Account id {UserId} locked until {Until} after failed logins", userId, until);
            }
            else
            {
                using var u = new SQLiteCommand(
                    @"UPDATE Users SET FailedLoginCount = @c, LockoutUntilUtc = NULL WHERE Id = @id", connection);
                u.Parameters.AddWithValue("@c", next);
                u.Parameters.AddWithValue("@id", userId);
                u.ExecuteNonQuery();
            }
        }

        private static void ClearFailedAttempt(SQLiteConnection connection, int userId)
        {
            using var u = new SQLiteCommand(
                @"UPDATE Users SET FailedLoginCount = 0, LockoutUntilUtc = NULL WHERE Id = @id", connection);
            u.Parameters.AddWithValue("@id", userId);
            u.ExecuteNonQuery();
        }

        /// <summary>Χωρίς αλλαγή <see cref="CurrentUser"/> — μόνο επαλήθευση κωδικού (κλειδίωμα αδράνειας).</summary>
        public static bool VerifyCurrentUserPassword(string password)
        {
            if (_currentUser == null) return false;
            if (string.IsNullOrEmpty(password)) return false;
            return BCrypt.Net.BCrypt.Verify(password, _currentUser.PasswordHash);
        }

        public static bool Register(string username, string password, string role = "accountant", bool mustChangePassword = false)
        {
            if (!PasswordPolicy.Validate(password, out _))
                return false;

            using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
            connection.Open();

            var checkQuery = "SELECT COUNT(*) FROM Users WHERE Username = @username";
            using (var checkCommand = new SQLiteCommand(checkQuery, connection))
            {
                checkCommand.Parameters.AddWithValue("@username", username);
                var count = Convert.ToInt32(checkCommand.ExecuteScalar());
                if (count > 0)
                {
                    return false; // Username already exists
                }
            }

            var passwordHash = BCrypt.Net.BCrypt.HashPassword(password);
            var insertQuery = @"INSERT INTO Users 
                (Username, PasswordHash, Role, MustChangePassword, PasswordChangedAt, FailedLoginCount, LockoutUntilUtc)
                VALUES (@username, @passwordHash, @role, @mustChange, CURRENT_TIMESTAMP, 0, NULL)";
            using var insertCommand = new SQLiteCommand(insertQuery, connection);
            insertCommand.Parameters.AddWithValue("@username", username);
            insertCommand.Parameters.AddWithValue("@passwordHash", passwordHash);
            insertCommand.Parameters.AddWithValue("@role", role);
            insertCommand.Parameters.AddWithValue("@mustChange", mustChangePassword ? 1 : 0);

            try
            {
                insertCommand.ExecuteNonQuery();
                AuditService.Log(AuditService.ActionCreate, "User",
                    details: $"username={username};role={role}");
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error(ex, "Error registering user {Username}", username);
                return false;
            }
        }

        public static bool ChangePassword(string oldPassword, string newPassword, out string error)
        {
            error = string.Empty;

            if (_currentUser == null)
            {
                error = "Δεν υπάρχει συνδεδεμένος χρήστης.";
                return false;
            }

            if (!BCrypt.Net.BCrypt.Verify(oldPassword, _currentUser.PasswordHash))
            {
                error = "Ο τρέχων κωδικός δεν είναι σωστός.";
                return false;
            }

            if (oldPassword == newPassword)
            {
                error = "Ο νέος κωδικός πρέπει να διαφέρει από τον παλιό.";
                return false;
            }

            if (!PasswordPolicy.Validate(newPassword, out var policyError))
            {
                error = policyError;
                return false;
            }

            try
            {
                var newHash = BCrypt.Net.BCrypt.HashPassword(newPassword);

                using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
                connection.Open();

                using var command = new SQLiteCommand(
                    @"UPDATE Users SET 
                        PasswordHash = @hash, 
                        MustChangePassword = 0, 
                        PasswordChangedAt = CURRENT_TIMESTAMP,
                        FailedLoginCount = 0,
                        LockoutUntilUtc = NULL
                      WHERE Id = @id", connection);
                command.Parameters.AddWithValue("@hash", newHash);
                command.Parameters.AddWithValue("@id", _currentUser.Id);
                command.ExecuteNonQuery();

                _currentUser.PasswordHash = newHash;
                _currentUser.MustChangePassword = false;
                _currentUser.PasswordChangedAt = DateTime.Now;

                AuditService.Log(AuditService.ActionPasswordChange, "User", _currentUser.Id);
                return true;
            }
            catch (Exception ex)
            {
                error = $"Σφάλμα: {ex.Message}";
                AppLog.Error(ex, "Error changing password for user {UserId}", _currentUser?.Id);
                return false;
            }
        }

        public static void Logout()
        {
            if (_currentUser != null)
            {
                AuditService.Log(AuditService.ActionLogout, "User", _currentUser.Id);
            }
            _currentUser = null;
        }

        public static bool IsAdmin()
        {
            return _currentUser?.Role == "admin";
        }
    }
}
