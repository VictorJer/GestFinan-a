import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { vi } from 'vitest';
import { AuthenticatedAreaPage } from './auth/area/authenticated-area';
import { DashboardOverviewPage } from './auth/area/dashboard-overview-page';
import { apiAuthInterceptor } from './auth/api-auth.interceptor';
import { LoginPage } from './auth/login/login';
import { SessionService } from './auth/session';
import { HomePage } from './home/home';
import { TransactionListPage } from './auth/area/transaction-list-page';
import { InvestmentPortfolioPage } from './auth/area/investment-portfolio-page';
import { InvestmentSimulationPage } from './auth/area/investment-simulation-page';
import { API_BASE_URL } from './api-base-url.token';
import { routes } from './app.routes';

const API_BASE = 'https://api.example.test';

// Cria uma sessão sintética cuja duração pode ser controlada por cada cenário.
function startSession(expiresAtUtc = new Date(Date.now() + 30 * 60 * 1000).toISOString()): void {
  TestBed.inject(SessionService).startSession({
    accessToken: 'synthetic-area-token',
    tokenType: 'Bearer',
    expiresIn: 1800,
    expiresAtUtc,
  });
}

// Responde uma consulta vazia sem inferir cobertura ou ausência de movimentos na origem.
function emptyTransactionPage(): object {
  return {
    items: [],
    page: 1,
    pageSize: 25,
    filteredCount: 0,
    coverage: {
      lastSuccessfulImportAtUtc: null,
      lastSuccessfulWindow: null,
      latestExecution: null,
    },
  };
}

// Resumo vazio mantém o contrato da visão válido sem criar dados ou cobertura presumida.
function emptyDashboardSummary(): object {
  return {
    filteredCount: 0,
    countsByNature: [
      { nature: 'Purchase', count: 0 },
      { nature: 'Refund', count: 0 },
      { nature: 'BillPayment', count: 0 },
      { nature: 'Fee', count: 0 },
      { nature: 'Adjustment', count: 0 },
      { nature: 'Unknown', count: 0 },
    ],
    countsBySituation: [
      { situation: 'Effective', count: 0 },
      { situation: 'Pending', count: 0 },
      { situation: 'FutureInstallment', count: 0 },
      { situation: 'Unknown', count: 0 },
    ],
    coverage: {
      lastSuccessfulImportAtUtc: null,
      lastSuccessfulWindow: null,
      latestExecution: null,
    },
    dateBasis: 'TransactionDate',
  };
}

// Mantém a resposta da carteira vazia no contrato e confirma zeros sem dados de demonstração.
function emptyInvestmentPortfolio(): object {
  return {
    items: [],
    summary: {
      totalAppliedAmount: '0.00',
      totalCurrentAmount: '0.00',
      difference: '0.00',
      currentAmountsByClass: [
        { class: 'fixed_income', label: 'Renda fixa', currentAmount: '0.00' },
        { class: 'variable_income', label: 'Renda variável', currentAmount: '0.00' },
        { class: 'real_estate_funds', label: 'Fundos imobiliários', currentAmount: '0.00' },
      ],
    },
  };
}

// O resultado respeita cardinalidade e formato HTTP sem transformar a fixture em evidência financeira real.
function investmentSimulationResponse(years = 5): object {
  const points = Array.from({ length: years * 12 + 1 }, (_, month) => ({
    month,
    totalContributed: `${10000 + month * 500}.00`,
    projectedValue: `${10000 + month * 520}.00`,
  }));
  const finalPoint = points[points.length - 1]!;

  return {
    points,
    totalContributed: finalPoint.totalContributed,
    projectedValue: finalPoint.projectedValue,
    projectedReturn: `${years * 240}.00`,
  };
}

