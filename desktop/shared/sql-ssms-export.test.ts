import { describe, expect, it } from 'vitest';
import { decodeSqlSsmsExportBuffer } from './sql-ssms-export';

describe('decodeSqlSsmsExportBuffer', () => {
  it('decodes UTF-16 LE with BOM FF FE like SSMS', () => {
    const body = 'USE [x]\r\nGO\r\nINSERT [dbo].[PARTY] ([]) VALUES ()';
    const buf = Buffer.concat([Buffer.from([0xff, 0xfe]), Buffer.from(body, 'utf16le')]);
    expect(decodeSqlSsmsExportBuffer(buf)).toBe(body);
  });

  it('decodes UTF-8 BOM', () => {
    const txt = '-- hi';
    const buf = Buffer.concat([Buffer.from([0xef, 0xbb, 0xbf]), Buffer.from(txt, 'utf8')]);
    expect(decodeSqlSsmsExportBuffer(buf)).toBe(txt);
  });

  it('decodes plain UTF-8 without BOM', () => {
    const txt = 'INSERT [dbo].[T] ([] ) VALUES ()';
    expect(decodeSqlSsmsExportBuffer(Buffer.from(txt, 'utf8'))).toBe(txt);
  });

  it('decodes UTF-16 BE BOM', () => {
    const body = 'A';
    /** UTF-16 BE · ‘A’ = U+0041 ⇒ 00 41 */
    const inner = Buffer.from([0x00, 0x41]);
    const buf = Buffer.concat([Buffer.from([0xfe, 0xff]), inner]);
    expect(decodeSqlSsmsExportBuffer(buf)).toBe(body);
  });
});
