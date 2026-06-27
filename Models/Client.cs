using System;

namespace Kronos.Models
{
    public class Client
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string AFM { get; set; } = string.Empty;
        public string? Email { get; set; }
        
        // Phone fields
        public string? Phone { get; set; }
        public string? Phone2 { get; set; }
        public string? Cellphone { get; set; }
        
        // Job Address
        public string? JobAddress { get; set; }
        public string? JobCity { get; set; }
        public string? JobPostcode { get; set; }
        
        // Home Address
        public string? HomeAddress { get; set; }
        public string? HomeCity { get; set; }
        public string? HomePostcode { get; set; }
        
        // Legacy Address (for backward compatibility - maps to JobAddress or HomeAddress)
        public string? Address { get; set; }
        
        // Additional fields
        public string? DOY { get; set; }
        public string? Job { get; set; }
        public string? AMKA { get; set; }
        public string? IBAN { get; set; }
        public string? Bank { get; set; }
        
        // Electronic Services Credentials
        public string? TaxisUsername { get; set; }
        public string? TaxisPassword { get; set; }
        public string? IntrastatUsername { get; set; }
        public string? IntrastatPassword { get; set; }
        public string? EstateUsername { get; set; }
        public string? EstatePassword { get; set; }
        public string? OAEEUsername { get; set; }
        public string? OAEEPassword { get; set; }
        public string? OAEDUsername { get; set; }
        public string? OAEDPassword { get; set; }
        public string? GEMHUsername { get; set; }
        public string? GEMHPassword { get; set; }
        public string? CloudUsername { get; set; }
        public string? KEAOUsername { get; set; }
        public string? KEAOPassword { get; set; }
        
        public string? Notes { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
