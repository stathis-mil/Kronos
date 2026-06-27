/**
 * Κοινή σύμβαση IPC main ↔ renderer (types + channel names).
 * Η React UI καλεί ΜΟΝΟ μέσω preload / contextBridge — όχι κατευθείαν DB.
 */

/** Ασφαλή channel names (namespace αποφεύγει collisions) */
export const IpcChannels = {
  SystemPing: 'kronos:system:ping',
  SystemGetVersion: 'kronos:system:version',
  SystemGetPaths: 'kronos:system:paths',
  DbGetStatus: 'kronos:db:status',
  AuthTryLogin: 'kronos:auth:tryLogin',
  AuthChangePassword: 'kronos:auth:changePassword',
  AuthLogout: 'kronos:auth:logout',
  UsersAdminList: 'kronos:users:list',
  UsersAdminCreate: 'kronos:users:create',
  UsersAdminDelete: 'kronos:users:delete',
  UsersAdminSetPassword: 'kronos:users:setPassword',
  ClientsList: 'kronos:clients:list',
  ClientsGet: 'kronos:clients:get',
  ClientsCreate: 'kronos:clients:create',
  ClientsUpdate: 'kronos:clients:update',
  ClientsDelete: 'kronos:clients:delete',
  ClientsExport: 'kronos:clients:export',
  ClientsExportZip: 'kronos:clients:exportZip',
  ClientsImport: 'kronos:clients:import',
  /** Φάκελος εξαγωγής SQL από Tax (.Table.sql)· πλήρης αντικατάσταση Clients/Obligations/Documents. */
  ClientsImportTaxSqlFolder: 'kronos:clients:importTaxSqlFolder',
  ObligationsList: 'kronos:obligations:list',
  ObligationsGet: 'kronos:obligations:get',
  ObligationsCreate: 'kronos:obligations:create',
  ObligationsUpdate: 'kronos:obligations:update',
  ObligationsDelete: 'kronos:obligations:delete',
  ObligationsUpcoming: 'kronos:obligations:upcoming',
  ObligationsNotify: 'kronos:obligations:notify',
  DocumentsList: 'kronos:documents:list',
  DocumentsGet: 'kronos:documents:get',
  DocumentsImport: 'kronos:documents:import',
  DocumentsUpdate: 'kronos:documents:update',
  DocumentsDelete: 'kronos:documents:delete',
  DocumentsOpen: 'kronos:documents:open',
  DocumentsReveal: 'kronos:documents:reveal',
  AuditLogsList: 'kronos:audit:list',
  BackupFullExport: 'kronos:backup:fullExport',
  BackupFullImport: 'kronos:backup:fullImport',
  BackupFullPeek: 'kronos:backup:fullPeek',
  /** Έλεγχος διαθεσιμότητας έκδοσης (electron-updater). */
  UpdatesCheck: 'kronos:updates:check',
  /** Λήψη διαθέσιμου installer (με `autoDownload: false`). */
  UpdatesDownload: 'kronos:updates:download',
  /** Επανεκκίνηση + εγκατάσταση μετά από επιτυχή λήψη (NSIS). */
  UpdatesQuitInstall: 'kronos:updates:quitInstall',
  /** Κατάσταση updater (χωρίς δίκτυο). */
  UpdatesGetStatus: 'kronos:updates:status',
} as const;

/** Main → Renderer (μία κατεύθυνση)· το preload υλοποιεί `ipcRenderer.on`. */
export const RendererIpcChannels = {
  /** Μετά εισαγωγή από το μενού εφαρμογής ώστε η UI να ανανεωθεί. */
  ClientsImportResult: 'kronos:renderer:clientsImportResult',
  /** Μετά εισαγωγή Tax SQL από το μενού· ανανέωση λίστας πελατών στη React. */
  TaxSqlFolderImportResult: 'kronos:renderer:taxSqlFolderImportResult',
  /** Κατά την εκτέλεση `mergeTaxExportSqlFolder` (παράλληλα με το invoke). */
  TaxSqlFolderImportProgress: 'kronos:renderer:taxSqlFolderImportProgress',
  /** Πρόοδος λήψης ενημέρωσης (κύριο thread → renderer). */
  UpdatesDownloadProgress: 'kronos:renderer:updatesDownloadProgress',
  /** Μετά login· διαθέσιμη νεότερη έκδοση (χωρίς αυτόματη λήψη). */
  UpdatesAvailableHint: 'kronos:renderer:updatesAvailableHint',
} as const;

