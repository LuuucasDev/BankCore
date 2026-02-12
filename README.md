A seguir está um README completo (do zero) para o seu projeto BankCore (core bancário em .NET), explicando como rodar, o que ele faz, como testar no Swagger, e fluxos PIX/BOLETO/CARTÃO com idempotência, outbox, holds e ledger.

Copie e cole esse conteúdo em um arquivo README.md na raiz do repositório.

BankCore — Core Bancário (Ledger + Pix/Boleto/Card mock)

Este projeto implementa um core bancário com:

Multi-tenant via header X-Tenant-Id

Ledger contábil (transações com débito/crédito)

Saldo com:

ledgerAmount (contábil)

reservedAmount (reservas/holds ativas)

availableAmount = ledger - reserved

Payments (Pix/Boleto/Card) com integração mock

Outbox Pattern para processamento assíncrono

Idempotência via header X-Idempotency-Key (Redis)

Stack

.NET (API ASP.NET Core)

PostgreSQL (persistência)

Redis (idempotência e replay de respostas)

Docker Compose (infra local)

Swagger/OpenAPI (testes)

1) Pré-requisitos

Docker Desktop instalado e rodando

.NET SDK 8.0 (recomendado) ou compatível com o projeto

Visual Studio / VS Code (opcional)

Verificar:

docker --version
docker compose version
dotnet --version

2) Como subir a infraestrutura (Postgres + Redis)

Na raiz do repo (onde está o docker-compose.yml):

docker compose up -d
docker compose ps


Você deve ver os containers db e redis como running.

Se quiser parar:

docker compose down

3) Como rodar a API

Entre na pasta do projeto (ajuste se necessário):

cd src/BankCore.Api
dotnet restore
dotnet build
dotnet run


A API vai mostrar no terminal a URL (ex.: http://localhost:5114).

Abra o Swagger:

http://localhost:5114/swagger

4) Multi-tenant: como funciona (obrigatório)

Todos os endpoints (exceto alguns admin/infra) exigem:

X-Tenant-Id: <GUID do tenant>

Sem isso, a API retorna 422.

Criar um tenant

No Swagger:

POST /tenants

{
  "name": "Meu Tenant"
}


A resposta retorna:

{
  "id": "GUID_DO_TENANT",
  "name": "Meu Tenant"
}


Copie esse id.

Como passar o X-Tenant-Id no Swagger

No Swagger, clique em Authorize e preencha o tenant.

5) Idempotência: como funciona

Alguns endpoints exigem o header:

X-Idempotency-Key: <string>

Isso garante que:

ao repetir a mesma requisição com a mesma chave, a API replay a mesma resposta,

e não executa novamente a operação.

Importante:

Para uma operação nova, use uma idempotency key nova

Para retry (repetir a mesma operação), reuse a mesma key

6) Conceitos do core (como um banco)
6.1 Ledger

Operações contábeis são lançadas no ledger com linhas de débito/crédito.

POST /ledger/transactions

recebe reference, description e lines

lines sempre tem no mínimo 2 linhas

cada linha tem:

accountId

side (Debit ou Credit)

amount

currency

O saldo contábil (ledgerAmount) é atualizado a partir desses lançamentos.

6.2 Balance (saldo)

Para uma conta, a API retorna:

ledgerAmount: saldo contábil

reservedAmount: soma de holds ativas (reservas)

availableAmount: ledgerAmount - reservedAmount

Endpoint:
GET /accounts/{accountId}/balance

6.3 Holds (reservas)

Reservas são usadas por métodos como Boleto e Card:

quando cria o pagamento, reserva o valor no devedor

quando liquida, a hold é capturada e sai do reserved

GET /holds?status=Active|Captured|Cancelled

Regra correta:

reservedAmount soma somente holds Active

holds Captured não entram mais no reserved

7) Endpoints principais
7.1 Tenants

POST /tenants cria um tenant

7.2 Customers

POST /customers cria cliente (dentro do tenant)

7.3 Accounts

POST /accounts cria conta

GET /accounts lista contas (quando disponível)

GET /accounts/{id}/balance saldo

7.4 Ledger

POST /ledger/transactions posta uma transação contábil

7.5 Payments (Pix/Boleto/Card)

POST /payments cria um pagamento

GET /payments?take=... lista pagamentos

7.6 Admin / Outbox

