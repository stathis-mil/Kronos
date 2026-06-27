namespace Kronos.Services
{
    /// <summary>
    /// Strongly-typed μοντέλο για το περιεχόμενο του <c>appsettings.json</c>.
    /// Τα defaults εδώ είναι τα ίδια με το αρχείο JSON — αν δεν υπάρχει/παραλειφθεί
    /// κάποιο πεδίο, ο Binder παραμένει στο default της property.
    /// </summary>
    public sealed class AppSettings
    {
        public LoggingSettings Logging { get; set; } = new();
        public BackupSettings Backup { get; set; } = new();
        public SecuritySettings Security { get; set; } = new();
        public UiSettings UI { get; set; } = new();
        public EmailSettings Email { get; set; } = new();
        public NotificationSettings Notifications { get; set; } = new();
        public UpdateSettings Update { get; set; } = new();
        public TelemetrySettings Telemetry { get; set; } = new();
        public ProductAnalyticsSettings ProductAnalytics { get; set; } = new();
    }

    public sealed class UpdateSettings
    {
        /// <summary>Βασικό URL για SimpleWebSource (static host, αρχείο RELEASES).</summary>
        public string? FeedUrl { get; set; }

        /// <summary>GitHub repository URL, π.χ. https://github.com/org/repo (GithubSource Velopack).</summary>
        public string? GithubRepoUrl { get; set; }

        public string? GithubAccessToken { get; set; }

        public bool GithubIncludePrerelease { get; set; } = false;

        /// <summary>Αν θα γίνεται έλεγχος update στο startup.</summary>
        public bool CheckOnStartup { get; set; } = true;
    }

    public sealed class EmailSettings
    {
        public string? SmtpHost { get; set; }
        public int SmtpPort { get; set; } = 587;
        public bool UseSsl { get; set; } = true;
        public string? Username { get; set; }
        public string? Password { get; set; }
        public string FromAddress { get; set; } = string.Empty;
        public string FromDisplayName { get; set; } = "Kronos";
    }

    public sealed class NotificationSettings
    {
        /// <summary>Ημέρες πριν τη λήξη για προειδοποίηση.</summary>
        public int DaysBeforeDue { get; set; } = 7;
        /// <summary>Διάστημα εκτέλεσης του scheduler σε ώρες (default: 12h).</summary>
        public int CheckIntervalHours { get; set; } = 12;
        /// <summary>Αν θα αποστέλλονται email ειδοποιήσεις.</summary>
        public bool EmailEnabled { get; set; } = false;
        /// <summary>Προαιρετικός recipient ξεχωριστός από τον χρήστη (π.χ. λογιστήριο).</summary>
        public string? DefaultRecipient { get; set; }
    }

    public sealed class LoggingSettings
    {
        /// <summary>Ελάχιστο επίπεδο: Verbose/Debug/Information/Warning/Error/Fatal.</summary>
        public string MinimumLevel { get; set; } = "Information";
        public int RetainedFileCountLimit { get; set; } = 14;
        public int FileSizeLimitMB { get; set; } = 10;
    }

    public sealed class BackupSettings
    {
        public int MaxFileSizeMB { get; set; } = 100;
        public bool AutoBackupOnStartup { get; set; } = false;

        /// <summary>Αν true, το JSON export δεν περιλαμβάνει χρήστες (χωρίς password hashes).</summary>
        public bool ExcludeUserAccountsFromJson { get; set; } = false;
    }

    public sealed class SecuritySettings
    {
        public string DefaultAdminUsername { get; set; } = "admin";
        public bool ForceAdminPasswordChange { get; set; } = true;

        /// <summary>Μετά από τόσες αποτυχημένες προσπάθειες → lockout (0 = απενεργοποιημένο).</summary>
        public int MaxFailedLoginAttempts { get; set; } = 5;

        /// <summary>Διάρκεια lockout σε λεπτά μετά το όριο αποτυχιών.</summary>
        public int LockoutDurationMinutes { get; set; } = 15;

        /// <summary>Αυτόματο κλείδωμα οθόνης μετά από αδράνεια (0 = off). Βασίζεται σε global Windows input.</summary>
        public int SessionIdleLockMinutes { get; set; } = 0;
    }

    public sealed class UiSettings
    {
        public string Theme { get; set; } = "Dark";
        public string Language { get; set; } = "el";

        /// <summary>Πελάτες ανά σελίδα στη λίστα (pagination).</summary>
        public int ClientsPageSize { get; set; } = 50;
    }
}
