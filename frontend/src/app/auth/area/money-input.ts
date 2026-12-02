/** Gramática compartilhada dos campos: BRL localizado ou decimal canônico já usado pela API. */
export const MONEY_INPUT_PATTERN =
  '^(?:(?:0|[1-9]\\d*)(?:,\\d{2}|\\.\\d{2})|[1-9]\\d{0,2}(?:\\.\\d{3})+,\\d{2})$';

// Separa as formas canônica, brasileira sem agrupamento e brasileira com milhares bem formados.
const CANONICAL_MONEY_PATTERN = /^(0|[1-9]\d*)\.(\d{2})$/;
const BRAZILIAN_UNGROUPED_PATTERN = /^(0|[1-9]\d*),(\d{2})$/;
const BRAZILIAN_GROUPED_PATTERN = /^([1-9]\d{0,2}(?:\.\d{3})+),(\d{2})$/;

/** Normaliza somente a notação digitada; não arredonda, converte para Number nem altera o rascunho. */
export function parseMoneyInput(value: string): string | null {
  const canonical = CANONICAL_MONEY_PATTERN.exec(value);
  if (canonical !== null) {
    return value;
  }

  const ungrouped = BRAZILIAN_UNGROUPED_PATTERN.exec(value);
  if (ungrouped !== null) {
    return `${ungrouped[1]}.${ungrouped[2]}`;
  }

  const grouped = BRAZILIAN_GROUPED_PATTERN.exec(value);
  if (grouped !== null) {
    return `${grouped[1].replaceAll('.', '')}.${grouped[2]}`;
  }

  return null;
}

/** Compara uma entrada aceita com um teto decimal usando apenas os dígitos da representação textual. */
export function isMoneyInputAtMost(value: string, maximum: string): boolean {
  const normalized = parseMoneyInput(value);
  const normalizedMaximum = CANONICAL_MONEY_PATTERN.exec(maximum);
  if (normalized === null || normalizedMaximum === null) {
    return false;
  }

  const amount = CANONICAL_MONEY_PATTERN.exec(normalized);
  if (amount === null) {
    return false;
  }

  if (amount[1].length !== normalizedMaximum[1].length) {
    return amount[1].length < normalizedMaximum[1].length;
  }

  return (
    amount[1] < normalizedMaximum[1] ||
    (amount[1] === normalizedMaximum[1] && amount[2] <= normalizedMaximum[2])
  );
}
