// Mantém o contrato do opt-in local explícito e compartilhado entre guard, login e área protegida.
export const MANUAL_ONLY_SYNC_MODE_PARAMETER = 'syncMode';
export const MANUAL_ONLY_SYNC_MODE_VALUE = 'manual-only';

// A allowlist usa nomes literais; não aceita aliases nem depende de resolução DNS.
const LOOPBACK_HOSTNAMES = new Set(['localhost', '127.0.0.1', '::1']);

// Ativa a exceção somente para host loopback literal e um único valor de query permitido.
export function isManualOnlySyncModeEnabled(
  hostname: string,
  syncModeValues: readonly string[],
): boolean {
  const normalizedHostname = normalizeLoopbackHostname(hostname);
  return (
    LOOPBACK_HOSTNAMES.has(normalizedHostname) &&
    syncModeValues.length === 1 &&
    syncModeValues[0] === MANUAL_ONLY_SYNC_MODE_VALUE
  );
}

// Reconstrói somente o destino e o opt-in aprovado, descartando o restante da query original.
export function manualOnlyAuthTarget(
  destination: '/login' | '/area',
  hostname: string,
  syncModeValues: readonly string[],
): string {
  return isManualOnlySyncModeEnabled(hostname, syncModeValues)
    ? `${destination}?${MANUAL_ONLY_SYNC_MODE_PARAMETER}=${MANUAL_ONLY_SYNC_MODE_VALUE}`
    : destination;
}

// Normaliza apenas caixa e colchetes IPv6; não resolve DNS nem aceita aliases de loopback.
function normalizeLoopbackHostname(hostname: string): string {
  const normalized = hostname.toLowerCase();
  return normalized.startsWith('[') && normalized.endsWith(']')
    ? normalized.slice(1, -1)
    : normalized;
}
