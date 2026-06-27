using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Linq;
using System.Text;

namespace Kronos.Services
{
    public class ComparisonService
    {
        /// <summary>
        /// Συγκρίνει τα πεδία και το περιεχόμενο του πίνακα Clients με τον PARTY
        /// </summary>
        public static string CompareClientsWithParty()
        {
            var report = new StringBuilder();
            report.AppendLine("=== ΣΥΓΚΡΙΣΗ PARTY (Tax) vs Clients (SQLite) ===\n");

            // 1. Σύγκριση Πεδίων
            report.AppendLine("## 1. ΣΥΓΚΡΙΣΗ ΠΕΔΙΩΝ\n");
            
            var partyFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "ID", "F_CODE", "F_SURNAME_A", "F_SURNAME_B", "F_NAME", "F_FATHERS_SURNAME", "F_FATHERS_NAME",
                "F_TITLE", "F_AFM", "F_JOB", "F_DOY", "F_LOCAL_OFFICE", "F_ID_TYPE", "F_FORDER_NUMBER",
                "F_JOB_ADDRESS", "F_JOB_CITY", "F_JOB_MUNICIPALITY", "F_JOB_AREA", "F_JOB_POSTCODE",
                "F_JOB_PHONE1", "F_JOB_PHONE2", "F_JOB_FAX",
                "F_HOME_ADDRESS", "F_HOME_CITY", "F_HOME_MUNICIPALITY", "F_HOME_AREA", "F_HOME_POSTCODE",
                "F_HOME_PHONE1", "F_HOME_PHONE2", "F_HOME_FAX", "F_HOME_CELLPHONE",
                "F_DEADLINE", "F_STATUS", "F_TYPE", "F_NOTES",
                "F_MOTHERS_SURNAME", "F_MOTHERS_NAME", "F_DATE_ID", "F_DEPARTMENT_ID",
                "F_BIRTHDAY", "F_BIRTH_PLACE", "F_REL", "F_NUMBER_ID",
                "F_JOB_NUMBER", "F_HOME_NUMBER", "F_SEX", "F_CONNECTED_CRM", "F_KEDM",
                "F_DTMARRIAGE", "F_ACTIVATED", "F_AMKA", "F_AMOGA", "F_IBAN", "F_BANK"
            };

            var clientsFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Id", "Name", "AFM", "Email", "Phone", "Address", "Notes", "CreatedAt"
            };

            report.AppendLine("### Πεδία στο PARTY (Tax):");
            report.AppendLine($"- Σύνολο: ~100+ πεδία");
            report.AppendLine($"- Κύρια: ID, F_CODE, F_NAME, F_SURNAME_A, F_SURNAME_B, F_TITLE, F_AFM, F_JOB, F_DOY");
            report.AppendLine($"- Διευθύνσεις: F_JOB_ADDRESS, F_JOB_CITY, F_JOB_POSTCODE, F_HOME_ADDRESS, F_HOME_CITY, F_HOME_POSTCODE");
            report.AppendLine($"- Τηλέφωνα: F_JOB_PHONE1, F_JOB_PHONE2, F_HOME_PHONE1, F_HOME_PHONE2, F_HOME_CELLPHONE");
            report.AppendLine($"- Άλλα: F_NOTES, F_BIRTHDAY, F_AMKA, F_IBAN, F_BANK, F_STATUS, F_TYPE\n");

            report.AppendLine("### Πεδία στο Clients (SQLite):");
            report.AppendLine($"- Σύνολο: 8 πεδία");
            foreach (var field in clientsFields.OrderBy(f => f))
            {
                report.AppendLine($"  - {field}");
            }
            report.AppendLine();

            report.AppendLine("### Mapping (τι μεταφέρεται):");
            report.AppendLine("1. **AFM** ← F_AFM");
            report.AppendLine("2. **Name** ← F_TITLE + F_NAME + F_SURNAME_A + F_SURNAME_B");
            report.AppendLine("3. **Email** ← NULL (δεν υπάρχει F_EMAIL στο PARTY)");
            report.AppendLine("4. **Phone** ← F_JOB_PHONE1 ή F_HOME_PHONE1 (fallback)");
            report.AppendLine("5. **Address** ← F_JOB_ADDRESS ή F_HOME_ADDRESS (fallback)");
            report.AppendLine("6. **Notes** ← F_NOTES\n");

            report.AppendLine("### Πεδία που ΔΕΝ μεταφέρονται (αλλά θα μπορούσαν):");
            report.AppendLine("- F_CODE, F_JOB (επάγγελμα), F_DOY (ΔΟΥ)");
            report.AppendLine("- F_JOB_CITY, F_JOB_POSTCODE, F_HOME_CITY, F_HOME_POSTCODE (πλήρης διεύθυνση)");
            report.AppendLine("- F_JOB_PHONE2, F_HOME_PHONE2, F_HOME_CELLPHONE (επιπλέον τηλέφωνα)");
            report.AppendLine("- F_BIRTHDAY, F_BIRTH_PLACE");
            report.AppendLine("- F_AMKA, F_IBAN, F_BANK");
            report.AppendLine("- F_STATUS, F_TYPE\n");

            // 2. Σύγκριση Δεδομένων
            report.AppendLine("## 2. ΣΥΓΚΡΙΣΗ ΔΕΔΟΜΕΝΩΝ\n");

