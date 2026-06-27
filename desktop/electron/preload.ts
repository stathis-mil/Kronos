import { contextBridge, ipcRenderer } from 'electron';
import {
  IpcChannels,
  RendererIpcChannels,
  type SystemPingResult,
  type DbStatusResult,
  type SystemPathsResult,
  type TryLoginPayload,
  type TryLoginResult,
  type ChangePasswordPayload,
  type ChangePasswordResult,
  type AuthLogoutResult,
  type ClientListPayload,
  type ClientListResult,
  type ClientGetPayload,
  type ClientGetResult,
  type ClientSavePayload,
  type ClientCreateResult,
  type ClientUpdatePayload,
  type ClientMutationResult,
  type ClientDeletePayload,
  type ObligationListPayload,
  type ObligationListResult,
  type ObligationGetPayload,
  type ObligationGetResult,
  type ObligationCreatePayload,
  type ObligationCreateResult,
  type ObligationUpdatePayload,
  type ObligationMutationResult,
  type ObligationDeletePayload,
  type DocumentListPayload,
  type DocumentListResult,
  type DocumentGetPayload,
  type DocumentGetResult,
  type DocumentImportPayload,
  type DocumentImportResult,
  type DocumentUpdatePayload,
  type DocumentMutationResult,
  type DocumentDeletePayload,
  type DocumentOpenPayload,
  type DocumentOpenResult,
  type DocumentRevealResult,
  type AuditLogListPayload,
  type AuditLogListResult,
  type ClientExportPayload,
  type ClientExportResult,
  type ClientImportResult,
  type TaxSqlFolderImportResult,
  type TaxSqlFolderImportProgress,
  type ClientsImportTaxSqlFolderPayload,
  type ObligationUpcomingPayload,
  type ObligationUpcomingResult,
  type ObligationNotifyPayload,
  type ObligationNotifyResult,
  type FullBackupResult,
  type FullBackupPeekResult,
  type UsersAdminListResult,
  type UsersAdminCreatePayload,
  type UsersAdminCreateResult,
  type UsersAdminDeletePayload,
  type UsersAdminDeleteResult,
  type UsersAdminSetPasswordPayload,
  type UsersAdminSetPasswordResult,
  type UpdatesCheckResult,
  type UpdatesAvailableHintPayload,
  type UpdatesDownloadProgressPayload,
  type UpdatesDownloadResult,
  type UpdatesGetStatusResult,
  type UpdatesQuitInstallResult,
} from '../shared/ipc';

