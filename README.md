<div align="center">

# 🏦 BankCore

**A multi-tenant core banking API in .NET: double-entry ledger, holds, PIX / boleto / card payments, outbox, idempotency, and a read-only AI assistant that customers and agents can talk to.**

[![CI](https://github.com/LuuucasDev/BankCore/actions/workflows/ci.yml/badge.svg)](https://github.com/LuuucasDev/BankCore/actions/workflows/ci.yml)
![.NET](https://img.shields.io/badge/.NET-10_LTS-512BD4?logo=dotnet)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-17-4169E1?logo=postgresql&logoColor=white)
![Redis](https://img.shields.io/badge/Redis-7-DC382D?logo=redis&logoColor=white)
![Claude](https://img.shields.io/badge/AI-Claude_(Anthropic)-D97757)
![MCP](https://img.shields.io/badge/MCP-server-000000)
![License](https://img.shields.io/badge/license-MIT-blue)

</div>

---

## Overview

BankCore models how money actually moves inside a bank or payment institution:

- Every movement is a **double-entry transaction** in the ledger: debits must equal credits, or it is rejected.
- Balances separate the **ledger amount** (accounting truth) from the **reserved amount** (active holds), so `available = ledger − reserved`.
- **Payments** (PIX, boleto, card) reserve funds with holds, settle through a provider (mocked) and can be reversed.
- Side effects go through a **transactional outbox** processed by a background worker.
- Operations that move money are **idempotent** (`X-Idempotency-Key`): retries replay the stored response instead of charging twice.
- Every request is isolated by tenant (`X-Tenant-Id`).

On top of that core, an **AI assistant** answers questions like *"why is my available balance lower than my balance?"*. It only uses read-only, tenant-scoped tools over the ledger, and the same tools are available to external agents through an **MCP server**.

## 🏗️ Architecture

```mermaid
flowchart LR
    C([Client app]) -->|REST + X-Tenant-Id| API
    A([Claude Desktop / agents]) -->|MCP /mcp| MCP

    subgraph BankCore.Api
        API[Controllers]
        AS[AI Assistant<br/>/assistant/ask]
        MCP[MCP server]
        T{{BankingTools<br/>read-only · tenant + customer scoped}}
        L[LedgerService<br/>double-entry]
        H[HoldService]
        P[PaymentService]
        B[BalanceService]
        O[[OutboxWorker]]
        BE[[BoletoExpiryWorker]]
    end

    API --> L & H & P & B
    AS --> T
    MCP --> T
    T --> B
    P --> H --> B
    L --> B
    P --> OB[(Outbox)]
    O --> OB
    L & H & P & B --> DB[(PostgreSQL)]
    AS <--> Claude[(Claude)]
```

### Core concepts

| Concept | Rule enforced in code |
|---|---|
| **Ledger transaction** | At least 2 lines; for each currency Σ debits = Σ credits; amounts > 0; accounts must belong to the tenant |
| **Balance** | `ledgerAmount` changes only through posted transactions; `reservedAmount` = sum of **Active** holds only |
| **Hold** | Created only if `available ≥ amount`; captured on settlement, cancelled on failure/expiry |
| **Payment** | `Created → Settled → Reversed` (only settled payments can be reversed); expired boletos release their hold |
| **Outbox** | Events written with the business change; a worker locks, publishes and retries them |
| **Idempotency** | `(tenant, scope, key)` unique; the original response is stored and replayed on retry |

## 🤖 AI assistant

```http
POST /assistant/ask
X-Tenant-Id: 6f1c…
{ "question": "Qual é o meu saldo disponível?", "customerId": "a3b9…" }
```

```json
{
  "answer": "Alice checking: saldo disponível R$ 650,00 (R$ 200,00 reservado por pagamentos pendentes).",
  "steps": [ { "tool": "list_accounts", "arguments": "{}", "resultPreview": "[{\"code\":\"ALICE-001\",\"ledgerBalance\":850,\"reserved\":200,\"available\":650}]" } ],
  "generatedBy": "demo"
}
```

How it stays safe:

- **Read-only tools:** `list_accounts`, `get_statement`, `list_payments`. The model can't move money, by construction.
- **Authorization in code, not in the prompt:** tools are instantiated for one tenant and, optionally, one customer. Asking for someone else's account throws, whatever the prompt says.
- **Numbers come from the ledger:** the model only phrases them. Every tool call is returned in `steps` for auditing.
- **Works without an API key:** an offline assistant routes intents to the same tools (`generatedBy: "demo"`).

### MCP

The same tools are exposed at `/mcp` (streamable HTTP). Headers carry the scope: `X-Tenant-Id` (required) and `X-Customer-Id` (optional).

```json
{ "mcpServers": { "bankcore": { "type": "http", "url": "http://localhost:8080/mcp", "headers": { "X-Tenant-Id": "<tenant-guid>" } } } }
```

## 🚀 Run it

```bash
git clone https://github.com/LuuucasDev/BankCore.git && cd BankCore
ANTHROPIC_API_KEY=sk-ant-... docker compose up --build   # PostgreSQL + Redis + API (key optional)
```

Open **http://localhost:8080** for the API reference (Scalar). Migrations run on startup.

Quick tour: `POST /tenants` → `POST /customers` → `POST /accounts` → `POST /ledger/transactions` (fund the account) → `POST /payments` (PIX/boleto/card) → `GET /accounts/{id}/statement` → `POST /assistant/ask`.

## 📡 Main endpoints

| Area | Endpoints |
|---|---|
| Tenants / customers / accounts | `POST,GET /tenants` · `POST,GET /customers` · `POST,GET /accounts` · `GET /accounts/{id}/balance` |
| Ledger | `POST /ledger/transactions` · `GET /ledger/transactions[/{id}]` |
| Statement | `GET /accounts/{id}/statement?from&to&take&order` (opening balance + running balance) |
| Holds | `GET /holds?status=` |
| Payments | `POST /payments` · `GET /payments[/{id}]` · `POST /payments/{id}/reverse` |
| Operations | `GET /admin/health` · `GET /admin/outbox` · `POST /admin/outbox/process` · `POST /admin/boletos/{id}/paid` |
| AI | `POST /assistant/ask` · `POST /mcp` |

## 🧪 Tests

`dotnet test BankCore.sln`: 12 tests.

- **Ledger invariants:** unbalanced transactions rejected, every transaction sums to zero.
- **Holds:** a hold reduces available but not ledger balance, and a hold larger than available is rejected.
- **Assistant security:** customer scope, cross-customer and cross-tenant access denied.
- **Assistant data:** statement and payment figures come from the ledger, and the offline assistant explains holds.
- **End to end:** assistant endpoint and MCP `tools/list` over HTTP, plus the OpenAPI document with the tenant header.

## 🛠️ Tech stack

**.NET 10 (LTS)** · ASP.NET Core · EF Core 10 + **PostgreSQL** (migrations) · Redis · BackgroundServices (outbox, boleto expiry) · OpenAPI + Scalar · **Anthropic C# SDK** + **Microsoft.Extensions.AI** (function calling) · **Model Context Protocol** · xUnit v3 · Docker Compose · GitHub Actions

## 🗺️ Roadmap

- [ ] Real PSP integration for PIX (DICT key lookup, QR codes)
- [ ] Authentication (OAuth2/JWT) mapping users to tenant + customer scope
- [ ] Testcontainers integration tests against PostgreSQL
- [ ] Assistant evals with a labeled set of banking questions

## 📄 License

MIT. See [LICENSE](LICENSE).

---

<div align="center">
Built by <a href="https://github.com/LuuucasDev">Lucas Alves</a> · Back-end engineer (C#/.NET, Python) with production experience in PIX, card and boleto payments
</div>
