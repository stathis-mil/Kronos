/** Σύνδεση χρήστη για audit · κράτα null όταν δεν έχει γίνει login. */

let activeUsername: string | null = null;

export function setSessionUsername(u: string | null): void {
  activeUsername = u?.trim() || null;
}

/** Username μετά login ή `null` — χωρίς `"anonymous"` (για επικύρωση δικαιωμάτων). */

export function getAuthenticatedUsername(): string | null {
  return activeUsername;
}

/** Ισχύει μόνο μετά επιτυχής `tryLogin`. */

export function isSessionAuthenticated(): boolean {
  return activeUsername !== null && activeUsername.trim() !== '';
}

/** Για audit· όταν χωρίς login επιστρέφει `anonymous`. */

export function getSessionUsername(): string {
  const u = activeUsername?.trim();

  return u && u !== '' ? u : 'anonymous';
}
