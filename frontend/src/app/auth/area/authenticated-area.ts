import { DOCUMENT } from '@angular/common';
import { ActivatedRoute } from '@angular/router';
import { Component, computed, effect, inject, OnDestroy, OnInit } from '@angular/core';
import { CardSummary } from './card-connection-api';
import { CardConnectionReadFailure, CardConnectionStateService } from './card-connection-state';
import { SessionService } from '../session';
import { SyncIntentCoordinator, SyncIntentMode } from './sync-intent-coordinator';
import { SyncRunTracker } from './sync-run-tracker';
import {
  isManualOnlySyncModeEnabled,
  MANUAL_ONLY_SYNC_MODE_PARAMETER,
} from '../manual-only-sync-mode';

// Inicializa leituras/avaliação apenas dentro da rota protegida e cancela acompanhamento ao sair da visão.
@Component({
  selector: 'app-authenticated-area',
  templateUrl: './authenticated-area.html',
})
export class AuthenticatedAreaPage implements OnInit, OnDestroy {
  private readonly connectionState = inject(CardConnectionStateService);
  private readonly intentCoordinator = inject(SyncIntentCoordinator);
  private readonly syncRunTracker = inject(SyncRunTracker);
  private readonly session = inject(SessionService);
  private readonly document = inject(DOCUMENT);
  private readonly route = inject(ActivatedRoute);

  readonly cards = this.connectionState.cards;
  readonly connection = this.connectionState.connection;
  readonly tracking = this.syncRunTracker.state;
  readonly manualOnlyMode = this.intentCoordinator.onEntrySuppressed;
  readonly updateMessage = computed(() => this.describeCurrentUpdate());
  readonly canRequestManual = computed(() => {
    const currentSession = this.session.currentSession();
    const state = this.intentCoordinator.state();
    const tracking = this.syncRunTracker.state().status;
    return (
      currentSession !== null &&
      !blocksAnotherIntent(state.onEntry.status) &&
      !blocksAnotherIntent(state.manual.status) &&
      tracking !== 'tracking' &&
      tracking !== 'unconfirmed'
    );
  });
  readonly canRetryPending = computed(() => {
    const state = this.intentCoordinator.state();
    return state.manual.status === 'indeterminate' || state.onEntry.status === 'indeterminate';
  });

  constructor() {
    // Aceite ou execução ativa inicia GET limitado; estado não confirmado só retoma se esta rota acabou de reabrir.
    effect(() => {
      const state = this.intentCoordinator.state();
      const trackingStatus = this.syncRunTracker.state().status;
      const intent = [state.manual, state.onEntry].find(
        (attempt) =>
          (attempt.status === 'accepted' ||
            attempt.status === 'active' ||
            attempt.status === 'tracking' ||
            (attempt.status === 'unconfirmed' && trackingStatus === 'idle')) &&
          attempt.syncRunId !== null,
      );
      if (intent?.syncRunId !== null && intent?.syncRunId !== undefined) {
        this.syncRunTracker.start(intent.syncRunId);
      }
    });
  }

  // Resolve o opt-in antes de qualquer POST e mantém as leituras existentes na entrada protegida.
  ngOnInit(): void {
    this.enableLocalManualOnlyMode();
    this.connectionState.loadCards();
    this.connectionState.loadConnectionState();
    this.intentCoordinator.evaluateOnEntry();
  }

  // Registra a supressão somente quando host e valor único da URL satisfazem o contrato local.
  private enableLocalManualOnlyMode(): void {
    const hostname = this.document.location?.hostname ?? '';
    const syncModeValues = this.route.snapshot.queryParamMap.getAll(
      MANUAL_ONLY_SYNC_MODE_PARAMETER,
    );
    if (isManualOnlySyncModeEnabled(hostname, syncModeValues)) {
      this.intentCoordinator.suppressOnEntryForCurrentGeneration();
    }
  }

  // Ao sair, interrompe requests da tela sem alterar a execução persistida ou sua chave de replay.
  ngOnDestroy(): void {
    this.connectionState.cancelPendingReads();
    this.syncRunTracker.stop();
  }

  // Botão manual inicia uma nova intenção somente quando o coordenador confirma que não há outra pendente.
  requestManualUpdate(): void {
    this.intentCoordinator.requestManual();
  }

  // Replay explícito mantém modo e chave da intenção cujo aceite ainda não foi reconciliado.
  retryPendingIntent(): void {
    const state = this.intentCoordinator.state();
    const mode: SyncIntentMode = state.manual.status === 'indeterminate' ? 'manual' : 'on-entry';
    this.intentCoordinator.retryIndeterminate(mode);
  }

  // Ação de recuperação relê cartões e conexão, sem enviar intenção ou consultar o provedor.
  refreshSnapshots(): void {
    this.connectionState.loadCards();
    this.connectionState.loadConnectionState();
  }

  // Ação da tela relê somente o GET protegido da SyncRun já aceita; não cria nem repete intenção.
  recheckSyncRun(): void {
    this.syncRunTracker.recheckSameRun();
  }

