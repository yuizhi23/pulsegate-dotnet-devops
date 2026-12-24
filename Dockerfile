# Stage 1: Build & Publish
FROM mcr.microsoft.com/dotnet/sdk:8.0-alpine AS build
WORKDIR /src

# Copy solution and project files first for better layer caching
COPY PulseGate.sln ./
COPY src/PulseGate.Api/PulseGate.Api.csproj src/PulseGate.Api/
COPY tests/PulseGate.Tests/PulseGate.Tests.csproj tests/PulseGate.Tests/
RUN dotnet restore

# Copy source and publish Release build
COPY . .
RUN dotnet publish src/PulseGate.Api/PulseGate.Api.csproj -c Release -o /app/publish --no-restore

# Stage 2: Minimal non-root runtime image
FROM mcr.microsoft.com/dotnet/aspnet:8.0-alpine AS runtime
WORKDIR /app

# Create non-root user for container security
RUN addgroup -S appgroup && adduser -S appuser -G appgroup

COPY --from=build /app/publish .
RUN chown -R appuser:appgroup /app

USER appuser

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
  CMD wget -qO- http://localhost:8080/health/live || exit 1

ENTRYPOINT ["dotnet", "PulseGate.Api.dll"]
