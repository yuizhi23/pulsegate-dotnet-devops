# PulseGate — API Uptime & Latency Monitor (.NET 8 + DevOps)

**PulseGate** adalah aplikasi **API Uptime & Latency Monitor** berbasis **.NET 8 (C#)** yang dilengkapi **Web Dashboard**, **Background Health Prober**, **Prometheus Metrics**, **Docker Compose**, **GitHub Actions CI/CD**, **Kubernetes**, dan **Terraform**.

Cocok sebagai portofolio untuk transisi dari **Software Engineer / Backend (.NET / C# API)** ke **DevOps / SRE**.

## Fitur Utama

1. **Web Dashboard (`/` via `wwwroot/index.html`)**
   - Tambah/hapus endpoint API yang ingin dimonitor
   - Lihat status `Up` / `Down`, HTTP status code, dan latency (ms) secara real-time
   - Tombol **Probe** manual + auto-check tiap 30 detik lewat `BackgroundService`
2. **Backend .NET 8 API (`src/PulseGate.Api/`)**
   - REST API (`/api/targets`, `/api/targets/{id}/probe`, `/api/targets/{id}/history`, `/swagger`)
   - **Health Probes** Kubernetes: `/health/live` & `/health/ready`
   - **Prometheus Metrics** (`/metrics`): `pulsegate_target_up` dan `pulsegate_target_latency_ms`
   - **Structured JSON Logging** (`AddJsonConsole`)
3. **Automated Tests (`tests/PulseGate.Tests/`)**
   - Integration tests dengan `xUnit` + `WebApplicationFactory<Program>`
4. **DevOps Stack**
   - **Docker & Compose**: Multi-stage Alpine image (non-root `appuser`) + Prometheus + Grafana
   - **CI/CD (`.github/workflows/ci-cd.yml`)**: Build, test, push ke `ghcr.io`, dan Trivy security scan
   - **Kubernetes (`k8s/`)**: Deployment, Service, ConfigMap, HPA
   - **Terraform (`infra/terraform/`)**: Azure Resource Group, ACR, dan AKS

## Cara Menjalankan

### Local Full Stack (Docker Compose)
```bash
docker compose up --build
```
- **PulseGate Web Dashboard**: `http://localhost:8080`
- **Swagger API**: `http://localhost:8080/swagger`
- **Prometheus**: `http://localhost:9090`
- **Grafana**: `http://localhost:3000` (`admin` / `admin`)

### Local via .NET CLI
```bash
dotnet test PulseGate.sln
dotnet run --project src/PulseGate.Api/PulseGate.Api.csproj
```
