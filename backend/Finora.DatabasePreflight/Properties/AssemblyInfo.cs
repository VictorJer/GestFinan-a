using System.Runtime.CompilerServices;

// Expõe os testes de integração locais ao núcleo read-only, mantendo a validação de destino pública como única entrada operacional.
[assembly: InternalsVisibleTo("Finora.Api.Tests")]