export type IpcChannelValue = (typeof IpcChannels)[keyof typeof IpcChannels];

export interface SystemPingResult {
  ok: boolean;
  electron: string;
  node: string;
  platform: NodeJS.Platform;
}

export interface DbStatusResult {
  ok: boolean;
  path: string;
  wal: string;
  fk: number;
  migrationCount: number;
  error?: string;
}

export interface TryLoginPayload {
  username: string;
  password: string;
}

export interface TryLoginResult {
  success: boolean;
  reason: 'ok' | 'invalid' | 'locked' | 'bad_credentials' | 'must_change';
}

export interface ChangePasswordPayload {
  username: string;
  currentPassword: string;
  newPassword: string;
}

export interface ChangePasswordResult {
  ok: boolean;
  reason?:
    | 'invalid'
    | 'bad_credentials'
    | 'weak_password'
    | 'same_as_old'
    | 'user_not_found'
    | 'session_required'
    | 'username_mismatch'
    | 'invalid_payload';
}

export interface AuthLogoutResult {
  ok: true;
}

/** --------- Διαχείριση λογαριασμών / ρόλων (για διαχειριστές) --------- */

export interface UsersAdminRow {
  Id: number;
  Username: string;
  Role: string;
  CreatedAt: string;
  MustChangePassword: number;
}

export interface UsersAdminListResult {
  ok: boolean;
  rows?: UsersAdminRow[];
  total?: number;
  error?: 'session_required' | 'forbidden';
}

export interface UsersAdminCreatePayload {
  username: string;
  password: string;
  role?: 'admin' | 'accountant';
}

export type UsersAdminCreateError =
  | 'session_required'
  | 'forbidden'
  | 'invalid'
  | 'duplicate_username'
  | 'weak_password';

export interface UsersAdminCreateResult {
  ok: boolean;
  id?: number;
  error?: UsersAdminCreateError;
}

export interface UsersAdminDeletePayload {
  id: number;
}

export type UsersAdminDeleteError =
  | 'session_required'
  | 'forbidden'
  | 'invalid'
  | 'not_found'
  | 'cannot_delete_self'
  | 'cannot_delete_last_user'
  | 'cannot_delete_last_admin';

export interface UsersAdminDeleteResult {
  ok: boolean;
  error?: UsersAdminDeleteError;
}

export interface UsersAdminSetPasswordPayload {
  userId: number;
  newPassword: string;
  /** Αν true, ο χρήστης θα πρέπει να αλλάξει τον κωδικό στο επόμενο login (όπως νέοι λογαριασμοί). */
  mustChangePassword?: boolean;
}

export type UsersAdminSetPasswordError =
  | 'session_required'
  | 'forbidden'
  | 'invalid'
  | 'not_found'
  | 'weak_password';

export interface UsersAdminSetPasswordResult {
  ok: boolean;
  error?: UsersAdminSetPasswordError;
}

export interface SystemPathsResult {
  userData: string;
  dbFile: string;
  /** Κύριο αρχείο `electron-log` (για support / diagnostics). */
  logFile?: string;
}

/** ---------- Πελάτες (Clients) ---------- */

export interface ClientListPayload {
  search?: string;
  limit?: number;
  offset?: number;
}

export interface ClientListItem {
  Id: number;
  Name: string;
  AFM: string;
  Email: string | null;
  Phone: string | null;
}

export interface ClientListResult {
  ok: boolean;
  rows: ClientListItem[];
  total: number;
  error?: string;
}

export interface ClientEntity {
  Id: number;
  Name: string;
  AFM: string;
  Email: string | null;
  Phone: string | null;
  Phone2: string | null;
  Cellphone: string | null;
  JobAddress: string | null;
  JobCity: string | null;
  JobPostcode: string | null;
  HomeAddress: string | null;
  HomeCity: string | null;
  HomePostcode: string | null;
  Address: string | null;
  DOY: string | null;
  Job: string | null;
  AMKA: string | null;
  IBAN: string | null;
  Bank: string | null;
  Notes: string | null;
  TaxisUsername: string | null;
  TaxisPassword: string | null;
  IntrastatUsername: string | null;
  IntrastatPassword: string | null;
  EstateUsername: string | null;
  EstatePassword: string | null;
  OAEEUsername: string | null;
  OAEEPassword: string | null;
  OAEDUsername: string | null;
  OAEDPassword: string | null;
  GEMHUsername: string | null;
  GEMHPassword: string | null;
  CloudUsername: string | null;
  KEAOUsername: string | null;
  KEAOPassword: string | null;
  CreatedAt: string;
}