const api = {
  ping(): Promise<SystemPingResult> {
    return ipcRenderer.invoke(IpcChannels.SystemPing);
  },
  getVersion(): Promise<string> {
    return ipcRenderer.invoke(IpcChannels.SystemGetVersion);
  },
  getPaths(): Promise<SystemPathsResult> {
    return ipcRenderer.invoke(IpcChannels.SystemGetPaths);
  },
  getDbStatus(): Promise<DbStatusResult> {
    return ipcRenderer.invoke(IpcChannels.DbGetStatus);
  },
  tryLogin(payload: TryLoginPayload): Promise<TryLoginResult> {
    return ipcRenderer.invoke(IpcChannels.AuthTryLogin, payload);
  },
  changePassword(payload: ChangePasswordPayload): Promise<ChangePasswordResult> {
    return ipcRenderer.invoke(IpcChannels.AuthChangePassword, payload);
  },
  authLogout(): Promise<AuthLogoutResult> {
    return ipcRenderer.invoke(IpcChannels.AuthLogout);
  },

  usersAdminList(): Promise<UsersAdminListResult> {
    return ipcRenderer.invoke(IpcChannels.UsersAdminList);
  },
  usersAdminCreate(payload: UsersAdminCreatePayload): Promise<UsersAdminCreateResult> {
    return ipcRenderer.invoke(IpcChannels.UsersAdminCreate, payload);
  },
  usersAdminDelete(payload: UsersAdminDeletePayload): Promise<UsersAdminDeleteResult> {
    return ipcRenderer.invoke(IpcChannels.UsersAdminDelete, payload);
  },
  usersAdminSetPassword(payload: UsersAdminSetPasswordPayload): Promise<UsersAdminSetPasswordResult> {
    return ipcRenderer.invoke(IpcChannels.UsersAdminSetPassword, payload);
  },
  clientsList(payload: ClientListPayload): Promise<ClientListResult> {
    return ipcRenderer.invoke(IpcChannels.ClientsList, payload);
  },
  clientsGet(payload: ClientGetPayload): Promise<ClientGetResult> {
    return ipcRenderer.invoke(IpcChannels.ClientsGet, payload);
  },
  clientsCreate(payload: ClientSavePayload): Promise<ClientCreateResult> {
    return ipcRenderer.invoke(IpcChannels.ClientsCreate, payload);
  },
  clientsUpdate(payload: ClientUpdatePayload): Promise<ClientMutationResult> {
    return ipcRenderer.invoke(IpcChannels.ClientsUpdate, payload);
  },
  clientsDelete(payload: ClientDeletePayload): Promise<ClientMutationResult> {
    return ipcRenderer.invoke(IpcChannels.ClientsDelete, payload);
  },
  obligationsList(payload: ObligationListPayload): Promise<ObligationListResult> {
    return ipcRenderer.invoke(IpcChannels.ObligationsList, payload);
  },
  obligationsGet(payload: ObligationGetPayload): Promise<ObligationGetResult> {
    return ipcRenderer.invoke(IpcChannels.ObligationsGet, payload);
  },
  obligationsCreate(payload: ObligationCreatePayload): Promise<ObligationCreateResult> {
    return ipcRenderer.invoke(IpcChannels.ObligationsCreate, payload);
  },
  obligationsUpdate(payload: ObligationUpdatePayload): Promise<ObligationMutationResult> {
    return ipcRenderer.invoke(IpcChannels.ObligationsUpdate, payload);
  },
  obligationsDelete(payload: ObligationDeletePayload): Promise<ObligationMutationResult> {
    return ipcRenderer.invoke(IpcChannels.ObligationsDelete, payload);
  },
  documentsList(payload: DocumentListPayload): Promise<DocumentListResult> {
    return ipcRenderer.invoke(IpcChannels.DocumentsList, payload);
  },
  documentsGet(payload: DocumentGetPayload): Promise<DocumentGetResult> {
    return ipcRenderer.invoke(IpcChannels.DocumentsGet, payload);
  },
  documentsImport(payload: DocumentImportPayload): Promise<DocumentImportResult> {
    return ipcRenderer.invoke(IpcChannels.DocumentsImport, payload);
  },
  documentsUpdate(payload: DocumentUpdatePayload): Promise<DocumentMutationResult> {
    return ipcRenderer.invoke(IpcChannels.DocumentsUpdate, payload);
  },
  documentsDelete(payload: DocumentDeletePayload): Promise<DocumentMutationResult> {
    return ipcRenderer.invoke(IpcChannels.DocumentsDelete, payload);
  },
  documentsOpen(payload: DocumentOpenPayload): Promise<DocumentOpenResult> {
    return ipcRenderer.invoke(IpcChannels.DocumentsOpen, payload);
  },
  documentsReveal(payload: DocumentOpenPayload): Promise<DocumentRevealResult> {
    return ipcRenderer.invoke(IpcChannels.DocumentsReveal, payload);
  },
  auditLogsList(payload: AuditLogListPayload): Promise<AuditLogListResult> {
    return ipcRenderer.invoke(IpcChannels.AuditLogsList, payload);
  },
  clientsExport(payload: ClientExportPayload): Promise<ClientExportResult> {
    return ipcRenderer.invoke(IpcChannels.ClientsExport, payload);
  },
  clientsExportZip(payload: ClientExportPayload): Promise<ClientExportResult> {
    return ipcRenderer.invoke(IpcChannels.ClientsExportZip, payload);
  },
  clientsImport(): Promise<ClientImportResult> {
    return ipcRenderer.invoke(IpcChannels.ClientsImport);
  },
  clientsImportTaxSqlFolder(payload?: ClientsImportTaxSqlFolderPayload): Promise<TaxSqlFolderImportResult> {
    return ipcRenderer.invoke(IpcChannels.ClientsImportTaxSqlFolder, payload ?? {});
  },

  /** Ακρόαση αποτελέσματος εισαγωγής από το μενού εφαρμογής (main → renderer). */
  onClientsImportResult(cb: (r: ClientImportResult) => void): () => void {
    const ch = (_e: unknown, payload: ClientImportResult) => cb(payload);
    ipcRenderer.on(RendererIpcChannels.ClientsImportResult, ch);
    return () => ipcRenderer.removeListener(RendererIpcChannels.ClientsImportResult, ch);
  },

  /** Μετά επιτυχή εισαγωγή Tax SQL από το μενubar/tray η UI ανανεώνεται. */
  onTaxSqlFolderImportOk(cb: (r: TaxSqlFolderImportResult) => void): () => void {
    const ch = (_e: unknown, payload: TaxSqlFolderImportResult) => cb(payload);
    ipcRenderer.on(RendererIpcChannels.TaxSqlFolderImportResult, ch);
    return () => ipcRenderer.removeListener(RendererIpcChannels.TaxSqlFolderImportResult, ch);
  },

  onTaxSqlFolderImportProgress(cb: (p: TaxSqlFolderImportProgress) => void): () => void {
    const ch = (_e: unknown, payload: TaxSqlFolderImportProgress) => cb(payload);
    ipcRenderer.on(RendererIpcChannels.TaxSqlFolderImportProgress, ch);
    return () => ipcRenderer.removeListener(RendererIpcChannels.TaxSqlFolderImportProgress, ch);
  },
  obligationsUpcoming(payload: ObligationUpcomingPayload): Promise<ObligationUpcomingResult> {
    return ipcRenderer.invoke(IpcChannels.ObligationsUpcoming, payload);
  },
  obligationsNotify(payload: ObligationNotifyPayload): Promise<ObligationNotifyResult> {
    return ipcRenderer.invoke(IpcChannels.ObligationsNotify, payload);
  },

  backupFullExport(): Promise<FullBackupResult> {
    return ipcRenderer.invoke(IpcChannels.BackupFullExport);
  },
  backupFullImport(): Promise<FullBackupResult> {
    return ipcRenderer.invoke(IpcChannels.BackupFullImport);
  },
  backupFullPeek(): Promise<FullBackupPeekResult> {
    return ipcRenderer.invoke(IpcChannels.BackupFullPeek);
  },

  updatesCheck(): Promise<UpdatesCheckResult> {
    return ipcRenderer.invoke(IpcChannels.UpdatesCheck);
  },

  updatesGetStatus(): Promise<UpdatesGetStatusResult> {
    return ipcRenderer.invoke(IpcChannels.UpdatesGetStatus);
  },

  updatesDownload(): Promise<UpdatesDownloadResult> {
    return ipcRenderer.invoke(IpcChannels.UpdatesDownload);
  },

  updatesQuitInstall(): Promise<UpdatesQuitInstallResult> {
    return ipcRenderer.invoke(IpcChannels.UpdatesQuitInstall);
  },

  onUpdatesDownloadProgress(cb: (p: UpdatesDownloadProgressPayload) => void): () => void {
    const ch = (_e: unknown, payload: UpdatesDownloadProgressPayload) => cb(payload);
    ipcRenderer.on(RendererIpcChannels.UpdatesDownloadProgress, ch);
    return () => ipcRenderer.removeListener(RendererIpcChannels.UpdatesDownloadProgress, ch);
  },

  onUpdatesAvailableHint(cb: (p: UpdatesAvailableHintPayload) => void): () => void {
    const ch = (_e: unknown, payload: UpdatesAvailableHintPayload) => cb(payload);
    ipcRenderer.on(RendererIpcChannels.UpdatesAvailableHint, ch);
    return () => ipcRenderer.removeListener(RendererIpcChannels.UpdatesAvailableHint, ch);
  },
};

contextBridge.exposeInMainWorld('kronos', api);

export type KronosBridge = typeof api;
