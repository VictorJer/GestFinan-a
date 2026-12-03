import { describe, expect, it } from 'vitest';
import { isManualOnlySyncModeEnabled, manualOnlyAuthTarget } from './manual-only-sync-mode';

// Confirma que a exceção local depende do host literal e do único valor de query aprovado.
describe('Resolução do modo local manual-only', () => {
  // Aceita somente os três hosts loopback previstos, incluindo as formas de IPv6 do navegador.
  it.each(['localhost', 'LOCALHOST', '127.0.0.1', '::1', '[::1]'])(
    'aceita o host loopback literal %s com o parâmetro único válido',
    (hostname) => {
      expect(isManualOnlySyncModeEnabled(hostname, ['manual-only'])).toBe(true);
    },
  );

  // Rejeita qualquer host que não seja exatamente localhost, IPv4 ou IPv6 de loopback.
  it.each(['', '127.0.0.2', 'localhost.', 'api.localhost', 'finora.example', '::2'])(
    'mantém o modo automático no host não permitido %s',
    (hostname) => {
      expect(isManualOnlySyncModeEnabled(hostname, ['manual-only'])).toBe(false);
    },
  );

  // Ausência, valor diferente ou chave repetida não desativam a avaliação automática.
  it.each([
    { label: 'ausência', values: [] as string[] },
    { label: 'valor diferente', values: ['automatic'] },
    { label: 'capitalização diferente', values: ['MANUAL-ONLY'] },
    { label: 'chave duplicada', values: ['manual-only', 'manual-only'] },
  ])('mantém o modo automático para $label', ({ values }) => {
    expect(isManualOnlySyncModeEnabled('localhost', values)).toBe(false);
  });

  // Redirecionamentos só levam o parâmetro validado; os demais argumentos da URL não têm destino.
  it.each(['/login', '/area'] as const)(
    'recria o destino %s exclusivamente com o opt-in local validado',
    (destination) => {
      expect(manualOnlyAuthTarget(destination, 'localhost', ['manual-only'])).toBe(
        `${destination}?syncMode=manual-only`,
      );
      expect(manualOnlyAuthTarget(destination, 'remote.example', ['manual-only'])).toBe(
        destination,
      );
    },
  );
});
