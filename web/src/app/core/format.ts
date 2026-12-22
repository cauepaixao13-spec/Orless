/** "há 5 min", "há 3 h", "há 2 dias"; null vira "nunca". */
export function timeAgo(iso: string | null | undefined, now = Date.now()): string {
  if (!iso) return 'nunca';
  const diff = Math.max(0, now - new Date(iso).getTime());
  const min = Math.floor(diff / 60000);
  if (min < 1) return 'agora';
  if (min < 60) return `há ${min} min`;
  const h = Math.floor(min / 60);
  if (h < 24) return `há ${h} h`;
  const d = Math.floor(h / 24);
  return d === 1 ? 'há 1 dia' : `há ${d} dias`;
}

/** Dias inteiros até a data (negativo se já passou). */
export function daysUntil(iso: string | null | undefined, now = Date.now()): number | null {
  if (!iso) return null;
  return Math.ceil((new Date(iso).getTime() - now) / 86400000);
}

export function validityText(iso: string | null | undefined, now = Date.now()): string {
  const d = daysUntil(iso, now);
  if (!iso || d === null) return '—';
  const left = new Date(iso).getTime() - now;
  if (left <= 0) return 'expirado';
  if (left < 86400000) return 'expira em menos de 24 h';
  return d === 1 ? 'expira em 1 dia' : `expira em ${d} dias`;
}
