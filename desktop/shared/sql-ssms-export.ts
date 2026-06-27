import fs from 'fs';

/**
 * Αποκωδικοποίηση buffer από «Generate Scripts» του SSMS που συχνά γράφει **UTF-16 LE**
 * με BOM FF FE ή UTF-16 BE BOM FE FF / UTF-8 BOM EF BB BF). Το ανάγνωσμα ως utf8 διαλύει το κείμενο.
 */
export function decodeSqlSsmsExportBuffer(buf: Buffer): string {
  if (buf.length >= 2 && buf[0] === 0xff && buf[1] === 0xfe) {
    return buf.subarray(2).toString('utf16le');
  }
  if (buf.length >= 2 && buf[0] === 0xfe && buf[1] === 0xff) {
    return new TextDecoder('utf-16be').decode(buf.subarray(2));
  }
  if (buf.length >= 3 && buf[0] === 0xef && buf[1] === 0xbb && buf[2] === 0xbf) {
    return buf.subarray(3).toString('utf8');
  }
  return buf.toString('utf8');
}

export function readSqlSsmsExportSync(absPath: string): string {
  const raw = decodeSqlSsmsExportBuffer(fs.readFileSync(absPath));
  /** Αόρατος BOM αν ο decoder τον άφησε ως πρώτο χαρακτήρα. */
  if (raw.length > 0 && raw.charCodeAt(0) === 0xfeff) return raw.slice(1);
  return raw;
}
