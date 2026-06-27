using System;

namespace Kronos.Models
{
    public class Obligation
    {
        public int Id { get; set; }
        public int ClientId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Category { get; set; } = "Άλλο";
        public DateTime DueDate { get; set; }
        public string Status { get; set; } = "pending";
        public string? Notes { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        
        // Navigation property
        public Client? Client { get; set; }
    }
}

