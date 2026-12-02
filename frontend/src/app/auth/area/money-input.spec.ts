import { describe, expect, it } from 'vitest';
import { isMoneyInputAtMost, parseMoneyInput } from './money-input';

// Entradas aceitas chegam textuais e são normalizadas sem alterar seus centavos.
describe('normalização monetária da interface', () => {
  // A vírgula local, milhares agrupados e o formato canônico convergem para o contrato HTTP existente.
  it.each([
    ['0,01', '0.01'],
    ['1234,56', '1234.56'],
    ['1.234,56', '1234.56'],
    ['1234.56', '1234.56'],
    ['99.999.999.999.999.999,99', '99999999999999999.99'],
  ])('normaliza %s para %s sem arredondamento', (input, expected) => {
    expect(parseMoneyInput(input)).toBe(expected);
  });

  // Separadores ambíguos, precisão diferente de dois dígitos e sinais/símbolos são recusados.
  it.each(['1,234.56', '1.23,45', '1,234', '1,2345', '1.234', '-1,00', 'R$ 1,00', '01,00'])(
    'recusa a forma inválida %s',
    (input) => {
      expect(parseMoneyInput(input)).toBeNull();
    },
  );

  // O limite é inclusivo e compara centavos por texto, sem converter o valor para Number.
  it('aceita exatamente o limite e recusa um valor imediatamente superior', () => {
    const maximum = '99999999999999999.99';

    expect(isMoneyInputAtMost('99.999.999.999.999.999,99', maximum)).toBe(true);
    expect(isMoneyInputAtMost('100000000000000000.00', maximum)).toBe(false);
    expect(isMoneyInputAtMost('1,234.56', maximum)).toBe(false);
  });
});
