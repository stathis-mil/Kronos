import { describe, expect, it } from 'vitest';

import {
  matchingClosingParen,
  parseInsertLine,
  parseSqlScalar,
  splitTopLevelCommaList,
} from './mssql-insert-parse';

describe('parseSqlScalar', () => {
  it('parses basics', () => {
    expect(parseSqlScalar('NULL')).toBe(null);
    expect(parseSqlScalar("N'ΑΦΜ'")).toBe('ΑΦΜ');
    expect(parseSqlScalar("N'Test ο''ρε'")).toBe("Test ο'ρε");
    expect(parseSqlScalar("CAST(N'2011-02-15T16:42:33.130' AS DateTime)")).toBe('2011-02-15T16:42:33.130');
    expect(parseSqlScalar('CAST(0.00 AS Decimal(18, 2))')).toBe(0);
    expect(parseSqlScalar('0x')).toEqual(Buffer.alloc(0));
  });
});

describe('splitTopLevelCommaList', () => {
  it('respects commas inside casts', () => {
    const inner = `NULL, CAST(0.00 AS Decimal(18, 2)), N'ab', CAST(N'2012-01-02' AS DateTime)`;
    const parts = splitTopLevelCommaList(inner);
    expect(parts.length).toBe(4);
    expect(parts[3]).toBe(`CAST(N'2012-01-02' AS DateTime)`);
  });
});

describe('parseInsertLine', () => {
  it('parses PARTY-like row', () => {
    const line = `INSERT [dbo].[PARTY] ([ID], [F_AFM], [TAXIS_PASSWORD]) VALUES (5, N'123', N'y')`;
    const r = parseInsertLine(line, 'PARTY');
    expect(r?.columns).toEqual(['ID', 'F_AFM', 'TAXIS_PASSWORD']);
    expect(r?.values).toEqual([5, '123', 'y']);
  });

  it('finds nested VALUES parens column list', () => {
    const s = `( [ID], [DESCR] )`;
    expect(matchingClosingParen(s, s.indexOf('('))).toBeGreaterThan(0);
  });
});
