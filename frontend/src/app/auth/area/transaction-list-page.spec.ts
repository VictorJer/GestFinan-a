import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { API_BASE_URL } from '../../api-base-url.token';
import { apiAuthInterceptor } from '../api-auth.interceptor';
import { SessionService } from '../session';
import { TransactionListPage } from './transaction-list-page';
import { vi } from 'vitest';

const API_BASE = 'https://api.example.test/proxy/';
const CARDS_URL = `${API_BASE}api/cards`;
const CATEGORIES_URL = `${API_BASE}api/categories`;
const TRANSACTIONS_URL = `${API_BASE}api/transactions`;
const TRANSACTION_EXPORT_URL = `${TRANSACTIONS_URL}/export`;
const RECURRENCE_CANDIDATES_URL = `${TRANSACTIONS_URL}/recurrence-candidates`;
const RECURRENCE_EVALUATE_URL = `${RECURRENCE_CANDIDATES_URL}/evaluate`;
const CARD_ID = '2a990192-cb59-43eb-8520-cfef6a0e3e40';
const CATEGORY_ID = '6e209084-7488-4d97-930f-10f52df4b116';
// Mantém IDs sintéticos distintos para reproduzir chegada tardia e associação ausente do catálogo.
const FOOD_CATEGORY_ID = '4cd54708-64b7-4f46-ae67-23ed715e7f1e';
const HEALTH_CATEGORY_ID = 'cfca5f9c-5fa0-4b6a-8acd-55bdbf904b27';
const MISSING_CATEGORY_ID = 'ae5f78c8-d8e1-4be4-9de4-1e0e47d9a683';
const MOVEMENT_ID = '5b76333c-6d8e-4d9e-aac6-3a6096f97ab1';
const CREATED_CATEGORY_ID = '11b8435c-912c-4528-9e5d-89c924f950a2';
const RECURRENCE_CANDIDATE_ID = 'f2ea634d-9f08-4bc0-9319-521b773844e3';
const SECOND_MOVEMENT_ID = '64965e38-e2e3-4b52-afd2-6bb1cfcf2450';
const THIRD_MOVEMENT_ID = '9a0cc19d-c360-4a93-8ba1-6f5353c8871d';

// Espelha os 14 códigos SNAKE_CASE do controlador e um valor externo não contratado.
const reasonLabelCases = [
  { field: 'natureReason', code: 'MISSING_OPERATION_TYPE', label: 'Tipo de operação ausente' },
  {
    field: 'natureReason',
    code: 'UNKNOWN_OPERATION_TYPE',
    label: 'Tipo de operação não reconhecido',
  },
  {
    field: 'natureReason',
    code: 'CONTRADICTORY_TYPE_OR_SIGN',
    label: 'Tipo e sinal contraditórios',
  },
  { field: 'dateReason', code: 'MISSING_REQUIRED_FIELD', label: 'Campo necessário ausente' },
  { field: 'natureReason', code: 'UNSUPPORTED_CURRENCY', label: 'Moeda não compatível' },
  { field: 'natureReason', code: 'NOT_PURCHASE', label: 'Não classificado como compra' },
  { field: 'situationReason', code: 'NOT_EFFECTIVE', label: 'Não efetivado' },
  { field: 'situationReason', code: 'UNKNOWN_STATUS', label: 'Situação não reconhecida' },
  {
    field: 'situationReason',
    code: 'INVALID_INSTALLMENT',
    label: 'Metadados de parcela inválidos',
  },
  { field: 'situationReason', code: 'FUTURE_INSTALLMENT', label: 'Parcela futura' },
  { field: 'dateReason', code: 'INVALID_DATE', label: 'Data inválida' },
  { field: 'dateReason', code: 'MISSING_DATE_OFFSET', label: 'Fuso horário ausente' },
  { field: 'dateReason', code: 'TIME_ZONE_UNAVAILABLE', label: 'Fuso horário indisponível' },
  { field: 'natureReason', code: 'UNLINKED_REFUND', label: 'Estorno sem vínculo' },
  {
    field: 'natureReason',
    code: 'UNEXPECTED_EXTERNAL_REASON',
    label: 'Motivo não reconhecido',
  },
] as const;

let backend: HttpTestingController;
let fixture: ComponentFixture<TransactionListPage> | undefined;
let restoreObjectUrlApi: (() => void) | null = null;

// Compõe a página real com interceptor e transporte sintético para impedir acesso a serviços externos.
function configurePage(): void {
  TestBed.configureTestingModule({
    imports: [TransactionListPage],
    providers: [
      { provide: API_BASE_URL, useValue: API_BASE },
      provideHttpClient(withInterceptors([apiAuthInterceptor])),
      provideHttpClientTesting(),
    ],
  });
  backend = TestBed.inject(HttpTestingController);
  TestBed.inject(SessionService).startSession({
    accessToken: 'synthetic-transaction-page-token',
    tokenType: 'Bearer',
    expiresIn: 1800,
    expiresAtUtc: new Date(Date.now() + 30 * 60 * 1000).toISOString(),
  });
}

// Monta a rota após instalar a sessão para que os GETs fiquem vinculados à geração correta.
function openPage(): ComponentFixture<TransactionListPage> {
  fixture = TestBed.createComponent(TransactionListPage);
  fixture.detectChanges();
  return fixture;
}

// Responde filtros de cartão e categoria com opções sintéticas, incluindo o virtual nulo não filtrável.
function flushFilterOptions(candidates: readonly Record<string, unknown>[] = []): void {
  backend
    .expectOne(CARDS_URL)
    .flush([{ id: CARD_ID, name: 'Cartão principal', lastFour: '1234', currencyCode: 'BRL' }]);
  backend.expectOne(CATEGORIES_URL).flush([
    { id: CATEGORY_ID, name: 'Pessoal', kind: 'personal' },
    { id: null, name: 'Sem categoria', kind: 'unassigned' },
  ]);
  backend.expectOne(RECURRENCE_CANDIDATES_URL).flush(candidates);
}

// Localiza GET de movimentos pela URL-base e deixa parâmetros disponíveis para asserções separadas.
function expectTransactionRequest() {
  return backend.expectOne((request) => request.url === TRANSACTIONS_URL);
}

// Mantém cada movimento completo conforme o contrato, permitindo testar textos desconhecidos e campos ausentes.
function movement(overrides: Record<string, unknown> = {}): Record<string, unknown> {
  return {
    id: '5b76333c-6d8e-4d9e-aac6-3a6096f97ab1',
    cardId: CARD_ID,
    description: 'Compra de teste sintético',
    amount: 17.25,
    currencyCode: 'BRL',
    originalDate: 'data original textual de origem',
    transactionDate: '2026-11-24',
    dateReason: null,
    nature: 'Purchase',
    natureReason: null,
    situation: 'Effective',
    situationReason: null,
    installmentNumber: null,
    totalInstallments: null,
    categoryId: null,
    note: null,
    ...overrides,
  };
}

// Conserva sucesso, janela e execução como informações independentes, sem completar campos desconhecidos.
function coverage(overrides: Record<string, unknown> = {}): Record<string, unknown> {
  return {
    lastSuccessfulImportAtUtc: null,
    lastSuccessfulWindow: null,
    latestExecution: null,
    ...overrides,
  };
}

// Cria envelopes paginados sintéticos com contagem do conjunto e cobertura da mesma resposta.
function pageResponse(
  items: readonly Record<string, unknown>[] = [movement()],
  overrides: Record<string, unknown> = {},
): Record<string, unknown> {
  return {
    items,
    page: 1,
    pageSize: 25,
    filteredCount: items.length,
    coverage: coverage(),
    ...overrides,
  };
}

// Cria apenas a resposta vazia contratual para provar que seleção vazia continua baixável.
function emptyCsvResponse(): Blob {
  return new Blob(
    [
      '\uFEFFdescricao;dataOriginal;dataTecnica;valor;moeda;natureza;situacao;categoria;observacao\r\n',
    ],
    { type: 'text/csv; charset=utf-8' },
  );
}