export interface ClientGetPayload {
  id: number;
}

export interface ClientGetResult {
  ok: boolean;
  client?: ClientEntity;
  error?: string;
}

export interface ClientSavePayload {
  Name: string;
  AFM: string;
  Email?: string;
  Phone?: string;
  Phone2?: string;
  Cellphone?: string;
  JobAddress?: string;
  JobCity?: string;
  JobPostcode?: string;
  HomeAddress?: string;
  HomeCity?: string;
  HomePostcode?: string;
  Address?: string;
  DOY?: string;
  Job?: string;
  AMKA?: string;
  IBAN?: string;
  Bank?: string;
  Notes?: string;
  TaxisUsername?: string;
  TaxisPassword?: string;
  IntrastatUsername?: string;
  IntrastatPassword?: string;
  EstateUsername?: string;
  EstatePassword?: string;
  OAEEUsername?: string;
  OAEEPassword?: string;
  OAEDUsername?: string;
  OAEDPassword?: string;
  GEMHUsername?: string;
  GEMHPassword?: string;
  CloudUsername?: string;
  KEAOUsername?: string;
  KEAOPassword?: string;
}

export interface ClientCreateResult {
  ok: boolean;
  id?: number;
  error?: 'invalid' | 'duplicate_afm' | 'session_required';
}

export type ClientMutationError = 'invalid' | 'duplicate_afm' | 'not_found' | 'session_required';

export interface ClientMutationResult {
  ok: boolean;
  error?: ClientMutationError;
}

export interface ClientUpdatePayload extends ClientSavePayload {
  id: number;
}

export interface ClientDeletePayload {
  id: number;
}

/** ---------- Υποχρεώσεις (Obligations) ---------- */

export interface ObligationListItem {
  Id: number;
  Title: string;
  Category: string;
  DueDate: string;
  Status: string;
}

export interface ObligationListPayload {
  clientId: number;
  search?: string;
  limit?: number;
  offset?: number;
}

export interface ObligationListResult {
  ok: boolean;
  rows: ObligationListItem[];
  total: number;
  error?: string;
}

export interface ObligationEntity {
  Id: number;
  ClientId: number;
  Title: string;
  Category: string;
  DueDate: string;
  Status: string;
  Notes: string | null;
  CreatedAt: string;
}

export interface ObligationGetPayload {
  id: number;
}

export interface ObligationGetResult {
  ok: boolean;
  obligation?: ObligationEntity;
  error?: string;
}

export interface ObligationSavePayload {
  Title: string;
  Category: string;
  DueDate: string;
  Status: string;
  Notes?: string;
}

export interface ObligationCreatePayload extends ObligationSavePayload {
  clientId: number;
}

export interface ObligationUpdatePayload extends ObligationSavePayload {
  id: number;
}

export interface ObligationDeletePayload {
  id: number;
}

export interface ObligationCreateResult {
  ok: boolean;
  id?: number;
  error?: 'invalid' | 'client_not_found' | 'session_required';
}

export type ObligationMutationError = 'invalid' | 'not_found' | 'session_required';

export interface ObligationMutationResult {
  ok: boolean;
  error?: ObligationMutationError;
}

/** ---------- Έγγραφα (Documents) ---------- */

export interface DocumentListPayload {
  clientId: number;
  search?: string;
  limit?: number;
  offset?: number;
}

export interface DocumentListRow {
  Id: number;
  FileName: string;
  UploadDate: string;
  Description: string | null;
}

export interface DocumentListResult {
  ok: boolean;
  rows: DocumentListRow[];
  total: number;
  error?: string;
}

export interface DocumentEntity {
  Id: number;
  ClientId: number;
  FileName: string;
  FilePath: string;
  UploadDate: string;
  Description: string | null;
}

export interface DocumentGetPayload {
  id: number;
}

export interface DocumentGetResult {
  ok: boolean;
  document?: DocumentEntity;
  error?: string;
}

