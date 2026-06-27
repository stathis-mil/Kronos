/**
 * Ελαφρύς parser για single-row INSERT στο στυλ MSSQL SSMS export:
 * INSERT [dbo].[PARTY] ([c1],[c2]) VALUES (...)
 */
function isNStringAt(s: string, i: number): boolean {
  const ch = s[i];
  return (ch === 'N' || ch === 'n') && s[i + 1] === "'";
}

/** Τελευταία `)` που κλείνει το `(` στο openIdx, αγνοώντας strings N'..' / '..'. */
export function matchingClosingParen(s: string, openIdx: number): number {
  let depth = 0;
  let inStr = false;
  for (let i = openIdx; i < s.length; i++) {
    const c = s[i];
    if (inStr) {
      if (c === "'") {
        if (s[i + 1] === "'") {
          i++;
          continue;
        }
        inStr = false;
      }
      continue;
    }
    if (isNStringAt(s, i)) {
      inStr = true;
      i++;
      continue;
    }
    if (c === "'") {
      inStr = true;
      continue;
    }
    if (c === '(') depth++;
    else if (c === ')') {
      depth--;
      if (depth === 0) return i;
    }
  }
  throw new Error('Unbalanced parentheses');
}

export function splitTopLevelCommaList(inner: string): string[] {
  const parts: string[] = [];
  let start = 0;
  let depth = 0;
  let inStr = false;
  const src = inner;

  for (let i = 0; i < src.length; i++) {
    const c = src[i];
    if (inStr) {
      if (c === "'") {
        if (src[i + 1] === "'") {
          i++;
          continue;
        }
        inStr = false;
      }
      continue;
    }
    if (isNStringAt(src, i)) {
      inStr = true;
      i++;
      continue;
    }
    if (c === "'") {
      inStr = true;
      continue;
    }
    if (c === '(') depth++;
    else if (c === ')') depth--;
    else if (c === ',' && depth === 0) {
      parts.push(src.slice(start, i).trim());
      start = i + 1;
    }
  }
  parts.push(src.slice(start).trim());
  return parts.filter((p) => p.length > 0);
}

function parenthesesBalanced(s: string): boolean {
  let d = 0;
  let inStr = false;
  for (let i = 0; i < s.length; i++) {
    const c = s[i]!;
    if (inStr) {
      if (c === "'") {
        if (s[i + 1] === "'") {
          i++;
          continue;
        }
        inStr = false;
      }
      continue;
    }
    if (isNStringAt(s, i)) {
      inStr = true;
      i++;
      continue;
    }
    if (c === "'") {
      inStr = true;
      continue;
    }
    if (c === '(') d++;
    else if (c === ')') {
      d--;
      if (d < 0) return false;
    }
  }
  return d === 0;
}

/** MSSQL `CAST(expr AS Type)` όπου στο Type υπάρχουν παρενθέσεις (π.χ. Decimal(18, 2)), ή σε nested CAST. */
function splitMsSqlCastExpressionAndType(inner: string): [string, string] | null {
  const re = /\s+AS\s+/gi;
  let m: RegExpExecArray | null;
  let expr: string | null = null;
  let sqlType: string | null = null;
  while ((m = re.exec(inner)) !== null) {
    const left = inner.slice(0, m.index);
    if (!/\S/.test(left)) continue;
    if (!parenthesesBalanced(left)) continue;
    expr = left.trim();
    sqlType = inner.slice(m.index + m[0].length).trim();
  }
  if (expr == null || sqlType == null) return null;
  return [expr, sqlType];
}

function parseBareNumberOrBit(s: string): string | number | boolean {
  if (s.toUpperCase() === 'TRUE' || s === '1') return true;
  if (s.toUpperCase() === 'FALSE' || s === '0') return false;

  const n = Number(s);
  if (!Number.isNaN(n) && Number.isFinite(n) && s !== '') return n;
  return s;
}