// Substitui a URL do navegador sem criar dados reais e restaura a implementação após cada teste.
function stubObjectUrlApi() {
  const urlApi = document.defaultView?.URL;
  if (urlApi === undefined || urlApi === null) {
    throw new Error('O teste precisa de um contexto DOM.');
  }

  const previousCreate = Object.getOwnPropertyDescriptor(urlApi, 'createObjectURL');
  const previousRevoke = Object.getOwnPropertyDescriptor(urlApi, 'revokeObjectURL');
  const createObjectUrl = vi.fn((_blob: Blob) => 'blob:synthetic-transaction-export');
  const revokeObjectUrl = vi.fn((_url: string) => undefined);
  Object.defineProperty(urlApi, 'createObjectURL', { configurable: true, value: createObjectUrl });
  Object.defineProperty(urlApi, 'revokeObjectURL', { configurable: true, value: revokeObjectUrl });

  restoreObjectUrlApi = () => {
    if (previousCreate === undefined) {
      Reflect.deleteProperty(urlApi, 'createObjectURL');
    } else {
      Object.defineProperty(urlApi, 'createObjectURL', previousCreate);
    }
    if (previousRevoke === undefined) {
      Reflect.deleteProperty(urlApi, 'revokeObjectURL');
    } else {
      Object.defineProperty(urlApi, 'revokeObjectURL', previousRevoke);
    }
    restoreObjectUrlApi = null;
  };

  return { createObjectUrl, revokeObjectUrl };
}

// Cria candidato sintético com três IDs internos; campos financeiros permanecem fora do DTO.
function recurrenceCandidate(overrides: Record<string, unknown> = {}): Record<string, unknown> {
  return {
    candidateId: RECURRENCE_CANDIDATE_ID,
    policyVersion: 'recurrence-v1',
    occurrenceTransactionIds: [MOVEMENT_ID, SECOND_MOVEMENT_ID, THIRD_MOVEMENT_ID],
    isCurrent: true,
    decision: null,
    decisionUpdatedAtUtc: null,
    ...overrides,
  };
}

// Atualiza um controle nativo como uma pessoa usuária faria e emite o evento DOM correspondente.
function setControlValue(element: HTMLElement, selector: string, value: string): void {
  const control = element.querySelector<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>(
    selector,
  );
  if (control === null) {
    throw new Error(`Controle ausente no cenário: ${selector}`);
  }
  control.value = value;
  control.dispatchEvent(
    new Event(control.tagName === 'SELECT' ? 'change' : 'input', { bubbles: true }),
  );
}