export interface DocumentImportPayload {
  clientId: number;
  description?: string;
}

export type DocumentImportError =
  | 'cancelled'
  | 'invalid'
  | 'client_not_found'
  | 'not_a_file'
  | 'read_failed'
  | 'copy_failed'
  | 'session_required';

export interface DocumentImportResult {
  ok: boolean;
  id?: number;
  error?: DocumentImportError;
}

export interface DocumentUpdatePayload {
  id: number;
  fileName: string;
  description?: string | null;
}

export interface DocumentDeletePayload {
  id: number;
}

export type DocumentMutationError = 'invalid' | 'not_found' | 'unlink_failed' | 'session_required';

export interface DocumentMutationResult {
  ok: boolean;
  error?: DocumentMutationError;
}

export interface DocumentOpenPayload {
  id: number;
}

export type DocumentOpenError =
  | 'invalid'
  | 'not_found'
  | 'path_not_managed'
  | 'file_missing'
  | 'open_failed'
  | 'session_required';

export interface DocumentOpenResult {
  ok: boolean;
  error?: DocumentOpenError;
}

/** Ίδια φόρτιση/απόκριση με άνοιγμα · εμφανίζει το αρχείο στον εξερευνητή. */
export type DocumentRevealPayload = DocumentOpenPayload;
export type DocumentRevealResult = DocumentOpenResult;

/** ---------- Audit log (μόνο ανάγνωση στην UI· εγγραφή από το main) ---------- */

export interface AuditLogRow {
  Id: number;
  Timestamp: string;
  Username: string;
  Action: string;
  EntityType: string;
  EntityId: number | null;
  Details: string | null;
}

export interface AuditLogListPayload {
  search?: string;
  limit?: number;
  offset?: number;
}

export interface AuditLogListResult {
  ok: boolean;
  rows: AuditLogRow[];
  total: number;
  error?: string;
}

/** ---------- Εξαγωγή πελάτη ---------- */

export interface ClientExportPayload {
  clientId: number;
}

export type ClientExportError =
  | 'cancelled'
  | 'invalid'
  | 'client_not_found'
  | 'write_failed'
  | 'zip_failed'
  | 'session_required';

export interface ClientExportResult {
  ok: boolean;
  savedPath?: string;
  error?: ClientExportError;
}

export type ClientImportError =
  | 'cancelled'
  | 'read_failed'
  | 'parse_failed'
  | 'invalid_snapshot'
  | 'duplicate_afm'
  | 'invalid_obligation_tx'
  | 'unsupported_file'
  | 'session_required';

export interface ClientImportResult {
  ok: boolean;
  /** Νέο Id πελάτη αν ok */
  clientId?: number;
  obligationsImported?: number;
  documentsImported?: number;
  documentsSkipped?: number;
  error?: ClientImportError;
}

/** Φάσεις επεξεργασίας εισαγωγής Tax (για πρόοδο UI / καταγραφή). */
export type TaxSqlFolderImportProgressPhase =
  | 'reading_party'
  | 'reading_related'
  | 'reading_documents'
  | 'reading_calendar'
  | 'opening_db'
  | 'wiping_legacy'
  | 'insert_clients'
  | 'insert_documents'
  | 'insert_calendar'
  | 'finalize'
  | 'done';

export interface TaxSqlFolderImportProgress {
  phase: TaxSqlFolderImportProgressPhase;
  current: number;
  total: number;
  dryRun?: boolean;
}

/** Αντικείμενο αιτήματος για `clientsImportTaxSqlFolder` από το preload. */
export interface ClientsImportTaxSqlFolderPayload {
  /** Μόνο ανάγνωση και στατιστικά· δεν ρωτάται επιβεβαίωση wipe ούτε εγγράφεται στη βάση. */
  previewOnly?: boolean;
}

/** Απόρροια `mergeTaxExportSqlFolder` (εισαγωγή από φάκελο `dbo.*.Table.sql` του Tax). */
export interface TaxSqlFolderImportResult {
  ok: boolean;
  dryRun: boolean;
  parties: number;
  documentsInserted: number;
  documentBlobFilesWritten: number;
  obligationsDocuments: number;
  obligationsCalendar: number;
  parseWarnings: number;
  wiped: boolean;
  error?: string;
}

/** ---------- Πλήρες backup (βάση + έγγραφα, ZIP) ---------- */

