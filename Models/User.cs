using System;

namespace Kronos.Models
{
    public class User
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string Role { get; set; } = "accountant";
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        /// <summary>
        /// true όταν ο χρήστης πρέπει να αλλάξει τον κωδικό του στο επόμενο login
        /// (π.χ. default admin/admin123, reset από administrator).
        /// </summary>
        public bool MustChangePassword { get; set; }

        /// <summary>Ημερομηνία τελευταίας αλλαγής κωδικού.</summary>
        public DateTime? PasswordChangedAt { get; set; }
    }
}