// Garante lista descritiva, filtros e recuperação sem sincronização nem dados financeiros agregados.
describe('Página protegida de movimentos', () => {
  beforeEach(() => configurePage());

  afterEach(() => {
    fixture?.destroy();
    fixture = undefined;
    backend.expectNone((request) => request.url.toLowerCase().includes('/sync'));
    backend.verify({ ignoreCancelled: true });
    restoreObjectUrlApi?.();
    vi.restoreAllMocks();
  });

  // Natureza/situação desconhecidas, datas, parcelas e valores aparecem separados sem total ou zero inventado.
  it('apresenta movimentos individuais, campos ausentes e cobertura sem agregados', () => {
    const page = openPage();
    flushFilterOptions();
    expectTransactionRequest().flush(
      pageResponse(
        [
          movement({
            nature: 'Unknown',
            natureReason: 'UNKNOWN_OPERATION_TYPE',
            situation: 'Pending',
            originalDate: 'data original textual de origem',
            transactionDate: '2026-11-24',
          }),
        ],
        {
          filteredCount: 1,
          coverage: coverage({
            lastSuccessfulImportAtUtc: '2026-11-24T10:00:00Z',
            lastSuccessfulWindow: {
              requestedFrom: '2026-11-01',
              requestedToExclusive: null,
              observedFrom: '2026-11-02',
              observedTo: '2026-11-24',
              coverageState: 'Partial',
            },
            latestExecution: {
              state: 'Failed',
              coverageState: 'Unknown',
              failureCode: 'PRIVATE_CODE',
            },
          }),
        },
      ),
    );
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    const movementRow = rendered.querySelector('#movement-results-table tbody tr');
    const itemText = movementRow?.textContent ?? '';
    const categoryFilter = rendered.querySelector<HTMLSelectElement>('#movement-category-filter');
    const movementDetails = rendered.querySelector<HTMLDetailsElement>('[data-movement-details]');

    expect(rendered.querySelectorAll('#movement-results-table tbody tr')).toHaveLength(1);
    expect(itemText).toContain('R$');
    expect(itemText).toContain('Cartão principal');
    expect(itemText).toContain('data original textual de origem');
    expect(itemText).toContain('2026-11-24');
    expect(itemText).toContain('Natureza não reconhecida');
    expect(itemText).toContain('Tipo de operação não reconhecido');
    expect(itemText).toContain('Pendente');
    expect(itemText).toContain('Não informadas');
    expect(itemText).toContain('Sem categoria');
    expect(itemText).not.toContain('UNKNOWN_OPERATION_TYPE');
    expect(itemText).not.toContain('Efetivado');
    expect(itemText).not.toContain('Não informado: 0');
    expect(categoryFilter?.textContent).not.toContain('Sem categoria');
    expect(rendered.textContent).toContain('1 movimento no conjunto filtrado');
    expect(rendered.textContent).toContain('cobertura Parcial');
    expect(rendered.textContent).toContain('Execução mais recente');
    expect(rendered.textContent).not.toContain('PRIVATE_CODE');
    expect(rendered.querySelectorAll('canvas, svg')).toHaveLength(0);
    expect(rendered.querySelectorAll('#movement-results-table')).toHaveLength(1);
    expect(movementDetails?.open).toBe(false);
    expect(movementDetails?.querySelector('summary')?.textContent).toContain(
      'Detalhes, metadados e ações',
    );
    expect(rendered.querySelector('#movement-results-scroll')?.getAttribute('role')).toBe('region');
    expect(rendered.querySelector('#movement-results-scroll')?.className).toContain(
      'overflow-x-auto',
    );
    expect(rendered.querySelector('#movement-results-table')?.className).toContain(
      'min-w-[1040px]',
    );
    expect(rendered.querySelector('#movement-results-scroll')?.getAttribute('tabindex')).toBe('0');
    expect(rendered.querySelector('#movement-results-table thead')?.textContent).toContain(
      'Valor individual',
    );
    expect(rendered.textContent).not.toMatch(/\b(?:saldo|soma|média|gráfico)\b/i);
  });

  // O disclosure nativo expõe as ações por teclado e mantém rascunhos ao recolher/reabrir.
  it('preserva os rascunhos ao recolher e reabrir detalhes sem gravar', () => {
    const page = openPage();
    flushFilterOptions([recurrenceCandidate()]);
    expectTransactionRequest().flush(
      pageResponse([
        movement({
          categoryId: CATEGORY_ID,
          note: 'Observação já salva',
          installmentNumber: 2,
          totalInstallments: 8,
        }),
      ]),
    );
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    const details = rendered.querySelector<HTMLDetailsElement>('[data-movement-details]');
    const summary = details?.querySelector<HTMLElement>('summary');
    expect(details?.open).toBe(false);
    expect(summary?.textContent).toContain('Detalhes, metadados e ações');
    summary?.focus();
    expect(document.activeElement).toBe(summary);
    summary?.click();
    page.detectChanges();
    expect(details?.open).toBe(true);
    expect(rendered.textContent).toContain('Parcela 2 de 8');
    expect(rendered.textContent).toContain('Observação já salva');
    expect(rendered.textContent).toContain('Sugestão: possível recorrência');

    setControlValue(
      rendered,
      `#movement-category-editor-${MOVEMENT_ID}`,
      '__virtual_null_category__',
    );
    setControlValue(rendered, `#movement-note-editor-${MOVEMENT_ID}`, 'Rascunho preservado');
    page.detectChanges();
    details!.open = false;
    page.detectChanges();
    summary?.click();
    page.detectChanges();

    expect(details?.open).toBe(true);
    expect(
      rendered.querySelector<HTMLSelectElement>(`#movement-category-editor-${MOVEMENT_ID}`)?.value,
    ).toBe('__virtual_null_category__');
    expect(
      rendered.querySelector<HTMLTextAreaElement>(`#movement-note-editor-${MOVEMENT_ID}`)?.value,
    ).toBe('Rascunho preservado');
    expect(rendered.textContent).toContain('Categoria confirmadaPessoal');
    backend.expectNone(
      (request) => request.method === 'PATCH' && request.url.endsWith('/annotation'),
    );
    backend.expectNone((request) => request.method === 'PUT' && request.url.endsWith('/decision'));
  });

  // As três escolhas permanecem corrigíveis e são associadas ao movimento, sem criar outra lista.
  it('confirma, rejeita e corrige uma sugestão sem substituir os dados do movimento', () => {
    const page = openPage();
    flushFilterOptions([recurrenceCandidate()]);
    expectTransactionRequest().flush(
      pageResponse([movement({ installmentNumber: 1, totalInstallments: 12 })]),
    );
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    expect(rendered.querySelectorAll('#movement-results-table tbody tr')).toHaveLength(1);
    expect(rendered.querySelectorAll('table')).toHaveLength(1);
    expect(rendered.textContent).toContain('Sugestão: possível recorrência');
    expect(rendered.textContent).toContain('Ainda sem decisão do titular.');
    expect(rendered.textContent).toContain('Parcelamento informado pela origem (Pluggy)');
    expect(rendered.textContent).toContain('Parcela 1 de 12');
    expect(rendered.textContent).toContain('Esses metadados da origem não confirmam recorrência.');
    expect(rendered.textContent).not.toContain(SECOND_MOVEMENT_ID);
    expect(rendered.textContent).not.toContain(THIRD_MOVEMENT_ID);

    const decisionSelector = `#recurrence-decision-${RECURRENCE_CANDIDATE_ID}`;
    setControlValue(rendered, decisionSelector, 'Subscription');
    page.detectChanges();
    rendered
      .querySelector<HTMLButtonElement>(
        `button[aria-describedby="recurrence-candidate-title-${RECURRENCE_CANDIDATE_ID}"]`,
      )
      ?.click();
    const confirmationRequest = backend.expectOne(
      `${RECURRENCE_CANDIDATES_URL}/${RECURRENCE_CANDIDATE_ID}/decision`,
    );
    expect(confirmationRequest.request.method).toBe('PUT');
    expect(confirmationRequest.request.body).toEqual({ decision: 'Subscription' });
    confirmationRequest.flush(
      {
        candidateId: RECURRENCE_CANDIDATE_ID,
        decision: 'Subscription',
        decisionUpdatedAtUtc: '2026-11-25T12:30:00Z',
      },
      { status: 200, statusText: 'OK' },
    );
    page.detectChanges();
    expect(rendered.textContent).toContain('Decisão do titular: Assinatura');
    expect(rendered.textContent).toContain(
      'Decisão salva. Os movimentos originais permanecem inalterados.',
    );

    setControlValue(rendered, decisionSelector, 'Rejected');
    page.detectChanges();
    rendered
      .querySelector<HTMLButtonElement>(
        `button[aria-describedby="recurrence-candidate-title-${RECURRENCE_CANDIDATE_ID}"]`,
      )
      ?.click();
    const rejectionRequest = backend.expectOne(
      `${RECURRENCE_CANDIDATES_URL}/${RECURRENCE_CANDIDATE_ID}/decision`,
    );
    expect(rejectionRequest.request.body).toEqual({ decision: 'Rejected' });
    rejectionRequest.flush(
      {
        candidateId: RECURRENCE_CANDIDATE_ID,
        decision: 'Rejected',
        decisionUpdatedAtUtc: '2026-11-25T12:31:00Z',
      },
      { status: 200, statusText: 'OK' },
    );
    page.detectChanges();
    expect(rendered.textContent).toContain('Decisão do titular: Padrão rejeitado');

    setControlValue(rendered, decisionSelector, 'IndependentPurchases');
    page.detectChanges();
    rendered
      .querySelector<HTMLButtonElement>(
        `button[aria-describedby="recurrence-candidate-title-${RECURRENCE_CANDIDATE_ID}"]`,
      )
      ?.click();
    const correctionRequest = backend.expectOne(
      `${RECURRENCE_CANDIDATES_URL}/${RECURRENCE_CANDIDATE_ID}/decision`,
    );
    expect(correctionRequest.request.body).toEqual({ decision: 'IndependentPurchases' });
    correctionRequest.flush(
      {
        candidateId: RECURRENCE_CANDIDATE_ID,
        decision: 'IndependentPurchases',
        decisionUpdatedAtUtc: '2026-11-25T12:32:00Z',
      },
      { status: 200, statusText: 'OK' },
    );
    page.detectChanges();

    const movementRowText =
      rendered.querySelector('#movement-results-table tbody tr')?.textContent ?? '';
    expect(movementRowText).toContain('Decisão do titular: Compras independentes');
    expect(movementRowText).toMatch(/R\$\s*17,25/);
    expect(movementRowText).toContain('2026-11-24');
    expect(movementRowText).toContain('Natureza');
    expect(movementRowText).toContain('Efetivado');
    expect(rendered.querySelectorAll('#movement-results-table tbody tr')).toHaveLength(1);
    expect(rendered.querySelectorAll('table')).toHaveLength(1);
    // A decisão mantém os dados individuais visíveis sem criar qualquer apresentação agregada.
    expect(movementRowText).toContain('Compra de teste sintético');
    expect(movementRowText).toContain('data original textual de origem');
    expect(rendered.querySelector('#movement-results-table thead')?.textContent).toContain(
      'Valor individual',
    );
    expect(movementRowText).not.toMatch(/\b(?:soma|média|total monetário|gastos totais)\b/i);
    expect(rendered.querySelectorAll('canvas, svg')).toHaveLength(0);
  });

  // Falhas de leitura, avaliação e escrita são sanitizadas, com retry explícito e snapshot anterior preservado.
  it('recupera a carga, mantém candidatos após erro de avaliação e não confirma escrita recusada', () => {
    const page = openPage();
    backend
      .expectOne(CARDS_URL)
      .flush([{ id: CARD_ID, name: 'Cartão principal', lastFour: '1234', currencyCode: 'BRL' }]);
    backend.expectOne(CATEGORIES_URL).flush([
      { id: CATEGORY_ID, name: 'Pessoal', kind: 'personal' },
      { id: null, name: 'Sem categoria', kind: 'unassigned' },
    ]);
    backend
      .expectOne(RECURRENCE_CANDIDATES_URL)
      .flush(
        { detail: 'synthetic-private-error' },
        { status: 503, statusText: 'Service Unavailable' },
      );
    expectTransactionRequest().flush(pageResponse([movement()]));
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    expect(rendered.textContent).toContain('A API está temporariamente indisponível.');
    expect(rendered.textContent).not.toContain('synthetic-private-error');
    rendered.querySelector<HTMLButtonElement>('#retry-recurrence-candidates')?.click();
    const retryRequest = backend.expectOne(RECURRENCE_CANDIDATES_URL);
    expect(retryRequest.request.method).toBe('GET');
    retryRequest.flush([recurrenceCandidate()]);
    page.detectChanges();
    expect(rendered.textContent).toContain('Sugestão: possível recorrência');

    rendered
      .querySelector<HTMLButtonElement>('button[aria-describedby="recurrence-review-help"]')
      ?.click();
    const evaluationRequest = backend.expectOne(RECURRENCE_EVALUATE_URL);
    expect(evaluationRequest.request.method).toBe('POST');
    evaluationRequest.flush(
      { detail: 'synthetic-evaluation-error' },
      { status: 503, statusText: 'Service Unavailable' },
    );
    page.detectChanges();
    expect(rendered.textContent).toContain(
      'As sugestões anteriores, se presentes, não foram substituídas.',
    );
    expect(rendered.textContent).not.toContain('synthetic-evaluation-error');
    expect(rendered.textContent).toContain('Sugestão: possível recorrência');

    setControlValue(rendered, `#recurrence-decision-${RECURRENCE_CANDIDATE_ID}`, 'Subscription');
    page.detectChanges();
    rendered
      .querySelector<HTMLButtonElement>(
        `button[aria-describedby="recurrence-candidate-title-${RECURRENCE_CANDIDATE_ID}"]`,
      )
      ?.click();
    backend
      .expectOne(`${RECURRENCE_CANDIDATES_URL}/${RECURRENCE_CANDIDATE_ID}/decision`)
      .flush({ detail: 'synthetic-decision-error' }, { status: 404, statusText: 'Not Found' });
    page.detectChanges();

    expect(rendered.textContent).toContain(
      'O candidato não está mais disponível. Recarregue as sugestões.',
    );
    expect(rendered.textContent).not.toContain('synthetic-decision-error');
    expect(rendered.textContent).toContain('Ainda sem decisão do titular.');
  });

  // Os filtros da tela chegam juntos; uma página vazia com contagem positiva não vira conjunto vazio.
  it('aplica filtros combinados e distingue página vazia de filtro sem movimentos', async () => {
    const page = openPage();
    flushFilterOptions();
    expectTransactionRequest().flush(pageResponse([movement()], { filteredCount: 31 }));
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    setControlValue(rendered, '#movement-card-filter', CARD_ID);
    expect(rendered.querySelector<HTMLSelectElement>('#movement-card-filter')?.value).toBe(CARD_ID);
    setControlValue(rendered, '#movement-category-filter', CATEGORY_ID);
    expect(rendered.querySelector<HTMLSelectElement>('#movement-category-filter')?.value).toBe(
      CATEGORY_ID,
    );
    setControlValue(rendered, '#movement-situation-filter', 'Pending');
    setControlValue(rendered, '#movement-from-filter', '2026-11-01');
    setControlValue(rendered, '#movement-to-filter', '2026-12-01');
    setControlValue(rendered, '#movement-search-filter', 'café 20%_literal');
    page.detectChanges();
    await page.whenStable();
    page.detectChanges();
    expect(page.componentInstance.draft().cardId).toBe(CARD_ID);
    expect(page.componentInstance.draft().categoryId).toBe(CATEGORY_ID);
    rendered.querySelector<HTMLButtonElement>('button[type="submit"]')?.click();

    const filteredRequest = expectTransactionRequest();
    expect(filteredRequest.request.method).toBe('GET');
    expect(filteredRequest.request.params.get('cardId')).toBe(CARD_ID);
    expect(filteredRequest.request.params.get('categoryId')).toBe(CATEGORY_ID);
    expect(filteredRequest.request.params.get('situation')).toBe('Pending');
    expect(filteredRequest.request.params.get('from')).toBe('2026-11-01');
    expect(filteredRequest.request.params.get('toExclusive')).toBe('2026-12-01');
    expect(filteredRequest.request.params.get('search')).toBe('café 20%_literal');
    expect(filteredRequest.request.params.get('page')).toBe('1');
    filteredRequest.flush(
      pageResponse([movement({ situation: 'Pending' })], { filteredCount: 31 }),
    );
    page.detectChanges();

    rendered.querySelector<HTMLButtonElement>('button[aria-label="Próxima página"]')?.click();
    const nextPageRequest = expectTransactionRequest();
    expect(nextPageRequest.request.params.get('page')).toBe('2');
    expect(nextPageRequest.request.params.get('categoryId')).toBe(CATEGORY_ID);
    nextPageRequest.flush(pageResponse([], { page: 2, filteredCount: 31 }));
    page.detectChanges();

    expect(rendered.textContent).toContain('Nenhum movimento nesta página');
    expect(rendered.textContent).toContain('conjunto filtrado contém 31 movimentos');
    expect(rendered.textContent).not.toContain('Nenhum movimento para esta consulta');
    expect(
      rendered.querySelector('button[aria-label="Página anterior"]')?.hasAttribute('disabled'),
    ).toBe(false);
  });

  // O botão exporta filtros aplicados da terceira página, preserva foco e descarta o rascunho atual.
  it('baixa a seleção aplicada da página posterior sem enviar rascunho ou paginação', async () => {
    const page = openPage();
    flushFilterOptions();
    expectTransactionRequest().flush(pageResponse([movement()], { filteredCount: 51 }));
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    setControlValue(rendered, '#movement-search-filter', 'termo aplicado');
    rendered.querySelector<HTMLButtonElement>('button[type="submit"]')?.click();
    expectTransactionRequest().flush(pageResponse([movement()], { filteredCount: 51 }));
    page.detectChanges();
    rendered.querySelector<HTMLButtonElement>('button[aria-label="Próxima página"]')?.click();
    expectTransactionRequest().flush(pageResponse([movement()], { page: 2, filteredCount: 51 }));
    page.detectChanges();
    rendered.querySelector<HTMLButtonElement>('button[aria-label="Próxima página"]')?.click();
    expectTransactionRequest().flush(pageResponse([movement()], { page: 3, filteredCount: 51 }));
    page.detectChanges();
    setControlValue(rendered, '#movement-search-filter', 'rascunho não aplicado');

    const { createObjectUrl, revokeObjectUrl } = stubObjectUrlApi();
    const anchorClick = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {});
    const downloadButton = rendered.querySelector<HTMLButtonElement>('#export-transactions-csv')!;
    downloadButton.focus();
    downloadButton.click();
    page.detectChanges();

    expect(document.activeElement).toBe(downloadButton);
    expect(downloadButton.getAttribute('aria-busy')).toBe('true');
    expect(rendered.querySelector('[role="status"]')?.textContent).toContain('Preparando o CSV');
    const exportRequest = backend.expectOne((request) => request.url === TRANSACTION_EXPORT_URL);
    expect(exportRequest.request.method).toBe('GET');
    expect(exportRequest.request.headers.get('Authorization')).toBe(
      'Bearer synthetic-transaction-page-token',
    );
    expect(exportRequest.request.params.keys()).toEqual(['search']);
    expect(exportRequest.request.params.get('search')).toBe('termo aplicado');
    expect(exportRequest.request.params.has('page')).toBe(false);
    expect(exportRequest.request.params.has('pageSize')).toBe(false);
    const csv = emptyCsvResponse();
    exportRequest.flush(csv, { headers: { 'Content-Type': 'text/csv; charset=utf-8' } });
    await page.whenStable();
    page.detectChanges();

    expect(createObjectUrl).toHaveBeenCalledWith(csv);
    expect(revokeObjectUrl).toHaveBeenCalledWith('blob:synthetic-transaction-export');
    expect(anchorClick).toHaveBeenCalledOnce();
    expect(rendered.querySelector('a[download="movimentos.csv"]')).toBeNull();
    expect(document.activeElement).toBe(downloadButton);
    expect(rendered.querySelector('[role="status"]')?.textContent).toContain(
      'Download de movimentos.csv iniciado',
    );
  });

  // A lista vazia ainda permite baixar o cabeçalho; erro e nova tentativa expõem somente estados fixos.
  it('permite seleção vazia e repete apenas o GET após falha', async () => {
    const page = openPage();
    flushFilterOptions();
    expectTransactionRequest().flush(pageResponse([], { filteredCount: 0 }));
    page.detectChanges();
    const rendered = page.nativeElement as HTMLElement;
    const { createObjectUrl } = stubObjectUrlApi();
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {});

    rendered.querySelector<HTMLButtonElement>('#export-transactions-csv')?.click();
    const failedRequest = backend.expectOne((request) => request.url === TRANSACTION_EXPORT_URL);
    expect(failedRequest.request.params.keys()).toEqual([]);
    failedRequest.flush(new Blob(['private-error-body']), {
      status: 503,
      statusText: 'Service Unavailable',
    });
    page.detectChanges();

    expect(rendered.querySelector('[role="alert"]')?.textContent).toContain(
      'temporariamente indisponível',
    );
    expect(rendered.textContent).not.toContain('private-error-body');
    expect(createObjectUrl).not.toHaveBeenCalled();
    expect(rendered.textContent).toContain('não confirma ausência de movimentos na origem');

    rendered.querySelector<HTMLButtonElement>('#export-transactions-csv')?.click();
    const retryRequest = backend.expectOne((request) => request.url === TRANSACTION_EXPORT_URL);
    expect(retryRequest.request.method).toBe('GET');
    expect(retryRequest.request.params.keys()).toEqual([]);
    const csv = emptyCsvResponse();
    retryRequest.flush(csv, { headers: { 'Content-Type': 'text/csv; charset=utf-8' } });
    await page.whenStable();
    page.detectChanges();

    expect(createObjectUrl).toHaveBeenCalledOnce();
    expect(await (createObjectUrl.mock.calls[0][0] as Blob).text()).toContain(
      'descricao;dataOriginal;dataTecnica;valor;moeda;natureza;situacao;categoria;observacao',
    );
    expect(rendered.querySelector('[role="alert"]')).toBeNull();
    expect(rendered.querySelector('[role="status"]')?.textContent).toContain(
      'Download de movimentos.csv',
    );
  });

  // A saída da rota cancela o transporte pendente antes de qualquer URL ou download ser criado.
  it('cancela exportação pendente ao sair da rota', () => {
    const page = openPage();
    flushFilterOptions();
    expectTransactionRequest().flush(pageResponse());
    page.detectChanges();
    (page.nativeElement as HTMLElement)
      .querySelector<HTMLButtonElement>('#export-transactions-csv')
      ?.click();
    const pendingExport = backend.expectOne((request) => request.url === TRANSACTION_EXPORT_URL);

    page.destroy();
    fixture = undefined;

    expect(pendingExport.cancelled).toBe(true);
    backend.expectNone((request) => request.url === TRANSACTION_EXPORT_URL);
  });

  // Uma falha de rede identifica a resposta anterior; retry é acionado somente após ação explícita.
  it('mostra falha transitória, resposta anterior e recuperação somente por GET', () => {
    const page = openPage();
    flushFilterOptions();
    expectTransactionRequest().flush(pageResponse([movement()], { filteredCount: 1 }));
    page.detectChanges();

    (page.nativeElement as HTMLElement)
      .querySelector<HTMLButtonElement>('button[type="submit"]')
      ?.click();
    expectTransactionRequest().error(new ProgressEvent('error'));
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    expect(rendered.textContent).toContain('Não foi possível conectar à API');
    expect(rendered.textContent).toContain('resposta confirmada anterior');
    expect(rendered.querySelectorAll('#movement-results-table tbody tr')).toHaveLength(1);
    backend.expectNone((request) => request.url === TRANSACTIONS_URL);

    rendered
      .querySelector<HTMLButtonElement>('button[aria-label="Tentar consulta novamente"]')
      ?.click();
    const retryRequest = expectTransactionRequest();
    expect(retryRequest.request.method).toBe('GET');
    retryRequest.flush(pageResponse([], { filteredCount: 0 }));
    page.detectChanges();

    expect(rendered.querySelectorAll('#movement-results-table tbody tr')).toHaveLength(0);
    expect(rendered.textContent).toContain('Nenhum movimento para esta consulta');
    expect(rendered.textContent).toContain('Cobertura desconhecida');
    expect(rendered.textContent).toContain('não confirma ausência de movimentos na origem');
  });

  // Categoria nova só entra nas opções após 201; a associação é confirmada por PATCH e nova leitura.
  it('cria categoria pessoal e aplica a opção confirmada sem recarregar a rota', () => {
    const page = openPage();
    flushFilterOptions();
    expectTransactionRequest().flush(pageResponse([movement({ note: 'Nota preservada' })]));
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    setControlValue(rendered, '#personal-category-name', 'Viagens');
    rendered
      .querySelector<HTMLFormElement>('#personal-category-form')
      ?.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));

    const createRequest = backend.expectOne(CATEGORIES_URL);
    expect(createRequest.request.method).toBe('POST');
    expect(createRequest.request.body).toEqual({ name: 'Viagens' });
    createRequest.flush(
      { id: CREATED_CATEGORY_ID, name: 'Viagens', kind: 'personal' },
      { status: 201, statusText: 'Created' },
    );
    page.detectChanges();

    const editor = rendered.querySelector<HTMLSelectElement>('[data-category-editor]');
    expect(
      page.componentInstance
        .categoryOptions()
        .some((category) => category.id === CREATED_CATEGORY_ID),
    ).toBe(true);
    expect(Array.from(editor?.options ?? []).map((option) => option.textContent?.trim())).toContain(
      'Viagens',
    );
    expect(Array.from(editor?.options ?? []).map((option) => option.textContent?.trim())).toContain(
      'Sem categoria',
    );
    expect(page.componentInstance.categoryCreationStatus()).toBe('saved');

    setControlValue(rendered, `#movement-category-editor-${MOVEMENT_ID}`, CREATED_CATEGORY_ID);
    page.detectChanges();
    rendered.querySelector<HTMLButtonElement>(`#save-movement-category-${MOVEMENT_ID}`)?.click();
    const patchRequest = backend.expectOne(`${TRANSACTIONS_URL}/${MOVEMENT_ID}/annotation`);
    expect(patchRequest.request.method).toBe('PATCH');
    expect(patchRequest.request.body).toEqual({ categoryId: CREATED_CATEGORY_ID });
    patchRequest.flush(
      { categoryId: CREATED_CATEGORY_ID, note: 'Nota preservada' },
      { status: 200, statusText: 'OK' },
    );
    page.detectChanges();

    expect(rendered.textContent).toContain('Categoria salva; atualizando movimentos e contagens.');
    const rereadRequest = expectTransactionRequest();
    expect(rereadRequest.request.method).toBe('GET');
    rereadRequest.flush(
      pageResponse([movement({ categoryId: CREATED_CATEGORY_ID, note: 'Nota preservada' })]),
    );
    page.detectChanges();

    expect(rendered.querySelector<HTMLSelectElement>('[data-category-editor]')?.value).toBe(
      CREATED_CATEGORY_ID,
    );
    expect(rendered.textContent).toContain('Categoria confirmada');
    expect(page.componentInstance.categoryLabel(CREATED_CATEGORY_ID)).toBe('Viagens');
    expect(rendered.textContent).toContain('Nota preservada');
  });

  // Reproduz respostas fora de ordem e confere a seleção nativa sem permitir PATCH implícito.
  it.each([
    {
      title: 'categoria Saúde',
      categoryId: HEALTH_CATEGORY_ID,
      preLoadLabel: 'Categoria não disponível',
      confirmedLabel: 'Saúde',
      selectedValue: HEALTH_CATEGORY_ID,
      selectedText: 'Saúde',
      selectedIndex: 2,
    },
    {
      title: 'categoria nula',
      categoryId: null,
      preLoadLabel: 'Sem categoria',
      confirmedLabel: 'Sem categoria',
      selectedValue: '__virtual_null_category__',
      selectedText: 'Sem categoria',
      selectedIndex: 3,
    },
    {
      title: 'categoria ausente do catálogo',
      categoryId: MISSING_CATEGORY_ID,
      preLoadLabel: 'Categoria não disponível',
      confirmedLabel: 'Categoria não disponível',
      selectedValue: '',
      selectedText: 'Categoria não disponível',
      selectedIndex: 0,
    },
  ])('mantém $title quando GET de movimentos precede o catálogo', (scenario) => {
    const page = openPage();
    backend
      .expectOne(CARDS_URL)
      .flush([{ id: CARD_ID, name: 'Cartão principal', lastFour: '1234', currencyCode: 'BRL' }]);
    const categoriesRequest = backend.expectOne(CATEGORIES_URL);
    backend.expectOne(RECURRENCE_CANDIDATES_URL).flush([]);
    expectTransactionRequest().flush(pageResponse([movement({ categoryId: scenario.categoryId })]));
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    let editor = rendered.querySelector<HTMLSelectElement>('[data-category-editor]');
    expect(editor?.disabled).toBe(true);
    expect(rendered.textContent).toContain(scenario.preLoadLabel);

    categoriesRequest.flush([
      { id: FOOD_CATEGORY_ID, name: 'Alimentação', kind: 'system' },
      { id: HEALTH_CATEGORY_ID, name: 'Saúde', kind: 'system' },
      { id: null, name: 'Sem categoria', kind: 'unassigned' },
    ]);
    page.detectChanges();

    editor = rendered.querySelector<HTMLSelectElement>('[data-category-editor]');
    expect(editor?.value).toBe(scenario.selectedValue);
    expect(editor?.selectedIndex).toBe(scenario.selectedIndex);
    expect(editor?.selectedOptions[0]?.textContent?.trim()).toBe(scenario.selectedText);
    expect(rendered.textContent).toContain(scenario.confirmedLabel);
    backend.expectNone(
      (request) => request.method === 'PATCH' && request.url.endsWith('/annotation'),
    );
  });

  // Categoria, anotação e filtros têm rascunhos próprios e só uma confirmação explícita envia PATCH.
  it('preserva categoria confirmada e rascunhos diante de erro e falha de releitura', () => {
    const page = openPage();
    backend
      .expectOne(CARDS_URL)
      .flush([{ id: CARD_ID, name: 'Cartão principal', lastFour: '1234', currencyCode: 'BRL' }]);
    backend.expectOne(CATEGORIES_URL).flush([
      { id: FOOD_CATEGORY_ID, name: 'Alimentação', kind: 'system' },
      { id: HEALTH_CATEGORY_ID, name: 'Saúde', kind: 'system' },
      { id: null, name: 'Sem categoria', kind: 'unassigned' },
    ]);
    backend.expectOne(RECURRENCE_CANDIDATES_URL).flush([]);
    expectTransactionRequest().flush(
      pageResponse([movement({ categoryId: HEALTH_CATEGORY_ID, note: 'Observação confirmada' })]),
    );
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    setControlValue(rendered, '#movement-search-filter', 'filtro aplicado');
    rendered.querySelector<HTMLButtonElement>('button[type="submit"]')?.click();
    const appliedFilterRequest = expectTransactionRequest();
    expect(appliedFilterRequest.request.params.get('search')).toBe('filtro aplicado');
    appliedFilterRequest.flush(
      pageResponse([movement({ categoryId: HEALTH_CATEGORY_ID, note: 'Observação confirmada' })]),
    );
    page.detectChanges();

    setControlValue(rendered, '#movement-search-filter', 'rascunho de filtro');
    setControlValue(rendered, `#movement-note-editor-${MOVEMENT_ID}`, 'Rascunho de observação');
    setControlValue(rendered, `#movement-category-editor-${MOVEMENT_ID}`, FOOD_CATEGORY_ID);
    page.detectChanges();

    const editor = rendered.querySelector<HTMLSelectElement>(
      `#movement-category-editor-${MOVEMENT_ID}`,
    );
    expect(rendered.textContent).toContain('Categoria confirmadaSaúde');
    expect(editor?.value).toBe(FOOD_CATEGORY_ID);
    expect(rendered.querySelector('dd.whitespace-pre-wrap')?.textContent).toContain(
      'Observação confirmada',
    );
    expect(
      rendered.querySelector<HTMLTextAreaElement>(`#movement-note-editor-${MOVEMENT_ID}`)?.value,
    ).toBe('Rascunho de observação');
    expect(page.componentInstance.draft().search).toBe('rascunho de filtro');
    backend.expectNone(
      (request) => request.method === 'PATCH' && request.url.endsWith('/annotation'),
    );

    rendered.querySelector<HTMLButtonElement>(`#save-movement-category-${MOVEMENT_ID}`)?.click();
    const rejectedPatch = backend.expectOne(`${TRANSACTIONS_URL}/${MOVEMENT_ID}/annotation`);
    expect(rejectedPatch.request.method).toBe('PATCH');
    expect(rejectedPatch.request.body).toEqual({ categoryId: FOOD_CATEGORY_ID });
    rejectedPatch.flush(
      { detail: 'synthetic-private-error' },
      { status: 409, statusText: 'Conflict' },
    );
    page.detectChanges();

    expect(rendered.textContent).toContain('A categoria mudou ou não está mais disponível.');
    expect(rendered.textContent).not.toContain('synthetic-private-error');
    expect(rendered.textContent).toContain('Categoria confirmadaSaúde');
    expect(editor?.value).toBe(FOOD_CATEGORY_ID);
    expect(page.componentInstance.draft().search).toBe('rascunho de filtro');
    backend.expectNone((request) => request.url === TRANSACTIONS_URL);

    rendered.querySelector<HTMLButtonElement>(`#save-movement-category-${MOVEMENT_ID}`)?.click();
    const confirmedPatch = backend.expectOne(`${TRANSACTIONS_URL}/${MOVEMENT_ID}/annotation`);
    expect(confirmedPatch.request.body).toEqual({ categoryId: FOOD_CATEGORY_ID });
    confirmedPatch.flush(
      { categoryId: FOOD_CATEGORY_ID, note: 'Observação confirmada' },
      { status: 200, statusText: 'OK' },
    );
    page.detectChanges();

    const failedReread = expectTransactionRequest();
    expect(failedReread.request.method).toBe('GET');
    expect(failedReread.request.params.get('search')).toBe('filtro aplicado');
    failedReread.flush(
      { detail: 'synthetic-read-error' },
      { status: 503, statusText: 'Service Unavailable' },
    );
    page.detectChanges();

    expect(rendered.textContent).toContain('Categoria confirmadaAlimentação');
    expect(rendered.textContent).toContain(
      'Categoria salva; a leitura falhou e os dados visíveis são anteriores.',
    );
    expect(rendered.textContent).toContain('Observação confirmada');
    expect(rendered.textContent).not.toContain('synthetic-read-error');
    expect(editor?.value).toBe(FOOD_CATEGORY_ID);
    expect(
      rendered.querySelector<HTMLTextAreaElement>(`#movement-note-editor-${MOVEMENT_ID}`)?.value,
    ).toBe('Rascunho de observação');
    expect(page.componentInstance.draft().search).toBe('rascunho de filtro');
    backend.expectNone(
      (request) => request.method === 'PATCH' && request.url.endsWith('/annotation'),
    );
  });

  // Cada código publicado recebe rótulo fixo; valores externos desconhecidos nunca são refletidos.
  it.each(reasonLabelCases)('rotula $code como texto seguro na lista', (scenario) => {
    const page = openPage();
    flushFilterOptions();
    expectTransactionRequest().flush(pageResponse([movement({ [scenario.field]: scenario.code })]));
    page.detectChanges();

    const row = (page.nativeElement as HTMLElement).querySelector(
      '#movement-results-table tbody tr',
    );
    expect(row?.textContent).toContain(scenario.label);
    expect(row?.textContent).not.toContain(scenario.code);
  });

  // Conflito de nome é distinto de rejeição geral; nenhum erro adiciona opção não confirmada ao catálogo.
  it.each([
    { status: 400, statusText: 'Bad Request', expectedMessage: 'A API recusou a criação' },
    { status: 409, statusText: 'Conflict', expectedMessage: 'Já existe uma categoria' },
  ])(
    'não apresenta categoria não confirmada após resposta $status',
    ({ status, statusText, expectedMessage }) => {
      const page = openPage();
      flushFilterOptions();
      expectTransactionRequest().flush(pageResponse([movement()]));
      page.detectChanges();

      const rendered = page.nativeElement as HTMLElement;
      setControlValue(rendered, '#personal-category-name', 'Viagens');
      rendered
        .querySelector<HTMLFormElement>('#personal-category-form')
        ?.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
      backend
        .expectOne(CATEGORIES_URL)
        .flush(
          { detail: 'synthetic-private-error', traceId: 'synthetic-private-trace' },
          { status, statusText },
        );
      page.detectChanges();

      const editor = rendered.querySelector<HTMLSelectElement>('[data-category-editor]');
      expect(rendered.textContent).toContain(expectedMessage);
      expect(rendered.textContent).not.toContain('synthetic-private-error');
      expect(
        Array.from(editor?.options ?? []).map((option) => option.textContent?.trim()),
      ).not.toContain('Viagens');
      expect(
        page.componentInstance.categoryOptions().some((category) => category.name === 'Viagens'),
      ).toBe(false);
    },
  );

  // Falha de catálogo não fabrica “Sem categoria” nem habilita edição com opções que não foram recebidas.
  it('não cria opções virtuais quando o catálogo de categorias está indisponível', () => {
    const page = openPage();
    backend
      .expectOne(CARDS_URL)
      .flush([{ id: CARD_ID, name: 'Cartão principal', lastFour: '1234', currencyCode: 'BRL' }]);
    backend
      .expectOne(CATEGORIES_URL)
      .flush(
        { detail: 'synthetic-private-error' },
        { status: 503, statusText: 'Service Unavailable' },
      );
    backend.expectOne(RECURRENCE_CANDIDATES_URL).flush([]);
    expectTransactionRequest().flush(pageResponse([movement()]));
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    const editor = rendered.querySelector<HTMLSelectElement>('[data-category-editor]');
    expect(page.componentInstance.categoriesStatus()).toBe('error');
    expect(page.componentInstance.categoryOptions()).toEqual([]);
    expect(
      Array.from(editor?.options ?? []).map((option) => option.textContent?.trim()),
    ).not.toContain('Sem categoria');
    expect(editor?.disabled).toBe(true);
    expect(rendered.textContent).toContain(
      'Não foi possível carregar todas as opções. Ainda é possível consultar sem elas.',
    );
  });

  // O PATCH de observação envia somente o campo editado, aceita 500 caracteres e relê fatos atuais.
  it('salva observação de até 500 caracteres e mostra os fatos retornados na releitura', () => {
    const page = openPage();
    flushFilterOptions();
    expectTransactionRequest().flush(
      pageResponse([
        movement({
          description: 'Descrição anterior',
          note: 'Nota anterior',
          categoryId: CATEGORY_ID,
        }),
      ]),
    );
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    const note = 'T'.repeat(500);
    expect(note.length).toBe(500);
    setControlValue(rendered, `#movement-note-editor-${MOVEMENT_ID}`, note);
    page.detectChanges();
    expect(
      rendered.querySelector<HTMLTextAreaElement>(`#movement-note-editor-${MOVEMENT_ID}`)
        ?.maxLength,
    ).toBe(500);
    expect(
      rendered.querySelector<HTMLButtonElement>(`#save-movement-note-${MOVEMENT_ID}`)?.disabled,
    ).toBe(false);

    rendered.querySelector<HTMLButtonElement>(`#save-movement-note-${MOVEMENT_ID}`)?.click();
    const patchRequest = backend.expectOne(`${TRANSACTIONS_URL}/${MOVEMENT_ID}/annotation`);
    expect(patchRequest.request.method).toBe('PATCH');
    expect(patchRequest.request.body).toEqual({ note });
    expect(Object.keys(patchRequest.request.body)).toEqual(['note']);
    patchRequest.flush({ categoryId: CATEGORY_ID, note }, { status: 200, statusText: 'OK' });
    page.detectChanges();

    expect(rendered.textContent).toContain('Observação salva; atualizando movimentos e contagens.');
    const rereadRequest = expectTransactionRequest();
    rereadRequest.flush(
      pageResponse([
        movement({
          description: 'Descrição de origem atualizada',
          amount: 21.5,
          originalDate: 'data original atualizada',
          categoryId: CATEGORY_ID,
          note,
        }),
      ]),
    );
    page.detectChanges();

    expect(rendered.textContent).toContain('Descrição de origem atualizada');
    expect(rendered.textContent).toContain('data original atualizada');
    expect(rendered.textContent).toContain(note);
    expect(rendered.textContent).toContain('Pessoal');
  });

  // Campo vazio limpa a observação por null explícito e preserva a categoria retornada pela API.
  it('limpa observação sem enviar nem modificar a categoria', () => {
    const page = openPage();
    flushFilterOptions();
    expectTransactionRequest().flush(
      pageResponse([movement({ categoryId: CATEGORY_ID, note: 'Nota para limpar' })]),
    );
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    setControlValue(rendered, `#movement-note-editor-${MOVEMENT_ID}`, '');
    page.detectChanges();
    rendered.querySelector<HTMLButtonElement>(`#save-movement-note-${MOVEMENT_ID}`)?.click();

    const patchRequest = backend.expectOne(`${TRANSACTIONS_URL}/${MOVEMENT_ID}/annotation`);
    expect(patchRequest.request.body).toEqual({ note: null });
    patchRequest.flush({ categoryId: CATEGORY_ID, note: null }, { status: 200, statusText: 'OK' });
    const rereadRequest = expectTransactionRequest();
    rereadRequest.flush(pageResponse([movement({ categoryId: CATEGORY_ID, note: null })]));
    page.detectChanges();

    expect(
      rendered.querySelector<HTMLTextAreaElement>(`#movement-note-editor-${MOVEMENT_ID}`)?.value,
    ).toBe('');
    expect(rendered.textContent).toContain('Sem observação');
    expect(rendered.textContent).toContain('Pessoal');
    expect(patchRequest.request.body).not.toHaveProperty('categoryId');
  });

  // Uma alteração que remove o movimento do filtro conserva o filtro aplicado e usa nova contagem da API.
  it('reconsulta o filtro e distingue lista vazia após remover a categoria', () => {
    const page = openPage();
    flushFilterOptions();
    expectTransactionRequest().flush(pageResponse([movement({ categoryId: CATEGORY_ID })]));
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    setControlValue(rendered, '#movement-category-filter', CATEGORY_ID);
    rendered.querySelector<HTMLButtonElement>('button[type="submit"]')?.click();
    const filteredRequest = expectTransactionRequest();
    expect(filteredRequest.request.params.get('categoryId')).toBe(CATEGORY_ID);
    filteredRequest.flush(pageResponse([movement({ categoryId: CATEGORY_ID })]));
    page.detectChanges();

    setControlValue(rendered, `[data-category-editor]`, page.componentInstance.noCategorySelection);
    page.detectChanges();
    rendered.querySelector<HTMLButtonElement>(`#save-movement-category-${MOVEMENT_ID}`)?.click();
    const patchRequest = backend.expectOne(`${TRANSACTIONS_URL}/${MOVEMENT_ID}/annotation`);
    expect(patchRequest.request.body).toEqual({ categoryId: null });
    patchRequest.flush({ categoryId: null, note: null }, { status: 200, statusText: 'OK' });

    const rereadRequest = expectTransactionRequest();
    expect(rereadRequest.request.params.get('categoryId')).toBe(CATEGORY_ID);
    rereadRequest.flush(pageResponse([], { filteredCount: 0 }));
    page.detectChanges();

    expect(rendered.querySelectorAll('#movement-results-table tbody tr')).toHaveLength(0);
    expect(rendered.textContent).toContain('Nenhum movimento para esta consulta');
    expect(rendered.textContent).toContain('0 movimentos no conjunto filtrado');
  });

  // Erro 404 preserva a anotação apresentada e não ecoa corpo remoto nem marca o rascunho como salvo.
  it('mantém a anotação anterior quando o PATCH é recusado com 404', () => {
    const page = openPage();
    flushFilterOptions();
    expectTransactionRequest().flush(pageResponse([movement({ note: 'Nota persistida' })]));
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    setControlValue(rendered, `#movement-note-editor-${MOVEMENT_ID}`, 'Nota não confirmada');
    page.detectChanges();
    rendered.querySelector<HTMLButtonElement>(`#save-movement-note-${MOVEMENT_ID}`)?.click();
    backend
      .expectOne(`${TRANSACTIONS_URL}/${MOVEMENT_ID}/annotation`)
      .flush({ detail: 'synthetic-private-error' }, { status: 404, statusText: 'Not Found' });
    page.detectChanges();

    expect(rendered.textContent).toContain('O recurso necessário não está mais disponível');
    expect(rendered.textContent).not.toContain('synthetic-private-error');
    expect(rendered.querySelector('dd.whitespace-pre-wrap')?.textContent).toContain(
      'Nota persistida',
    );
    expect(
      rendered.querySelector<HTMLTextAreaElement>(`#movement-note-editor-${MOVEMENT_ID}`)?.value,
    ).toBe('Nota não confirmada');
    backend.expectNone((request) => request.url === TRANSACTIONS_URL);
  });

  // A validação local impede PATCHs acima do limite mesmo quando o evento é produzido fora do navegador.
  it('recusa rascunho de observação acima de 500 caracteres antes do PATCH', () => {
    const page = openPage();
    flushFilterOptions();
    expectTransactionRequest().flush(pageResponse([movement()]));
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    setControlValue(rendered, `#movement-note-editor-${MOVEMENT_ID}`, 'x'.repeat(501));
    page.detectChanges();

    expect(
      rendered.querySelector<HTMLButtonElement>(`#save-movement-note-${MOVEMENT_ID}`)?.disabled,
    ).toBe(true);
    expect(rendered.textContent).toContain('A observação deve ter no máximo 500 caracteres');
    backend.expectNone((request) => request.url.endsWith('/annotation'));
  });

  // Opções privadas e movimentos ficam invisíveis assim que a geração local termina.
  it('redige snapshots de cartões, categorias e movimentos no logout', () => {
    const page = openPage();
    flushFilterOptions([recurrenceCandidate()]);
    expectTransactionRequest().flush(pageResponse());
    const session = TestBed.inject(SessionService);
    const generation = session.currentSession()!.generation;
    expect(page.componentInstance.recurrence().candidates).toHaveLength(1);

    session.endSessionForGeneration(generation);

    expect(page.componentInstance.cardOptions()).toEqual([]);
    expect(page.componentInstance.categoryOptions()).toEqual([]);
    expect(page.componentInstance.state().snapshot).toBeNull();
    expect(page.componentInstance.recurrence().candidates).toEqual([]);
  });

  // Uma sessão nova cancela leituras/escritas pendentes e nunca herda candidatos privados anteriores.
  it('descarta respostas de recorrência pendentes quando muda a geração da sessão', () => {
    const page = openPage();
    backend
      .expectOne(CARDS_URL)
      .flush([{ id: CARD_ID, name: 'Cartão principal', lastFour: '1234', currencyCode: 'BRL' }]);
    backend.expectOne(CATEGORIES_URL).flush([
      { id: CATEGORY_ID, name: 'Pessoal', kind: 'personal' },
      { id: null, name: 'Sem categoria', kind: 'unassigned' },
    ]);
    const staleRequest = backend.expectOne(RECURRENCE_CANDIDATES_URL);
    expectTransactionRequest().flush(pageResponse([movement()]));

    const session = TestBed.inject(SessionService);
    session.startSession({
      accessToken: 'synthetic-second-session-token',
      tokenType: 'Bearer',
      expiresIn: 1800,
      expiresAtUtc: new Date(Date.now() + 30 * 60 * 1000).toISOString(),
    });
    expect(page.componentInstance.recurrence().candidates).toEqual([]);
    page.detectChanges();

    expect(staleRequest.cancelled).toBe(true);
    backend
      .expectOne(CARDS_URL)
      .flush([
        { id: CARD_ID, name: 'Cartão da nova sessão', lastFour: '9876', currencyCode: 'BRL' },
      ]);
    backend.expectOne(CATEGORIES_URL).flush([
      { id: CATEGORY_ID, name: 'Pessoal', kind: 'personal' },
      { id: null, name: 'Sem categoria', kind: 'unassigned' },
    ]);
    const currentRequest = backend.expectOne(RECURRENCE_CANDIDATES_URL);
    expect(currentRequest.request.headers.get('Authorization')).toBe(
      'Bearer synthetic-second-session-token',
    );
    currentRequest.flush([recurrenceCandidate({ candidateId: SECOND_MOVEMENT_ID })]);
    page.detectChanges();

    expect(
      page.componentInstance.recurrence().candidates.map((review) => review.candidate.candidateId),
    ).toEqual([SECOND_MOVEMENT_ID]);
    expect(page.componentInstance.recurrence().generation).toBe(
      session.currentSession()?.generation,
    );

    page.componentInstance.updateRecurrenceDecision(SECOND_MOVEMENT_ID, {
      target: { value: 'Rejected' },
    } as unknown as Event);
    page.componentInstance.saveRecurrenceDecision(SECOND_MOVEMENT_ID);
    const staleDecisionRequest = backend.expectOne(
      `${RECURRENCE_CANDIDATES_URL}/${SECOND_MOVEMENT_ID}/decision`,
    );
    session.startSession({
      accessToken: 'synthetic-third-session-token',
      tokenType: 'Bearer',
      expiresIn: 1800,
      expiresAtUtc: new Date(Date.now() + 30 * 60 * 1000).toISOString(),
    });
    expect(page.componentInstance.recurrence().candidates).toEqual([]);
    page.detectChanges();

    expect(staleDecisionRequest.cancelled).toBe(true);
    backend
      .expectOne(CARDS_URL)
      .flush([
        { id: CARD_ID, name: 'Cartão da terceira sessão', lastFour: '5678', currencyCode: 'BRL' },
      ]);
    backend.expectOne(CATEGORIES_URL).flush([
      { id: CATEGORY_ID, name: 'Pessoal', kind: 'personal' },
      { id: null, name: 'Sem categoria', kind: 'unassigned' },
    ]);
    backend.expectOne(RECURRENCE_CANDIDATES_URL).flush([]);
    expect(page.componentInstance.recurrence().candidates).toEqual([]);
    expect(page.componentInstance.recurrence().generation).toBe(
      session.currentSession()?.generation,
    );
  });

  // Nomes, foco, envio nativo por Enter e classes responsivas mantêm os controles de recorrência acessíveis.
  it('mantém controles acessíveis por teclado e dados longos legíveis em layouts responsivos', () => {
    const page = openPage();
    flushFilterOptions([recurrenceCandidate()]);
    const description = 'Descrição sem espaço '.repeat(20);
    const note = 'Observação extensa '.repeat(20);
    expectTransactionRequest().flush(
      pageResponse([movement({ description, note })], { filteredCount: 26 }),
    );
    page.detectChanges();

    const rendered = page.nativeElement as HTMLElement;
    const form = rendered.querySelector<HTMLFormElement>('form');
    const details = rendered.querySelector<HTMLDetailsElement>('[data-movement-details]');
    const summary = details?.querySelector<HTMLElement>('summary');
    expect(details?.open).toBe(false);
    summary?.focus();
    expect(document.activeElement).toBe(summary);
    summary?.click();
    page.detectChanges();
    expect(details?.open).toBe(true);
    const controls = Array.from(
      rendered.querySelectorAll<
        HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement | HTMLButtonElement
      >('input, select, textarea, button'),
    ).filter((control) => !control.disabled);
    const movementRow = rendered.querySelector<HTMLTableRowElement>(
      '#movement-results-table tbody tr',
    );
    const title = movementRow?.querySelector('th[scope="row"]');
    const noteValue = movementRow?.querySelector('dd.whitespace-pre-wrap');
    const scrollRegion = rendered.querySelector<HTMLElement>('#movement-results-scroll');
    const recurrenceDecision = rendered.querySelector<HTMLSelectElement>(
      `#recurrence-decision-${RECURRENCE_CANDIDATE_ID}`,
    );

    expect(rendered.querySelector('h1')?.textContent).toContain('Movimentos');
    expect(form?.className).toContain('sm:grid-cols-2');
    expect(form?.className).toContain('lg:grid-cols-3');
    expect(movementRow?.className).toContain('align-top');
    expect(scrollRegion?.className).toContain('overflow-x-auto');
    expect(rendered.querySelector('#movement-results-table')?.className).toContain(
      'min-w-[1040px]',
    );
    expect(scrollRegion?.getAttribute('aria-describedby')).toBe('movement-table-help');
    expect(title?.className).toContain('break-words');
    expect(noteValue?.textContent).toContain(note);
    expect(title?.textContent).toContain(description);
    expect(recurrenceDecision?.getAttribute('aria-describedby')).toBe(
      `recurrence-decision-help-${RECURRENCE_CANDIDATE_ID}`,
    );
    expect(
      rendered.querySelector(`#recurrence-decision-help-${RECURRENCE_CANDIDATE_ID}`)?.textContent,
    ).toContain('corrigível');
    expect(title?.className).not.toMatch(/overflow-hidden|truncate|line-clamp|whitespace-nowrap/);

    for (const control of controls) {
      const label = control.id
        ? rendered.querySelector<HTMLLabelElement>(`label[for="${control.id}"]`)?.textContent
        : null;
      if (
        control.tagName === 'INPUT' ||
        control.tagName === 'SELECT' ||
        control.tagName === 'TEXTAREA'
      ) {
        expect(label?.trim().length).toBeGreaterThan(0);
      }
      const accessibleName = control.getAttribute('aria-label') ?? label ?? control.textContent;
      expect(accessibleName?.trim().length).toBeGreaterThan(0);
      expect(control.tabIndex).toBeGreaterThanOrEqual(0);
      expect(control.className).toContain('focus-visible:outline-3');
      control.focus();
      expect(document.activeElement).toBe(control);
    }

    scrollRegion?.focus();
    expect(document.activeElement).toBe(scrollRegion);

    form?.requestSubmit();
    const keyboardSubmitRequest = expectTransactionRequest();
    expect(keyboardSubmitRequest.request.method).toBe('GET');
    keyboardSubmitRequest.flush(pageResponse([movement()], { filteredCount: 1 }));
    page.detectChanges();
  });
});