  // Formata somente timestamps válidos em UTC e mantém ausência explícita em vez de usar o relógio local.
  formatTimestamp(value: string | null, absentLabel = 'Não disponível'): string {
    if (value === null || !Number.isFinite(Date.parse(value))) {
      return absentLabel;
    }

    return `${new Intl.DateTimeFormat('pt-BR', {
      dateStyle: 'medium',
      timeStyle: 'short',
      timeZone: 'UTC',
    }).format(new Date(value))} UTC`;
  }

  // Formata strings decimais canônicas com separadores pt-BR sem convertê-las em Number ou moeda binária.
  formatCreditLimit(amount: string | null, currencyCode: string | null): string {
    if (amount === null || currencyCode === null) {
      return 'Não informado';
    }

    return `${currencyCode} ${formatCanonicalDecimal(amount)}`;
  }

  // Mostra a faixa matemática verdadeira mesmo quando o arredondamento textual alcança 0,00% ou 100,00%.
  committedLimitPercentLabel(card: CardSummary): string {
    const percent = card.committedLimitPercent;
    if (percent === null || card.committedLimitPercentRange === null) {
      return 'Percentual indisponível';
    }

    if (card.committedLimitPercentRange === 'belowZero' && percent === '0.00') {
      return 'abaixo de 0% (diferença inferior a 0,01 ponto percentual)';
    }

    if (card.committedLimitPercentRange === 'above100' && percent === '100.00') {
      return 'acima de 100% (diferença inferior a 0,01 ponto percentual)';
    }

    return `${formatCanonicalDecimal(percent)}%`;
  }

  // Explica a origem do resultado e as condições que o tornam indisponível sem mencionar gasto ou fatura.
  committedLimitExplanation(card: CardSummary): string {
    switch (card.committedLimitPercentRange) {
      case 'belowZero':
        return 'O limite disponível informado excede o limite total informado.';
      case 'above100':
        return 'O limite disponível informado é negativo.';
      case 'withinRange':
        return 'Cálculo baseado nos limites informados.';
      default:
        return 'O percentual depende de dois limites positivos e disponíveis, confirmados juntos na mesma moeda.';
    }
  }

  // O texto associado ao meter anuncia resultado, faixa, confirmação e qualquer clamp exclusivamente visual.
  committedLimitAccessibleDescription(card: CardSummary): string {
    const confirmedAt = this.formatTimestamp(card.committedLimitConfirmedAtUtc);
    const visualBoundary =
      card.committedLimitPercentRange === 'belowZero'
        ? 'O medidor visual está limitado a 0%.'
        : card.committedLimitPercentRange === 'above100'
          ? 'O medidor visual está limitado a 100%.'
          : 'O medidor visual representa o percentual entre 0% e 100%.';

    return (
      `${this.committedLimitPercentLabel(card)}. ${this.committedLimitExplanation(card)} ` +
      `Confirmação conjunta: ${confirmedAt}. ${visualBoundary}`
    );
  }

  // Converte para Number somente após limitar centésimos inteiros a 0..10000 para desenhar o medidor nativo.
  visualMeterValue(percent: string): number {
    const hundredths = signedDecimalToBigInt(percent);
    const clamped = hundredths < 0n ? 0n : hundredths > 10_000n ? 10_000n : hundredths;
    return Number(clamped) / 100;
  }

  // Converte estados/categorias fechados para textos em português sem exibir códigos internos de falha.
  readFailureMessage(
    failure: CardConnectionReadFailure | null,
    resource: 'cards' | 'connection' = 'cards',
  ): string {
    switch (failure) {
      case 'not-found':
        return resource === 'connection'
          ? 'Não há uma conexão persistida disponível para esta sessão.'
          : 'Não foi possível localizar dados de cartão para esta conexão.';
      case 'conflict':
        return 'A conexão não pode ser escolhida enquanto houver ambiguidade.';
      case 'forbidden':
        return 'Esta sessão não tem permissão para consultar estes dados.';
      case 'network':
        return 'Não foi possível conectar à API. Os dados confirmados anteriormente foram preservados.';
      case 'unavailable':
        return 'A API está temporariamente indisponível. Os dados confirmados anteriormente foram preservados.';
      case 'invalid-response':
        return 'A resposta da API não pôde ser reconhecida. Os dados anteriores foram preservados.';
      case 'configuration':
        return 'A API não está configurada neste ambiente.';
      case 'request-failed':
        return 'Não foi possível concluir a consulta. Os dados anteriores foram preservados.';
      default:
        return 'Não foi possível concluir a consulta.';
    }
  }

  // Traduz estados do backend conhecidos e não apresenta como confiáveis valores de enum desconhecidos.
  executionStateLabel(state: string): string {
    switch (state.toLowerCase()) {
      case 'pending':
        return 'Aguardando processamento';
      case 'running':
        return 'Em andamento';
      case 'succeeded':
        return 'Concluída';
      case 'failed':
        return 'Falhou';
      default:
        return 'Estado não reconhecido';
    }
  }

