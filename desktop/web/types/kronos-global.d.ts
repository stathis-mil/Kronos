import type {
  ChangePasswordPayload,
  ChangePasswordResult,
  ClientCreateResult,
  ClientDeletePayload,
  ClientGetPayload,
  ClientGetResult,
  ClientListPayload,
  ClientListResult,
  ClientMutationResult,
  ClientSavePayload,
  ClientUpdatePayload,
  DbStatusResult,
  ObligationCreatePayload,
  ObligationCreateResult,
  ObligationDeletePayload,
  ObligationGetPayload,
  ObligationGetResult,
  ObligationListPayload,
  ObligationListResult,
  ObligationMutationResult,
  ObligationUpdatePayload,
  DocumentListPayload,
  DocumentListResult,
  DocumentGetPayload,
  DocumentGetResult,
  DocumentImportPayload,
  DocumentImportResult,
  DocumentUpdatePayload,
  DocumentMutationResult,
  DocumentDeletePayload,
  DocumentOpenPayload,
  DocumentOpenResult,
  DocumentRevealResult,
  AuditLogListPayload,
  AuditLogListResult,
  ClientExportPayload,
  ClientExportResult,
  ClientImportResult,
  TaxSqlFolderImportResult,
  TaxSqlFolderImportProgress,
  ClientsImportTaxSqlFolderPayload,
  ObligationUpcomingPayload,
  ObligationUpcomingResult,
  ObligationNotifyPayload,
  ObligationNotifyResult,
  FullBackupResult,
  FullBackupPeekResult,
  UsersAdminListResult,
  UsersAdminCreatePayload,
  UsersAdminCreateResult,
  UsersAdminDeletePayload,
  UsersAdminDeleteResult,
  UsersAdminSetPasswordPayload,
  UsersAdminSetPasswordResult,
  UpdatesCheckResult,
  UpdatesDownloadProgressPayload,
  UpdatesAvailableHintPayload,
  UpdatesDownloadResult,
  UpdatesGetStatusResult,
  UpdatesQuitInstallResult,
  SystemPathsResult,
  SystemPingResult,
  TryLoginPayload,
  TryLoginResult,
  AuthLogoutResult,
} from '../../shared/ipc';

export {};

declare global {
  interface Window {
    kronos?: {
      ping(): Promise<SystemPingResult>;
      getVersion(): Promise<string>;
      getPaths(): Promise<SystemPathsResult>;
      getDbStatus(): Promise<DbStatusResult>;
      tryLogin(payload: TryLoginPayload): Promise<TryLoginResult>;
      changePassword(payload: ChangePasswordPayload): Promise<ChangePasswordResult>;
      authLogout(): Promise<AuthLogoutResult>;
      usersAdminList(): Promise<UsersAdminListResult>;
      usersAdminCreate(payload: UsersAdminCreatePayload): Promise<UsersAdminCreateResult>;
      usersAdminDelete(payload: UsersAdminDeletePayload): Promise<UsersAdminDeleteResult>;
      usersAdminSetPassword(payload: UsersAdminSetPasswordPayload): Promise<UsersAdminSetPasswordResult>;
      clientsList(payload: ClientListPayload): Promise<ClientListResult>;
      clientsGet(payload: ClientGetPayload): Promise<ClientGetResult>;
      clientsCreate(payload: ClientSavePayload): Promise<ClientCreateResult>;
      clientsUpdate(payload: ClientUpdatePayload): Promise<ClientMutationResult>;
      clientsDelete(payload: ClientDeletePayload): Promise<ClientMutationResult>;
      obligationsList(payload: ObligationListPayload): Promise<ObligationListResult>;
      obligationsGet(payload: ObligationGetPayload): Promise<ObligationGetResult>;
      obligationsCreate(payload: ObligationCreatePayload): Promise<ObligationCreateResult>;
      obligationsUpdate(payload: ObligationUpdatePayload): Promise<ObligationMutationResult>;
      obligationsDelete(payload: ObligationDeletePayload): Promise<ObligationMutationResult>;
      documentsList(payload: DocumentListPayload): Promise<DocumentListResult>;
      documentsGet(payload: DocumentGetPayload): Promise<DocumentGetResult>;
      documentsImport(payload: DocumentImportPayload): Promise<DocumentImportResult>;
      documentsUpdate(payload: DocumentUpdatePayload): Promise<DocumentMutationResult>;
      documentsDelete(payload: DocumentDeletePayload): Promise<DocumentMutationResult>;
      documentsOpen(payload: DocumentOpenPayload): Promise<DocumentOpenResult>;
      documentsReveal(payload: DocumentOpenPayload): Promise<DocumentRevealResult>;
      auditLogsList(payload: AuditLogListPayload): Promise<AuditLogListResult>;
      clientsExport(payload: ClientExportPayload): Promise<ClientExportResult>;
      clientsExportZip(payload: ClientExportPayload): Promise<ClientExportResult>;
      clientsImport(): Promise<ClientImportResult>;
      clientsImportTaxSqlFolder(
        payload?: ClientsImportTaxSqlFolderPayload
      ): Promise<TaxSqlFolderImportResult>;
      /** Εγγραφή για ενημέρωση UI μετά από εισαγωγή από το μενού εφαρμογής. */
      onClientsImportResult(cb: (r: ClientImportResult) => void): () => void;
      /** Ανανέωση λίστας μετά επιτυχή εισαγωγή Tax από μενubar/tray · χωρίς δεύτερο banner (ήδη πληροφοριακό πλαίσιο στο main). */
      onTaxSqlFolderImportOk(cb: (r: TaxSqlFolderImportResult) => void): () => void;
      /** Πρόοδος εισαγωγής Tax (κύριο thread· ενδιάμεσα updates). */
      onTaxSqlFolderImportProgress(cb: (p: TaxSqlFolderImportProgress) => void): () => void;
      obligationsUpcoming(payload: ObligationUpcomingPayload): Promise<ObligationUpcomingResult>;
      obligationsNotify(payload: ObligationNotifyPayload): Promise<ObligationNotifyResult>;
      backupFullExport(): Promise<FullBackupResult>;
      backupFullImport(): Promise<FullBackupResult>;
      backupFullPeek(): Promise<FullBackupPeekResult>;
      updatesCheck(): Promise<UpdatesCheckResult>;
      updatesGetStatus(): Promise<UpdatesGetStatusResult>;
      updatesDownload(): Promise<UpdatesDownloadResult>;
      updatesQuitInstall(): Promise<UpdatesQuitInstallResult>;
      /** Πρόοδος λήψης ενημέρωσης (main → renderer). */
      onUpdatesDownloadProgress(cb: (p: UpdatesDownloadProgressPayload) => void): () => void;
      /** Μετά login· hint διαθέσιμης νεότερης έκδοσης. */
      onUpdatesAvailableHint(cb: (p: UpdatesAvailableHintPayload) => void): () => void;
    };
  }
}
