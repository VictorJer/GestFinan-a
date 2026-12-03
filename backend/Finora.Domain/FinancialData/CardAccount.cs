namespace Finora.Domain.FinancialData;

/// <summary>Representa um cartão associado à conexão e ao mesmo titular, sem identidade inferida.</summary>
public sealed class CardAccount
{
    private CardAccount(
        Guid id,
        Guid userId,
        Guid connectionId,
        string externalId,
        string? name,
        string? lastFour,
        string currencyCode,
        decimal? availableCreditLimit,
        decimal? totalCreditLimit)
    {
        Id = id;
        UserId = userId;
        ConnectionId = connectionId;
        ExternalId = externalId;
        Name = name;
        LastFour = lastFour;
        CurrencyCode = currencyCode;
        AvailableCreditLimit = availableCreditLimit;
        TotalCreditLimit = totalCreditLimit;
    }

    // Setters privados deixam o EF restaurar o snapshot sem abrir mutação pública da identidade da conta.
    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public Guid ConnectionId { get; private set; }

    public string ExternalId { get; private set; }

    public string? Name { get; private set; }

    public string? LastFour { get; private set; }

    public string CurrencyCode { get; private set; }

    public decimal? AvailableCreditLimit { get; private set; }

    public decimal? TotalCreditLimit { get; private set; }

    // Cada limite conserva a própria prova de moeda, confirmação e coleta; legado sem esses dados segue desconhecido.
    public DateTimeOffset? TotalCreditLimitConfirmedAtUtc { get; private set; }

    public DateTimeOffset? AvailableCreditLimitConfirmedAtUtc { get; private set; }

    public string? TotalCreditLimitCurrencyCode { get; private set; }

    public string? AvailableCreditLimitCurrencyCode { get; private set; }

    public Guid? TotalCreditLimitObservationId { get; private set; }

    public Guid? AvailableCreditLimitObservationId { get; private set; }

    /// <summary>Cria a conta com valores originais, sem deduzir identidade por nome ou final do cartão.</summary>
    public static CardAccount Create(
        Guid id,
        Guid userId,
        Guid connectionId,
        string externalId,
        string currencyCode,
        string? name = null,
        string? lastFour = null,
        decimal? availableCreditLimit = null,
        decimal? totalCreditLimit = null)
    {
        var account = new CardAccount(
            id,
            userId,
            connectionId,
            externalId,
            name,
            lastFour,
            currencyCode,
            availableCreditLimit,
            totalCreditLimit);

        account.ValidateForPersistence();
        return account;
    }

    /// <summary>Atualiza moeda e identificação disponível sem apagar valores confirmados quando a origem os omite.</summary>
    public void UpdateSourceDetails(string currencyCode, string? name, string? lastFour)
    {
        var confirmedName = string.IsNullOrWhiteSpace(name) ? Name : name.Trim();
        var confirmedLastFour = string.IsNullOrWhiteSpace(lastFour) ? LastFour : lastFour.Trim();
        var validated = Create(Id, UserId, ConnectionId, ExternalId, currencyCode, confirmedName, confirmedLastFour,
            AvailableCreditLimit, TotalCreditLimit);
        CurrencyCode = validated.CurrencyCode;
        Name = validated.Name;
        LastFour = validated.LastFour;
    }

    /// <summary>Confirma somente limites recebidos, preservando moeda, horário e coleta dos campos omitidos.</summary>
    public void ConfirmCreditLimits(
        decimal? totalCreditLimit,
        decimal? availableCreditLimit,
        string currencyCode,
        DateTimeOffset confirmedAtUtc,
        Guid observationId)
    {
        if (!totalCreditLimit.HasValue && !availableCreditLimit.HasValue)
        {
            return;
        }

        // Valida todos os metadados e valores antes de mutar qualquer campo para evitar confirmação parcial em memória.
        EnsureRequired(currencyCode, nameof(currencyCode));
        EnsureNonEmpty(observationId, nameof(observationId));
        if (totalCreditLimit is { } total)
        {
            FinancialValueRules.EnsureNumeric19Scale4(total, nameof(totalCreditLimit));
        }

        if (availableCreditLimit is { } available)
        {
            FinancialValueRules.EnsureNumeric19Scale4(available, nameof(availableCreditLimit));
        }

        var utcConfirmation = confirmedAtUtc.ToUniversalTime();
        if (totalCreditLimit is { } confirmedTotal)
        {
            TotalCreditLimit = confirmedTotal;
            TotalCreditLimitCurrencyCode = currencyCode;
            TotalCreditLimitConfirmedAtUtc = utcConfirmation;
            TotalCreditLimitObservationId = observationId;
        }

        if (availableCreditLimit is { } confirmedAvailable)
        {
            AvailableCreditLimit = confirmedAvailable;
            AvailableCreditLimitCurrencyCode = currencyCode;
            AvailableCreditLimitConfirmedAtUtc = utcConfirmation;
            AvailableCreditLimitObservationId = observationId;
        }
    }

    /// <summary>Revalida identidade, ID opaco, moeda e limites monetários antes de cada gravação EF.</summary>
    public void ValidateForPersistence()
    {
        EnsureNonEmpty(Id, nameof(Id));
        EnsureNonEmpty(UserId, nameof(UserId));
        EnsureNonEmpty(ConnectionId, nameof(ConnectionId));
        FinancialValueRules.EnsureOpaqueExternalId(ExternalId, nameof(ExternalId));
        EnsureRequired(CurrencyCode, nameof(CurrencyCode));

        if (AvailableCreditLimit.HasValue)
        {
            FinancialValueRules.EnsureNumeric19Scale4(AvailableCreditLimit.Value, nameof(AvailableCreditLimit));
        }

        if (TotalCreditLimit.HasValue)
        {
            FinancialValueRules.EnsureNumeric19Scale4(TotalCreditLimit.Value, nameof(TotalCreditLimit));
        }
    }

    // A moeda é obrigatória, mas não se força BRL nem uma conversão monetária.
    private static void EnsureRequired(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("O valor é obrigatório.", parameterName);
        }
    }

    // UUIDs vazios não podem representar registros ou titulares.
    private static void EnsureNonEmpty(Guid value, string parameterName)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("O UUID não pode ser vazio.", parameterName);
        }
    }
}