  // Explicita o limite da cobertura reportada sem promover uma janela a histórico integral.
  coverageLabel(coverage: string): string {
    switch (coverage.toLowerCase()) {
      case 'partial':
        return 'Parcial';
      case 'completeforrequestedwindow':
        return 'Completa para a janela solicitada; não representa todo o histórico';
      case 'unknown':
      default:
        return 'Desconhecida';
    }
  }

  // Priorizamos o acompanhamento da execução e nunca chamamos 202 ou intenção indeterminada de sucesso.
  private describeCurrentUpdate(): string | null {
    const tracking = this.syncRunTracker.state();
    switch (tracking.status) {
      case 'tracking':
        return 'Solicitação aceita. A atualização está em acompanhamento; isso ainda não confirma importação concluída.';
      case 'succeeded':
        return 'Importação concluída e confirmada pelo estado persistido.';
      case 'failed':
        return 'A atualização terminou com falha. O último sucesso confirmado e os dados anteriores foram preservados.';
      case 'unconfirmed':
        if (tracking.rechecking) {
          return 'Consultando novamente o estado da mesma execução; esta leitura não inicia nem cancela a importação.';
        }

        if (tracking.lastObservedState === 'pending') {
          return 'A execução continua pendente. O limite local encerrou somente o acompanhamento; aguarde e consulte novamente esta mesma execução.';
        }

        if (tracking.lastObservedState === 'running') {
          return 'A execução continua em andamento. O limite local não cancela a importação; aguarde e consulte novamente esta mesma execução.';
        }

        if (tracking.failure === 'timeout') {
          return 'O acompanhamento local chegou a 60 segundos; isso não é timeout nem cancelamento da importação. Reconsulte a mesma execução mais tarde.';
        }

        if (tracking.failure !== null) {
          return 'Não foi possível consultar novamente esta execução. Ela continua sem confirmação; aguarde e tente reler a mesma execução. Os dados anteriores foram preservados.';
        }

        return 'Não foi possível confirmar uma nova atualização. Os dados anteriores foram preservados.';
      default:
        return this.describeIntentState();
    }
  }

  // Mantém respostas de entrada/manual distintas e reduz todos os erros a mensagens fixas da interface.
  private describeIntentState(): string | null {
    const state = this.intentCoordinator.state();
    const manual = state.manual.status !== 'idle' ? state.manual : state.onEntry;
    switch (manual.status) {
      case 'submitting':
        return 'Enviando a solicitação de atualização ao servidor.';
      case 'not-required':
        return 'O servidor informou que não é necessária uma atualização automática agora.';
      case 'reauthorization-required':
        return 'Renove o acesso no provedor antes de solicitar uma nova atualização.';
      case 'accepted':
        return 'Solicitação aceita; a importação ainda não foi confirmada.';
      case 'active':
        return 'Existe uma atualização em andamento. Esta resposta não confirma que seu pedido a iniciou.';
      case 'interval':
        if (manual.nextAllowedAtUtc !== null) {
          return `Aguarde até ${this.formatTimestamp(manual.nextAllowedAtUtc)} para tentar novamente.`;
        }
        if (manual.retryAfterSeconds !== null) {
          return `Aguarde pelo menos ${manual.retryAfterSeconds} segundos antes de tentar novamente.`;
        }
        return 'Aguarde o intervalo indicado pelo servidor antes de tentar novamente.';
      case 'indeterminate':
        return 'O resultado da solicitação não foi confirmado. Repita a mesma solicitação para reconciliar.';
      case 'failed':
        return 'Não foi possível confirmar o resultado da solicitação.';
      default:
        return null;
    }
  }
}

// Agrupa a parte inteira por texto e mantém quatro ou duas casas originais sem round-trip numérico.
function formatCanonicalDecimal(value: string): string {
  const negative = value.startsWith('-');
  const unsigned = negative ? value.slice(1) : value;
  const [whole, fraction] = unsigned.split('.');
  const groupedWhole = whole.replace(/\B(?=(\d{3})+(?!\d))/g, '.');
  return `${negative ? '-' : ''}${groupedWhole},${fraction}`;
}

// Converte somente percentuais já limitados pelo parser a centésimos inteiros para uso visual.
function signedDecimalToBigInt(value: string): bigint {
  const negative = value.startsWith('-');
  const unsigned = negative ? value.slice(1) : value;
  const [whole, fraction] = unsigned.split('.');
  const hundredths = BigInt(whole) * 100n + BigInt(fraction);
  return negative ? -hundredths : hundredths;
}

// Bloqueia ações concorrentes enquanto uma intenção está em trânsito, aceita, ativa ou sem reconciliação.
function blocksAnotherIntent(status: string): boolean {
  return ['submitting', 'accepted', 'active', 'indeterminate', 'tracking', 'unconfirmed'].includes(
    status,
  );
}