export function parseSqlScalar(token: string): unknown {
  const t = token.trim();
  if (t.length === 0) throw new Error('Empty SQL value token');

  const up = t.toUpperCase();
  if (up === 'NULL') return null;

  const hex = /^0x([0-9a-f]*)$/i.exec(t);
  if (hex) {
    const body = hex[1]!;
    if (!body.length) return Buffer.alloc(0);
    return Buffer.from(body, 'hex');
  }

  const castHead = /^CAST\s*\(/i.exec(t);
  if (castHead && castHead.index !== undefined) {
    const exprOpenParen = castHead.index + castHead[0].length - 1;
    const exprCloseParen = matchingClosingParen(t, exprOpenParen);
    const restAfter = t.slice(exprCloseParen + 1).trim();
    if (restAfter === '' || restAfter === ';') {
      const innerSlice = t.slice(exprOpenParen + 1, exprCloseParen).trim();
      const tup = splitMsSqlCastExpressionAndType(innerSlice);
      if (tup) {
        const [castExpr] = tup;
        return parseSqlScalar(castExpr);
      }
    }
  }

  if (isNStringAt(t, 0)) {
    let j = 2;
    let out = '';
    while (j < t.length) {
      if (t[j] === "'") {
        if (t[j + 1] === "'") {
          out += "'";
          j += 2;
          continue;
        }
        if (j + 1 !== t.length) throw new Error("Trailing garbage after N' string");
        return out;
      }
      out += t[j]!;
      j++;
    }
    throw new Error("Unterminated N' string");
  }

  if (t[0] === "'") {
    let j = 1;
    let out = '';
    while (j < t.length) {
      if (t[j] === "'") {
        if (t[j + 1] === "'") {
          out += "'";
          j += 2;
          continue;
        }
        if (j + 1 !== t.length) throw new Error('Trailing garbage after string');
        return out;
      }
      out += t[j]!;
      j++;
    }
    throw new Error('Unterminated string');
  }

  return parseBareNumberOrBit(t);
}

export type ParsedInsertValues = {
  columns: string[];
  values: unknown[];
};

export function normalizeSqlColumn(raw: string): string {
  return raw.replace(/^\[/, '').replace(/\]$/, '').trim();
}

/** Single-row INSERT. Επιστρέφει null αν δεν ταιριάζει σε expectedTable ή ουσιαστικά διαφορετικό format. */
export function parseInsertLine(block: string, expectedTable: string): ParsedInsertValues | null {
  const norm = block.replace(/^\uFEFF/, '').trim();
  const head = /^INSERT\s+\[dbo\]\.\[([^\]]+)\]\s*\(/i.exec(norm);
  if (!head || head[1]!.toUpperCase() !== expectedTable.toUpperCase()) return null;

  const colsOpen = head.index! + head[0].length - 1;
  const colsClose = matchingClosingParen(norm, colsOpen);
  const colsInner = norm.slice(colsOpen + 1, colsClose);

  const tail = norm.slice(colsClose + 1);
  const vm = /\bVALUES\s*\(/i.exec(tail);
  if (!vm || vm.index === undefined) return null;

  const valOpenParen = colsClose + 1 + vm.index + vm[0].length - 1;
  const valCloseParen = matchingClosingParen(norm, valOpenParen);
  const valsInner = norm.slice(valOpenParen + 1, valCloseParen);

  const columns = colsInner.split(',').map((c) => normalizeSqlColumn(c.trim()));
  const rawValues = splitTopLevelCommaList(valsInner);

  if (rawValues.length !== columns.length) {
    throw new Error(
      `[${expectedTable}] ${String(columns.length)} στήλες vs ${String(rawValues.length)} τιμές · πολυ-σειριακό INSERT ή άλλο format.`
    );
  }

  const values = rawValues.map((v) => parseSqlScalar(v));
  return { columns, values };
}

export function rowObjectFromInsert(p: ParsedInsertValues): Record<string, unknown> {
  const o: Record<string, unknown> = {};
  for (let i = 0; i < p.columns.length; i++) {
    o[p.columns[i]!] = p.values[i];
  }
  return o;
}

/** Εξάγει γραμμές ή πολλές γραμμές που ανήκουν στο ίδιο INSERT μέχρι να κλείνουν σωστά οι (). */
export function extractInsertStatements(content: string, tableName: string): string[] {
  const marker = `INSERT [dbo].[${tableName}]`;
  const lines = content.split(/\r?\n/);
  const out: string[] = [];
  let buf = '';

  function tryFlush(force = false): void {
    if (!buf.trim()) {
      buf = '';
      return;
    }
    try {
      const p = parseInsertLine(buf, tableName);
      if (p) {
        out.push(buf.trim());
        buf = '';
        return;
      }
    } catch {
      //
    }
    if (force) buf = '';
  }

  for (const line of lines) {
    const trimmed = line.trim();
    const upLine = trimmed.toUpperCase();
    if (upLine.startsWith('GO')) continue;

    const startsNewInsert = /^INSERT\s+\[dbo\]\.\[/i.test(trimmed);

    if (startsNewInsert && !trimmed.toUpperCase().startsWith(marker.toUpperCase())) {
      tryFlush(true);
      continue;
    }

    if (!buf && trimmed.toUpperCase().startsWith(marker.toUpperCase())) {
      buf = trimmed;
      tryFlush();
      continue;
    }

    if (buf) {
      buf += `\n${line}`;
      tryFlush();
    }
  }

  tryFlush(true);

  const seen = new Set<string>();
  return out.filter((s) => {
    if (!s.trim().toUpperCase().startsWith(marker.toUpperCase())) return false;
    if (seen.has(s)) return false;
    seen.add(s);
    return true;
  });
}