GET /admin/outbox?status=New lista eventos pendentes

POST /admin/outbox/process processa a fila (simula worker)

POST /admin/boletos/{paymentId}/paid marca boleto como pago (simula banco)

8) Fluxos de teste no Swagger (passo a passo)
8.1 Criar Tenant

POST /tenants

Copie o tenantId

No Swagger → Authorize → setar X-Tenant-Id

8.2 Criar contas Devedor e Credor

POST /accounts

Exemplo Devedor:

{
  "customerId": null,
  "code": "WALLET:BRL:DEBTOR",
  "name": "Devedor",
  "currency": "BRL",
  "type": "Asset"
}


Exemplo Credor:

{
  "customerId": null,
  "code": "WALLET:BRL:CREDITOR",
  "name": "Credor",
  "currency": "BRL",
  "type": "Asset"
}


Guarde os id das contas.

8.3 Funding (colocar dinheiro no Devedor)

Isso é um lançamento contábil: aumenta o devedor e reduz caixa interno.

POST /ledger/transactions
Header:

X-Idempotency-Key: idem_funding_0001

Body:

{
  "reference": "FUNDING:DEBTOR:1",
  "description": "Funding inicial",
  "lines": [
    { "accountId": "DEBTOR_ID", "side": "Debit",  "amount": 200.00, "currency": "BRL" },
    { "accountId": "INTERNAL_CASH_ID", "side": "Credit", "amount": 200.00, "currency": "BRL" }
  ]
}


Ver saldo:
GET /accounts/{DEBTOR_ID}/balance

Esperado:

ledgerAmount: 200

reservedAmount: 0

availableAmount: 200

9) PIX (liquidação imediata via outbox)
9.1 Criar PIX

POST /payments
Header:

X-Idempotency-Key: idem_pix_0001

{
  "method": "Pix",
  "reference": "PIX:1",
  "debtorAccountId": "DEBTOR_ID",
  "creditorAccountId": "CREDITOR_ID",
  "amount": 50.00,
  "currency": "BRL",
  "description": "Pix teste"
}


Status esperado:

Created

9.2 Processar outbox (liquidar)

POST /admin/outbox/process

Agora o ledger é postado e o payment muda para:

Settled

9.3 Ver saldos

Devedor:

ledger: 150
Credor:

ledger: 50

10) BOLETO (reserva + pagamento assíncrono)
10.1 Criar boleto (cria HOLD)

POST /payments
Header:

X-Idempotency-Key: idem_boleto_0001

{
  "method": "Boleto",
  "reference": "BOLETO:1",
  "debtorAccountId": "DEBTOR_ID",
  "creditorAccountId": "CREDITOR_ID",
  "amount": 30.00,
  "currency": "BRL",
  "description": "Boleto teste"
}


Esperado:

payment Created

holdId preenchido

Saldo do devedor agora:

ledger não muda

reserved aumenta 30

available diminui 30

GET /accounts/{DEBTOR_ID}/balance:

reservedAmount: 30

10.2 Simular pagamento do boleto

POST /admin/boletos/{paymentId}/paid

Isso cria evento BOLETO_PAID na outbox.

10.3 Processar outbox (liquidar)

POST /admin/outbox/process

Agora:

ledger settlement (devedor ↓, credor ↑)

hold capturada (Captured)

reservedAmount volta para 0

payment vira Settled

11) CARD (reserva + liquidação mock)

Semelhante ao boleto:

cria hold

ao processar outbox, liquida e captura hold

12) Diagnóstico e troubleshooting
12.1 “Header X-Tenant-Id obrigatório”

Você esqueceu de setar no Swagger (Authorize) ou no curl.

12.2 “Idempotency replay” não muda nada

Se você repetir uma operação com a mesma X-Idempotency-Key, ele retorna a mesma resposta e não executa de novo.

12.3 Reserved não volta pra 0

Verifique holds:

GET /holds?status=Active

GET /holds?status=Captured

E verifique se BalanceService soma apenas HoldStatus.Active.

13) Comandos úteis
Infra
docker compose ps
docker compose logs -f
docker compose down

API
dotnet restore
dotnet build
dotnet run

14) Roadmap (próximos passos)

Worker real (HostedService) para processar outbox automaticamente

Expiração automática de boletos

Extrato bancário (statement)

Estorno / chargeback

Integração real com provedores (Pix/Boleto/Card)