export type FullBackupError =
  | 'cancelled'
  | 'read_failed'
  | 'zip_failed'
  | 'db_backup_failed'
  | 'missing_db'
  | 'not_sqlite'
  | 'restore_failed'
  | 'session_required';

export interface FullBackupResult {
  ok: boolean;
  savedPath?: string;
  error?: FullBackupError;
}

export type FullBackupPeekError = 'cancelled' | 'read_failed' | 'session_required';

export interface FullBackupPeekRowCounts {
  users?: number;
  clients?: number;
  obligations?: number;
  documents?: number;
}

/** Γρήγορη ανάγνωση ZIP (κυρίως metadata + κεφαλίδες)· χωρίς restore. */
export interface FullBackupPeekSummary {
  pickedPath: string;
  dbPresent: boolean;
  dbCandidateName?: string;
  dbApproxUncompressedBytes?: number;
  sqliteHeaderLooksValid?: boolean;
  metadataPresent: boolean;
  format?: string;
  backupMetadataVersion?: number;
  exportedAt?: string;
  appVersion?: string;
  hostHostname?: string;
  migrationsRecorded?: number;
  rowCounts?: FullBackupPeekRowCounts;
  documentZipEntriesCount: number;
  documentsApproxUncompressedBytes: number;
}

export interface FullBackupPeekResult {
  ok: boolean;
  error?: FullBackupPeekError;
  summary?: FullBackupPeekSummary;
}

/** ---------- Ενημερώσεις εφαρμογής (electron-updater · μόνο packaged) ---------- */

export type UpdatesCheckResult =
  | {
      ok: true;
      variant: 'up_to_date';
      currentVersion: string;
      /** Έκδοση που επέστρεψε το feed (ίδια ή νεότερη κατά επικοινωνία). */
      remoteVersion: string | null;
    }
  | {
      ok: true;
      variant: 'available';
      currentVersion: string;
      latestVersion: string;
      releaseNotesSnippet?: string;
    }
  | { ok: false; reason: 'unsupported' | 'inactive' | 'check_failed'; message?: string };

export type UpdatesDownloadResult =
  | { ok: true }
  | {
      ok: false;
      reason: 'unsupported' | 'inactive' | 'no_update_info' | 'download_failed';
      message?: string;
    };

export type UpdatesQuitInstallResult =
  | { ok: true }
  | { ok: false; reason: 'unsupported' | 'failed'; message?: string };

/** Κατάσταση updater χωρίς δικτυακό έλεγχο. */
export interface UpdatesGetStatusResult {
  /** false σε dev / μη packaged. */
  supported: boolean;
  /** true όταν το electron-updater είναι ενεργό (feed ρυθμισμένο). */
  active: boolean;
  currentVersion: string;
}

/** Απλούστευση `ProgressInfo` για το CSP-restricted renderer. */
export interface UpdatesDownloadProgressPayload {
  percent?: number | null;
  transferred?: number;
  total?: number;
}

/** Main → renderer μετά από background έλεγχο μετά login. */
export interface UpdatesAvailableHintPayload {
  currentVersion: string;
  latestVersion: string;
  releaseNotesSnippet?: string;
}

/** ---------- Προσεχείς υποχρεώσεις ---------- */

export interface ObligationUpcomingPayload {
  /** null ή undefined = όλοι οι πελάτες */
  clientId?: number | null;
  /** 1–365, προεπιλογή 14 */
  withinDays?: number;
}

export interface ObligationUpcomingRow {
  ObligationId: number;
  ClientId: number;
  ClientName: string;
  ClientAFM: string;
  Title: string;
  Category: string;
  DueDate: string;
  Status: string;
}

export interface ObligationUpcomingResult {
  ok: boolean;
  rows: ObligationUpcomingRow[];
  error?: string;
}

export interface ObligationNotifyPayload {
  /** Αν true, αγνοείται το ενδιάμεσο cooldown (χειροκίνητα). */
  force?: boolean;
  /** Όπως στο upcoming (1–90). */
  withinDays?: number;
  /** null = όλοι οι πελάτες. Αν omit, ερμηνεύεται ως όλοι (περιοδικά / μετά το login). */
  clientId?: number | null;
}

export interface ObligationNotifyResult {
  ok: boolean;
  count: number;
  shown: boolean;
  reason?: string;
}