// Testa os limites entre rotas públicas, guarda local e leituras protegidas de cartão/conexão.
describe('Rotas da sessão no navegador', () => {
  let backend: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        { provide: API_BASE_URL, useValue: API_BASE },
        provideRouter(routes),
        provideHttpClient(withInterceptors([apiAuthInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    backend.verify();
    vi.useRealTimers();
  });

  // Login permanece público e navegável sem inicializar sessão nem consultar a API.
  it('permite abrir /login sem sessão', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/login', LoginPage);

    expect(TestBed.inject(Router).url).toBe('/login');
    expect(harness.routeNativeElement?.querySelector('h1')?.textContent).toContain(
      'Entrar no Finora',
    );
    backend.expectNone(() => true);
  });

  // A home pública mostra a ação adequada à sessão e deixa consultas protegidas para as rotas.
  it('oferece login ou visão geral na home sem iniciar chamadas financeiras', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/', HomePage);

    expect(harness.routeNativeElement?.querySelector('a[href="/login"]')?.textContent).toContain(
      'Entrar',
    );
    backend.expectNone(() => true);

    startSession();
    harness.fixture.detectChanges();
    expect(
      harness.routeNativeElement?.querySelector('a[href="/area/visao"]')?.textContent,
    ).toContain('Abrir visão geral');
    backend.expectNone(() => true);
  });

  // A URL protegida direta redireciona visitantes ao login sem renderizar a área.
  it('redireciona para login ao abrir /area sem sessão local', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/area', LoginPage);

    expect(TestBed.inject(Router).url).toBe('/login');
    expect(harness.routeNativeElement?.textContent).toContain('Entrar no Finora');
    expect(harness.routeNativeElement?.textContent).not.toContain(
      'Nenhum cartão nos dados persistidos',
    );
    backend.expectNone(() => true);
  });

  // A guarda conserva o opt-in validado, descarta a query alheia e o login o leva de volta à área.
  it('preserva somente manual-only ao redirecionar rota protegida para login', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/area?syncMode=manual-only&discard=unrelated', LoginPage);

    expect(TestBed.inject(Router).url).toBe('/login?syncMode=manual-only');
    const login = harness.routeDebugElement?.componentInstance as LoginPage;
    login.emailControl.setValue('member@example.test');
    login.passwordControl.setValue('synthetic-login-password');
    login.submit();

    const loginRequest = backend.expectOne(`${API_BASE}/api/auth/login`);
    expect(loginRequest.request.body).toEqual({
      email: 'member@example.test',
      password: 'synthetic-login-password',
    });
    loginRequest.flush({
      accessToken: 'synthetic-manual-only-token',
      tokenType: 'Bearer',
      expiresIn: 1800,
      expiresAtUtc: new Date(Date.now() + 30 * 60 * 1000).toISOString(),
    });
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe('/area?syncMode=manual-only');
    backend.expectOne(`${API_BASE}/api/cards`).flush([]);
    backend.expectOne(`${API_BASE}/api/connections/current/sync-state`).flush({
      updateNeeded: false,
      reauthorizationRequired: false,
      lastSuccessfulImportAtUtc: null,
      sourceUpdatedAtUtc: null,
      lastAttemptAtUtc: null,
      nextAllowedAtUtc: null,
      latestExecution: null,
    });
    harness.fixture.detectChanges();

    const localNotice = harness.routeNativeElement?.querySelector(
      '[role="status"][aria-live="polite"]',
    );
    const manualButton = harness.routeNativeElement?.querySelector('button');
    expect(localNotice?.textContent).toContain('Modo de validação local ativo');
    expect(manualButton?.disabled).toBe(false);
    expect(manualButton?.textContent).toContain('Atualizar dados disponíveis');
    backend.expectNone((request) => request.method === 'POST');
  });

  // Login aberto diretamente também aceita o opt-in local e não propaga parâmetros arbitrários.
  it('recria a URL de /area com somente manual-only após login direto', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/login?syncMode=manual-only&discard=unrelated', LoginPage);
    const login = harness.routeDebugElement?.componentInstance as LoginPage;
    login.emailControl.setValue('member@example.test');
    login.passwordControl.setValue('synthetic-login-password');
    login.submit();

    const loginRequest = backend.expectOne(`${API_BASE}/api/auth/login`);
    loginRequest.flush({
      accessToken: 'synthetic-manual-only-token',
      tokenType: 'Bearer',
      expiresIn: 1800,
      expiresAtUtc: new Date(Date.now() + 30 * 60 * 1000).toISOString(),
    });
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe('/area?syncMode=manual-only');
    backend.expectOne(`${API_BASE}/api/cards`).flush([]);
    backend.expectOne(`${API_BASE}/api/connections/current/sync-state`).flush({
      updateNeeded: false,
      reauthorizationRequired: false,
      lastSuccessfulImportAtUtc: null,
      sourceUpdatedAtUtc: null,
      lastAttemptAtUtc: null,
      nextAllowedAtUtc: null,
      latestExecution: null,
    });
    harness.fixture.detectChanges();

    expect(
      harness.routeNativeElement?.querySelector('[role="status"][aria-live="polite"]')?.textContent,
    ).toContain('Modo de validação local ativo');
    backend.expectNone((request) => request.method === 'POST');
  });

  // O login sem opt-in conserva o comportamento padrão e reentradas não repetem a avaliação da geração.
  it('envia uma avaliação automática após login padrão e não duplica ao reabrir /area', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/area', LoginPage);

    expect(TestBed.inject(Router).url).toBe('/login');
    backend.expectNone(() => true);
    const login = harness.routeDebugElement?.componentInstance as LoginPage;
    login.emailControl.setValue('member@example.test');
    login.passwordControl.setValue('synthetic-login-password');
    login.submit();

    backend.expectOne(`${API_BASE}/api/auth/login`).flush({
      accessToken: 'synthetic-default-login-token',
      tokenType: 'Bearer',
      expiresIn: 1800,
      expiresAtUtc: new Date(Date.now() + 30 * 60 * 1000).toISOString(),
    });
    await harness.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe('/area');
    const cards = backend.expectOne(`${API_BASE}/api/cards`);
    const syncState = backend.expectOne(`${API_BASE}/api/connections/current/sync-state`);
    const onEntry = backend.expectOne(`${API_BASE}/api/connections/current/sync/on-entry`);
    expect(cards.request.method).toBe('GET');
    expect(syncState.request.method).toBe('GET');
    expect(onEntry.request.method).toBe('POST');
    cards.flush([]);
    syncState.flush({
      updateNeeded: false,
      reauthorizationRequired: false,
      lastSuccessfulImportAtUtc: null,
      sourceUpdatedAtUtc: null,
      lastAttemptAtUtc: null,
      nextAllowedAtUtc: null,
      latestExecution: null,
    });
    onEntry.flush({ decision: 'not_required' });

    await harness.navigateByUrl('/area/visao', DashboardOverviewPage);
    backend.expectOne(`${API_BASE}/api/dashboard`).flush(emptyDashboardSummary());
    await harness.navigateByUrl('/area', AuthenticatedAreaPage);
    backend.expectOne(`${API_BASE}/api/cards`).flush([]);
    backend.expectOne(`${API_BASE}/api/connections/current/sync-state`).flush({
      updateNeeded: false,
      reauthorizationRequired: false,
      lastSuccessfulImportAtUtc: null,
      sourceUpdatedAtUtc: null,
      lastAttemptAtUtc: null,
      nextAllowedAtUtc: null,
      latestExecution: null,
    });

    backend.expectNone((request) => request.method === 'POST');
    backend.expectNone(() => true);
  });

  // Em manual-only, as leituras seguem ativas e um clique envia só o POST manual, inclusive após reentrada.
  it('preserva GETs, permite uma solicitação manual e mantém a supressão ao reabrir /area', async () => {
    startSession();
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/area?syncMode=manual-only', AuthenticatedAreaPage);

    const cards = backend.expectOne(`${API_BASE}/api/cards`);
    const syncState = backend.expectOne(`${API_BASE}/api/connections/current/sync-state`);
    expect(cards.request.method).toBe('GET');
    expect(syncState.request.method).toBe('GET');
    cards.flush([]);
    syncState.flush({
      updateNeeded: false,
      reauthorizationRequired: false,
      lastSuccessfulImportAtUtc: null,
      sourceUpdatedAtUtc: null,
      lastAttemptAtUtc: null,
      nextAllowedAtUtc: null,
      latestExecution: null,
    });
    harness.fixture.detectChanges();

    const manualButton = harness.routeNativeElement?.querySelector('button');
    expect(manualButton?.disabled).toBe(false);
    expect(
      harness.routeNativeElement?.querySelector('[role="status"][aria-live="polite"]')?.textContent,
    ).toContain('Modo de validação local ativo');
    backend.expectNone(`${API_BASE}/api/connections/current/sync/on-entry`);

    manualButton?.click();
    harness.fixture.detectChanges();
    const manualRequest = backend.expectOne(`${API_BASE}/api/connections/current/sync`);
    expect(manualRequest.request.method).toBe('POST');
    expect(manualRequest.request.headers.get('Idempotency-Key')).toMatch(/^[!-~]{1,128}$/);
    expect(manualButton?.disabled).toBe(true);
    manualRequest.flush({ decision: 'not_required' });
    backend.expectNone((request) => request.method === 'POST');

    await harness.navigateByUrl('/area/visao', DashboardOverviewPage);
    backend.expectOne(`${API_BASE}/api/dashboard`).flush(emptyDashboardSummary());
    await harness.navigateByUrl('/area', AuthenticatedAreaPage);

    const cardsOnReentry = backend.expectOne(`${API_BASE}/api/cards`);
    const syncStateOnReentry = backend.expectOne(`${API_BASE}/api/connections/current/sync-state`);
    expect(cardsOnReentry.request.method).toBe('GET');
    expect(syncStateOnReentry.request.method).toBe('GET');
    cardsOnReentry.flush([]);
    syncStateOnReentry.flush({
      updateNeeded: false,
      reauthorizationRequired: false,
      lastSuccessfulImportAtUtc: null,
      sourceUpdatedAtUtc: null,
      lastAttemptAtUtc: null,
      nextAllowedAtUtc: null,
      latestExecution: null,
    });
    harness.fixture.detectChanges();

    expect(
      harness.routeNativeElement?.querySelector('[role="status"][aria-live="polite"]')?.textContent,
    ).toContain('Modo de validação local ativo');
    backend.expectNone((request) => request.method === 'POST');
  });

  // O destino de movimentos também exige sessão local e não consulta dados antes do login.
  it('redireciona para login ao abrir /area/movimentos sem sessão', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/area/movimentos', LoginPage);

    expect(TestBed.inject(Router).url).toBe('/login');
    expect(harness.routeNativeElement?.textContent).toContain('Entrar no Finora');
    expect(harness.routeNativeElement?.textContent).not.toContain('Movimentos');
    backend.expectNone(() => true);
  });

  // A carteira usa o mesmo guard e não envia requisições financeiras para visitante anônimo.
  it('redireciona para login ao abrir /area/investimentos sem sessão', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/area/investimentos', LoginPage);

    expect(TestBed.inject(Router).url).toBe('/login');
    expect(harness.routeNativeElement?.textContent).toContain('Entrar no Finora');
    expect(harness.routeNativeElement?.textContent).not.toContain('Carteira de investimentos');
    backend.expectNone(() => true);
  });

  // A rota do simulador usa o guard antes de carregar componente ou enviar qualquer request.
  it('redireciona para login ao abrir /area/simulador sem sessão', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/area/simulador', LoginPage);

    expect(TestBed.inject(Router).url).toBe('/login');
    expect(harness.routeNativeElement?.textContent).toContain('Entrar no Finora');
    expect(harness.routeNativeElement?.textContent).not.toContain('Simulador de aportes');
    backend.expectNone(() => true);
  });

  // A lista lê dados e opções protegidos, mas nunca cria intenção de atualização ao abrir a rota.
  it('abre /area/movimentos com sessão usando somente leituras', async () => {
    startSession();
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/area/movimentos', TransactionListPage);

    expect(TestBed.inject(Router).url).toBe('/area/movimentos');
    expect(harness.routeNativeElement?.querySelector('h1')?.textContent).toContain('Movimentos');
    const cardsRequest = backend.expectOne(`${API_BASE}/api/cards`);
    const categoriesRequest = backend.expectOne(`${API_BASE}/api/categories`);
    const transactionsRequest = backend.expectOne(
      (request) => request.url === `${API_BASE}/api/transactions`,
    );
    const recurrenceRequest = backend.expectOne(
      `${API_BASE}/api/transactions/recurrence-candidates`,
    );
    expect(cardsRequest.request.method).toBe('GET');
    expect(categoriesRequest.request.method).toBe('GET');
    expect(transactionsRequest.request.method).toBe('GET');
    expect(recurrenceRequest.request.method).toBe('GET');
    backend.expectNone(
      (request) => request.method === 'POST' && request.url.toLowerCase().includes('/sync'),
    );
    cardsRequest.flush([]);
    categoriesRequest.flush([]);
    transactionsRequest.flush(emptyTransactionPage());
    recurrenceRequest.flush([]);
    backend.expectNone(() => true);
  });

  // A carteira protegida consulta somente seu endpoint e não dispara cartão, conexão ou sync.
  it('abre /area/investimentos com sessão usando somente GET da carteira', async () => {
    startSession();
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/area/investimentos', InvestmentPortfolioPage);

    expect(TestBed.inject(Router).url).toBe('/area/investimentos');
    expect(harness.routeNativeElement?.querySelector('h1')?.textContent).toContain(
      'Carteira de investimentos',
    );
    const portfolioRequest = backend.expectOne(`${API_BASE}/api/investments`);
    expect(portfolioRequest.request.method).toBe('GET');
    expect(portfolioRequest.request.headers.get('Authorization')).toBe(
      'Bearer synthetic-area-token',
    );
    backend.expectNone(() => true);
    portfolioRequest.flush(emptyInvestmentPortfolio());
    harness.fixture.detectChanges();

    expect(harness.routeNativeElement?.textContent).toContain('A carteira está vazia');
    backend.expectNone(() => true);
  });

  // A rota lazy autenticada só calcula no endpoint próprio, sem consultar carteira ou iniciar sync.
  it('abre o simulador autenticado sem ler carteira nem solicitar sincronização', async () => {
    startSession();
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/area/simulador', InvestmentSimulationPage);

    expect(TestBed.inject(Router).url).toBe('/area/simulador');
    expect(harness.routeNativeElement?.querySelector('h1')?.textContent).toContain(
      'Simulador de aportes',
    );
    backend.expectNone((request) => request.url.endsWith('/api/investments'));
    backend.expectNone((request) => request.url.toLowerCase().includes('/sync'));

    // Aguarda o debounce real para não interceptar timers usados pela navegação lazy do Angular.
    await new Promise((resolve) => setTimeout(resolve, 350));
    harness.fixture.detectChanges();
    const calculation = backend.expectOne(`${API_BASE}/api/simulations/calculate`);
    expect(calculation.request.method).toBe('POST');
    expect(calculation.request.headers.get('Authorization')).toBe('Bearer synthetic-area-token');
    expect(calculation.request.body).toEqual({
      initialAmount: '10000.00',
      monthlyContribution: '500.00',
      annualRatePercent: '10.00',
      years: 5,
    });
    backend.expectNone((request) => request.url.endsWith('/api/investments'));
    backend.expectNone((request) => request.url.toLowerCase().includes('/sync'));
    calculation.flush(investmentSimulationResponse());
    await harness.fixture.whenStable();
    harness.fixture.detectChanges();

    expect(harness.routeNativeElement?.textContent).toContain('R$\u00a041.200,00');
    backend.expectNone(() => true);
    harness.fixture.destroy();
  });

  // Visitar a visão e voltar aos cartões não repete o POST de entrada na mesma sessão.
  it('navega entre cartões, movimentos e visão sem nova intenção de entrada', async () => {
    startSession();
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/area', AuthenticatedAreaPage);
    backend.expectOne(`${API_BASE}/api/cards`).flush([]);
    backend.expectOne(`${API_BASE}/api/connections/current/sync-state`).flush({
      updateNeeded: false,
      reauthorizationRequired: false,
      lastSuccessfulImportAtUtc: null,
      sourceUpdatedAtUtc: null,
      lastAttemptAtUtc: null,
      nextAllowedAtUtc: null,
      latestExecution: null,
    });
    backend.expectOne(`${API_BASE}/api/connections/current/sync/on-entry`).flush({
      decision: 'not_required',
    });

    await harness.navigateByUrl('/area/movimentos', TransactionListPage);
    const listCardsRequest = backend.expectOne(`${API_BASE}/api/cards`);
    const categoriesRequest = backend.expectOne(`${API_BASE}/api/categories`);
    const transactionsRequest = backend.expectOne(
      (request) => request.url === `${API_BASE}/api/transactions`,
    );
    const recurrenceRequest = backend.expectOne(
      `${API_BASE}/api/transactions/recurrence-candidates`,
    );
    expect(listCardsRequest.request.method).toBe('GET');
    expect(categoriesRequest.request.method).toBe('GET');
    expect(transactionsRequest.request.method).toBe('GET');
    expect(recurrenceRequest.request.method).toBe('GET');
    backend.expectNone(
      (request) => request.method === 'POST' && request.url.toLowerCase().includes('/sync'),
    );
    listCardsRequest.flush([]);
    categoriesRequest.flush([]);
    transactionsRequest.flush(emptyTransactionPage());
    recurrenceRequest.flush([]);

    await harness.navigateByUrl('/area/visao', DashboardOverviewPage);
    const dashboardRequest = backend.expectOne(`${API_BASE}/api/dashboard`);
    expect(dashboardRequest.request.method).toBe('GET');
    backend.expectNone(
      (request) => request.method === 'POST' && request.url.toLowerCase().includes('/sync'),
    );
    dashboardRequest.flush(emptyDashboardSummary());

    await harness.navigateByUrl('/area', AuthenticatedAreaPage);

    const cardsRequest = backend.expectOne(`${API_BASE}/api/cards`);
    const stateRequest = backend.expectOne(`${API_BASE}/api/connections/current/sync-state`);
    expect(cardsRequest.request.method).toBe('GET');
    expect(stateRequest.request.method).toBe('GET');
    backend.expectNone(
      (request) => request.method === 'POST' && request.url.toLowerCase().includes('/sync'),
    );
    cardsRequest.flush([]);
    stateRequest.flush({
      updateNeeded: false,
      reauthorizationRequired: false,
      lastSuccessfulImportAtUtc: null,
      sourceUpdatedAtUtc: null,
      lastAttemptAtUtc: null,
      nextAllowedAtUtc: null,
      latestExecution: null,
    });
  });

  // Expiração do timer local torna o guard fechado mesmo sem depender de uma resposta HTTP.
  it('redireciona sessão expirada ao tentar abrir /area', async () => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date('2026-11-25T12:00:00.000Z'));
    startSession(new Date(Date.now() + 1000).toISOString());
    vi.advanceTimersByTime(1000);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/area', LoginPage);

    expect(TestBed.inject(Router).url).toBe('/login');
    expect(TestBed.inject(SessionService).currentSession()).toBeNull();
    backend.expectNone(() => true);
  });

  // Sessão válida permite a visão protegida e envia apenas as leituras/avaliação previstas com Bearer.
  it('carrega cartões e conexão de /area com a sessão atual', async () => {
    startSession();
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/area', AuthenticatedAreaPage);
    const cardsRequest = backend.expectOne(`${API_BASE}/api/cards`);
    const stateRequest = backend.expectOne(`${API_BASE}/api/connections/current/sync-state`);
    const entryRequest = backend.expectOne(`${API_BASE}/api/connections/current/sync/on-entry`);

    expect(cardsRequest.request.method).toBe('GET');
    expect(stateRequest.request.method).toBe('GET');
    expect(entryRequest.request.method).toBe('POST');
    expect(cardsRequest.request.headers.get('Authorization')).toBe('Bearer synthetic-area-token');
    expect(stateRequest.request.headers.get('Authorization')).toBe('Bearer synthetic-area-token');
    expect(entryRequest.request.headers.get('Authorization')).toBe('Bearer synthetic-area-token');
    cardsRequest.flush([]);
    stateRequest.flush({
      updateNeeded: false,
      reauthorizationRequired: false,
      lastSuccessfulImportAtUtc: null,
      sourceUpdatedAtUtc: null,
      lastAttemptAtUtc: null,
      nextAllowedAtUtc: null,
      latestExecution: null,
    });
    entryRequest.flush({ decision: 'not_required' });
    harness.fixture.detectChanges();
    const content = harness.routeNativeElement?.textContent?.toLocaleLowerCase('pt-BR') ?? '';

    expect(TestBed.inject(Router).url).toBe('/area');
    expect(content).toContain('cartões e conexão');
    expect(content).toContain('nenhum cartão nos dados persistidos');
    expect(content).not.toMatch(/r\$\s*[\d.,]+|\b\d{1,3}(?:\.\d{3})*(?:,\d{2})\b/);
    expect(content).not.toMatch(/saldo|fatura|investimento|movimento/);
    backend.expectNone(() => true);
  });
});
