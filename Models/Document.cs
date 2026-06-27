using System;

namespace Kronos.Models
{
    public class Document
    {
        public int Id { get; set; }
        public int ClientId { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public DateTime UploadDate { get; set; } = DateTime.Now;
        public string? Description { get; set; }
        
        // Navigation property
        public Client? Client { get; set; }
    }
}

