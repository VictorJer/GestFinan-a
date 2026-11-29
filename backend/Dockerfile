# O estágio SDK segue o pin de global.json e a imagem oficial Linux conferida para esta revisão.
FROM mcr.microsoft.com/dotnet/sdk:10.0.402@sha256:747cbade5bfd918a175ac32f8f1d931edec2c7d0d5397a3de72eaef1ac1f66d2 AS build
WORKDIR /src

# Os manifests entram antes dos fontes para reutilizar cache sem relaxar os lock files.
COPY global.json ./
COPY backend/Directory.Build.props ./backend/
COPY backend/Finora.Api/Finora.Api.csproj backend/Finora.Api/packages.lock.json ./backend/Finora.Api/
COPY backend/Finora.Application/Finora.Application.csproj backend/Finora.Application/packages.lock.json ./backend/Finora.Application/
COPY backend/Finora.Domain/Finora.Domain.csproj backend/Finora.Domain/packages.lock.json ./backend/Finora.Domain/
COPY backend/Finora.Infrastructure/Finora.Infrastructure.csproj backend/Finora.Infrastructure/packages.lock.json ./backend/Finora.Infrastructure/

# Impede que uma imagem SDK incompatível passe silenciosamente pela restauração.
RUN test "$(dotnet --version)" = "10.0.402"

# O restore bloqueado usa as versões já registradas nos arquivos packages.lock.json.
RUN dotnet restore backend/Finora.Api/Finora.Api.csproj --locked-mode

# Inclui somente os quatro projetos necessários à API, conforme o allowlist do contexto.
COPY backend/Finora.Api/ ./backend/Finora.Api/
COPY backend/Finora.Application/ ./backend/Finora.Application/
COPY backend/Finora.Domain/ ./backend/Finora.Domain/
COPY backend/Finora.Infrastructure/ ./backend/Finora.Infrastructure/

# Publica Release framework-dependent; segredos e configuração operacional não entram no build.
RUN dotnet publish backend/Finora.Api/Finora.Api.csproj --configuration Release --no-restore --output /app/publish /p:UseAppHost=false

# O runtime contém apenas ASP.NET Core compatível com net10.0 e os artefatos publicados.
FROM mcr.microsoft.com/dotnet/aspnet:10.0.13@sha256:8af87eba5e7cdafb1514d7388be287365da97c132509e84dfe252ffd552398ca AS runtime
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

# O processo recebe apenas a saída de publish e executa com a identidade não privilegiada da imagem.
COPY --from=build --chown=app:app /app/publish ./
USER app

# O formato exec mantém dotnet como processo principal para receber sinais do runtime de contêiner.
ENTRYPOINT ["dotnet", "Finora.Api.dll"]
