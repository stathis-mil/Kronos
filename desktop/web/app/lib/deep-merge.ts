/** Αναδρομική συγχώνευση απλών αντικειμένων· τα arrays αντικαθίστανται στο σύνολό τους. */
export function deepMerge<T extends Record<string, unknown>>(
  base: T,
  override: Partial<Record<string, unknown>>
): T {
  const out = { ...base };
  for (const key of Object.keys(override)) {
    const k = key as keyof T;
    const bv = base[k] as unknown;
    const ov = override[key];
    if (
      ov !== null &&
      typeof ov === 'object' &&
      !Array.isArray(ov) &&
      bv !== null &&
      typeof bv === 'object' &&
      !Array.isArray(bv)
    ) {
      out[k] = deepMerge(bv as Record<string, unknown>, ov as Record<string, unknown>) as T[typeof k];
    } else if (ov !== undefined) {
      out[k] = ov as T[typeof k];
    }
  }
  return out;
}
