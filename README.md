# SenCloud

[![CI](https://github.com/WathsalaSenarath/sencloud/actions/workflows/ci.yml/badge.svg)](https://github.com/WathsalaSenarath/sencloud/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![Next.js 16](https://img.shields.io/badge/Next.js-16-black)
![Kubernetes](https://img.shields.io/badge/Kubernetes-k3s-326CE5)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

**A self-hosted deployment platform: give it a Git repository, get a live URL on Kubernetes.**

![SenCloud demo: deploying an app from a Git URL](docs/images/demo.gif)

SenCloud clones your repository, builds a Docker image from its `Dockerfile`, loads it into a Kubernetes cluster and exposes it at `http://<app>.127.0.0.1.nip.io`, while recording every deployment with its full build log. It's a small, local version of what platforms like Heroku do behind the scenes, built to learn cloud-native engineering end to end.

## Features

- **Deploy from Git**: paste an `https` repository URL; the build runs in the background and the API answers immediately (`202 Accepted`).
- **Deploy a ready-made image**, such as `nginx`.
- **Live dashboard**: app statuses refresh automatically (Building → Deploying → Running / Failed).
- **Deployment history**: every attempt with its commit, image, duration and outcome.
- **Build logs**: every `git` / `docker` / `k3d` command and its output, followed live while a build runs.
- **Runtime logs**: the running app's output, read from Kubernetes.
- **Safe redeploys**: a failed redeploy leaves the previous version serving traffic.
- **Clean errors**: every error is an RFC 9110 ProblemDetails response; Kubernetes outages return `502`.

## Screenshots

| Apps | App details, history and build log |
|---|---|
| ![SenCloud dashboard](docs/images/dashboard.jpg) | ![App detail page](docs/images/app-detail.jpg) |

## Architecture

```mermaid
flowchart LR
    Dev([Developer]) --> Dashboard["SenCloud Dashboard<br/>Next.js · TypeScript"]
    Dashboard -- "/api proxy" --> Engine["SenCloud Engine<br/>ASP.NET Core · .NET 10"]
    Engine <--> DB[("PostgreSQL<br/>apps · deployments")]
    Engine -- "queue build" --> Worker["Build worker<br/>BackgroundService"]
    Worker -- "git clone · docker build<br/>k3d image import" --> K8s
    Engine -- "Deployment · Service · Ingress<br/>(server-side apply)" --> K8s["Kubernetes<br/>k3d / k3s"]
    K8s --> Traefik["Traefik ingress"]
    Traefik -- "name.127.0.0.1.nip.io" --> Users([App users])
```

**A Git deployment, step by step**

1. `POST /apps` validates the request, saves the app and a `Deployment` row, queues it and returns `202 Accepted` with a link to follow progress.
2. The background worker clones the repository (shallow), tags the image with the commit ID (for example `sencloud/my-app:14bbc10`), builds it and imports it into the cluster, saving each command's output to the build log.
3. It applies a Deployment, a Service and an Ingress with Kubernetes server-side apply, then marks the deployment `Succeeded` (or `Failed`, with the reason).
4. Traefik routes `http://my-app.127.0.0.1.nip.io` to the app.

## Tech stack

| Area | Technologies |
|---|---|
| API (SenCloud Engine) | C#, ASP.NET Core minimal APIs, .NET 10, EF Core 10, Npgsql, Kubernetes C# client |
| Database | PostgreSQL 17 (Docker Compose) |
| Dashboard | Next.js 16, React 19, TypeScript, Tailwind CSS 4, SWR |
| Platform | Docker, Kubernetes (k3d / k3s), Traefik |
| Quality | xUnit, ESLint, GitHub Actions CI, Dependabot, secret scanning |

## Getting started

### Prerequisites

Linux, macOS or Windows with WSL 2, plus Docker, [k3d](https://k3d.io), kubectl, the .NET 10 SDK and Node.js (LTS).

### 1. Cluster and database

```bash
k3d cluster create sencloud -p "80:80@loadbalancer" -p "443:443@loadbalancer"
cp .env.example .env            # then set your own local POSTGRES_PASSWORD
docker compose up -d
```

### 2. API

```bash
dotnet user-secrets set "ConnectionStrings:SenCloud" \
  'Host=localhost;Port=5432;Database=sencloud;Username=sencloud;Password=<your password>' --project api
dotnet tool install --global dotnet-ef --version 10.0.15
dotnet ef database update --project api
dotnet run --project api        # http://localhost:5196
```

### 3. Dashboard

```bash
cd dashboard
npm ci
npm run dev                     # http://localhost:3000
```

Open http://localhost:3000 and deploy a repository with a `Dockerfile`, for example [sencloud-sample-app](https://github.com/WathsalaSenarath/sencloud-sample-app).

## API

| Method | Endpoint | Description |
|---|---|---|
| `GET` | `/apps` | List apps |
| `GET` | `/apps/{name}` | Get one app |
| `POST` | `/apps` | Create from `image` (deploys now) or `gitUrl` (builds in the background) |
| `POST` | `/apps/{name}/deploy` | Redeploy, or rebuild from the latest commit |
| `DELETE` | `/apps/{name}` | Remove the app from Kubernetes and the database |
| `GET` | `/apps/{name}/logs?tail=200` | Runtime logs of the running app |
| `GET` | `/apps/{name}/deployments` | Deployment history |
| `GET` | `/apps/{name}/deployments/{id}/log` | Build log of one deployment |

## Project structure

```
api/          SenCloud Engine: ASP.NET Core API, EF Core models and migrations, build and deploy services
dashboard/    SenCloud Dashboard: Next.js web UI
tests/        xUnit tests for validation, deployments and the command runner
.github/      GitHub Actions CI
```

## Running the tests

```bash
dotnet test
```

The tests run real `echo` / `printf` / `false` processes, so they need Linux, macOS or WSL. CI runs them on every pull request, alongside the dashboard's lint and build.

## Design decisions and known limitations

- **Names are Kubernetes DNS labels** (lowercase, digits, `-`, at most 63 characters), validated on the client and the server.
- **Git URLs must be `https`**, so `file://` and other protocols can't reach the build machine; commands run without a shell (`ArgumentList`).
- **Images are tagged with the commit ID**, so every running app is traceable to its source.
- **The build queue is in memory**: queued builds are lost if the API restarts. A durable queue or a workflow engine would remove this.
- **The "deployment in progress" check is check-then-act**; a database-level guarantee would make it airtight under simultaneous requests.
- **Local only for now**: k3d on one machine, plain HTTP via `nip.io`.

## Roadmap

- [ ] Kubernetes operator in Go (SenCloud Chassis)
- [ ] Durable deploy workflows with rollback (Temporal)
- [ ] Log pipeline (NATS + ClickHouse) and metrics (OpenTelemetry, Prometheus, Grafana)
- [ ] Scale-to-zero (KEDA)
- [ ] Image signing and scanning (cosign, Trivy)
- [ ] Authentication (Keycloak)
- [ ] Cloud deployment with Terraform and Argo CD
- [ ] AI explanations for failed builds

## License

[MIT](LICENSE)