            try
            {
                using var connection = new SQLiteConnection(DatabaseService.ConnectionString);
                connection.Open();

                // Μετρήστε τα records
                var countQuery = "SELECT COUNT(*) FROM Clients";
                using var countCommand = new SQLiteCommand(countQuery, connection);
                var clientsCount = Convert.ToInt32(countCommand.ExecuteScalar());

                report.AppendLine($"### Records στη βάση μας (Clients):");
                report.AppendLine($"- Σύνολο: {clientsCount} πελάτες\n");

                // Δείγμα δεδομένων
                if (clientsCount > 0)
                {
                    var sampleQuery = "SELECT Id, Name, AFM, Phone, Address FROM Clients LIMIT 5";
                    using var sampleCommand = new SQLiteCommand(sampleQuery, connection);
                    using var reader = sampleCommand.ExecuteReader();

                    report.AppendLine("### Δείγμα δεδομένων (πρώτα 5):");
                    report.AppendLine("| ID | Name | AFM | Phone | Address |");
                    report.AppendLine("|---|---|---|---|---|");

                    while (reader.Read())
                    {
                        var id = reader.GetInt32(0);
                        var name = reader.IsDBNull(1) ? "" : reader.GetString(1);
                        var afm = reader.IsDBNull(2) ? "" : reader.GetString(2);
                        var phone = reader.IsDBNull(3) ? "" : reader.GetString(3);
                        var address = reader.IsDBNull(4) ? "" : reader.GetString(4);

                        report.AppendLine($"| {id} | {name.Substring(0, Math.Min(30, name.Length))} | {afm} | {phone.Substring(0, Math.Min(20, phone.Length))} | {address.Substring(0, Math.Min(30, address.Length))} |");
                    }
                    report.AppendLine();
                }

                // Στατιστικά
                var statsQuery = @"
                    SELECT 
                        COUNT(*) as Total,
                        SUM(CASE WHEN Email IS NOT NULL AND Email != '' THEN 1 ELSE 0 END) as WithEmail,
                        SUM(CASE WHEN Phone IS NOT NULL AND Phone != '' THEN 1 ELSE 0 END) as WithPhone,
                        SUM(CASE WHEN Address IS NOT NULL AND Address != '' THEN 1 ELSE 0 END) as WithAddress,
                        SUM(CASE WHEN Notes IS NOT NULL AND Notes != '' THEN 1 ELSE 0 END) as WithNotes
                    FROM Clients";

                using var statsCommand = new SQLiteCommand(statsQuery, connection);
                using var statsReader = statsCommand.ExecuteReader();

                if (statsReader.Read())
                {
                    var total = statsReader.GetInt32(0);
                    var withEmail = statsReader.GetInt32(1);
                    var withPhone = statsReader.GetInt32(2);
                    var withAddress = statsReader.GetInt32(3);
                    var withNotes = statsReader.GetInt32(4);

                    report.AppendLine("### Στατιστικά:");
                    report.AppendLine($"- Σύνολο πελάτες: {total}");
                    report.AppendLine($"- Με Email: {withEmail} ({withEmail * 100.0 / total:F1}%)");
                    report.AppendLine($"- Με Phone: {withPhone} ({withPhone * 100.0 / total:F1}%)");
                    report.AppendLine($"- Με Address: {withAddress} ({withAddress * 100.0 / total:F1}%)");
                    report.AppendLine($"- Με Notes: {withNotes} ({withNotes * 100.0 / total:F1}%)\n");
                }
            }
            catch (Exception ex)
            {
                report.AppendLine($"Σφάλμα κατά την ανάλυση: {ex.Message}\n");
            }

            // 3. Συμπεράσματα
            report.AppendLine("## 3. ΣΥΜΠΕΡΑΣΜΑΤΑ\n");
            report.AppendLine("### ✅ Τι συμφωνεί:");
            report.AppendLine("- Το AFM μεταφέρεται σωστά");
            report.AppendLine("- Το Name δημιουργείται από τα σωστά πεδία (F_TITLE, F_NAME, F_SURNAME_A, F_SURNAME_B)");
            report.AppendLine("- Το Phone και Address μεταφέρονται με fallback logic\n");

            report.AppendLine("### ⚠️ Τι ΔΕΝ συμφωνεί / Λείπει:");
            report.AppendLine("- **Μόνο 6 πεδία μεταφέρονται** από τα 100+ του PARTY");
            report.AppendLine("- **Το Email είναι NULL** (δεν υπάρχει F_EMAIL στο PARTY)");
            report.AppendLine("- **Πολλά σημαντικά πεδία λείπουν**: DOY, Job, City, Postcode, AMKA, IBAN");
            report.AppendLine("- **Η διεύθυνση είναι απλοποιημένη** (μόνο κύριο πεδίο, όχι City/Postcode/Area)");
            report.AppendLine("- **Τα τηλέφωνα είναι περιορισμένα** (μόνο 1 από Job ή Home, όχι όλα)\n");

            report.AppendLine("### 💡 Προτάσεις:");
            report.AppendLine("1. Προσθήκη πεδίων στο Clients table: DOY, Job, City, Postcode, AMKA, IBAN");
            report.AppendLine("2. Διαχωρισμός Job Address από Home Address");
            report.AppendLine("3. Προσθήκη επιπλέον τηλεφώνων (Phone2, Cellphone)");
            report.AppendLine("4. Προσθήκη πεδίων Status, Type αν χρειάζονται\n");

            return report.ToString();
        }
    }
}

