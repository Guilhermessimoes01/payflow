# PayFlow API

API REST para criação e consulta de pagamentos, construída em ASP.NET Core, com persistência local em PostgreSQL e integração com o gateway Juntos Se Faz em ambiente staging.

> **Importante:** o gateway de staging simula as operações e não persiste transações. O PayFlow mantém seu próprio histórico no PostgreSQL. Os códigos Pix retornados são demonstrativos e não podem ser pagos.

## Stack

- .NET 10 / ASP.NET Core Web API
- Controllers para a camada HTTP (MVC)
- DDD pragmático + separação em Domain, Application, Infrastructure e API
- PostgreSQL + Entity Framework Core
- HttpClient para integração com Juntos Se Faz
- Swagger / OpenAPI
- Docker Compose

## Arquitetura

```text
src/
  PayFlow.Domain/          # Entidades, enums e regras de domínio
  PayFlow.Application/     # Casos de uso, contratos e abstrações
  PayFlow.Infrastructure/  # EF Core, repositórios e gateway externo
  PayFlow.Api/             # Controllers, Swagger e composição da aplicação
```

O controller não contém regras de negócio. O fluxo de criação é orquestrado pelo serviço de aplicação. A transação é persistida localmente como pendente antes da chamada externa; em caso de falha de integração, o registro é atualizado para Failed, preservando o histórico da tentativa.

## Pré-requisitos

- .NET 10 SDK
- Docker Desktop (ou PostgreSQL 17 local)
- Token de staging do Juntos Se Faz

## Configuração

1. Copie `.env.example` para `.env` como referência.
2. Configure `JUNTOSSEFAZ_TOKEN` no ambiente em que a API será executada. A aplicação lê `JuntosSeFaz:Token`, que pode ser sobrescrito pela variável `JuntosSeFaz__Token` (ou configure `JuntosSeFaz__Token` diretamente).
3. Ajuste `ConnectionStrings__DefaultConnection` se necessário.

Windows, PowerShell:

```powershell
$env:JuntosSeFaz__Token = "SEU_TOKEN_STAGING"
```

Windows, Prompt de Comando:

```bat
set JuntosSeFaz__Token=SEU_TOKEN_STAGING
```

Linux/macOS:

```bash
export JuntosSeFaz__Token="SEU_TOKEN_STAGING"
```

A variável pertence ao ambiente do processo. Nenhum token deve ser salvo em `appsettings.json`, no repositório ou no código-fonte.

Não commite tokens ou credenciais.

## Executando

Suba o PostgreSQL:

```bash
docker compose up -d
```

Restaure e execute a API:

```bash
dotnet restore
dotnet run --project src/PayFlow.Api
```

Swagger UI (Development): `http://localhost:5000/swagger`

A aplicação cria o schema inicial automaticamente para facilitar a avaliação local. Em uma aplicação de produção, substitua `EnsureCreated` por migrations EF Core executadas como etapa de deploy.

## Endpoints

| Método | Rota | Descrição |
|---|---|---|
| POST | `/api/payments` | Cria pagamento no gateway e persiste o resultado |
| GET | `/api/payments` | Lista pagamentos locais, com paginação e filtro por status |
| GET | `/api/payments/{id}` | Consulta por ID interno (GUID) |
| GET | `/api/payments/reference/{reference}` | Consulta por referência |

### Criar pagamento

```http
POST /api/payments
Content-Type: application/json
```

```json
{
  "customerName": "João Silva",
  "customerEmail": "joao@example.com",
  "amount": 149.90,
  "method": "Pix",
  "description": "Compra de produto digital"
}
```

Métodos aceitos: `Pix`, `CreditCard` e `DebitCard`.

O gateway recebe `amount`, `currency`, `reference`, `method` e `description`. A resposta inclui o identificador do gateway, status simulado e, para Pix, o código demonstrativo.

### Listagem

```http
GET /api/payments?page=1&pageSize=20&status=Pending
```

Status aceitos para filtro: `Pending`, `Approved`, `Declined`, `Failed`.

## Status HTTP

- `201 Created`: pagamento criado e processado pelo gateway.
- `200 OK`: consulta/listagem.
- `400 Bad Request`: payload inválido ou paginação inválida.
- `404 Not Found`: pagamento local não encontrado.
- `502 Bad Gateway`: falha de integração com o gateway.

## Integração de pagamento

Base URL: `https://www.juntosefaz.com.br/gateway/api/v1/`

A aplicação envia `POST /payments` com autenticação `Authorization: Bearer <token>`. A resposta do gateway é mapeada para o domínio e persistida localmente.

A documentação do Sandbox informa que:
- as chamadas são simuladas;
- não há persistência de transações no gateway;
- o token é obrigatório;
- o gateway pode retornar `pending`, `approved`, `declined` ou `failed`;
- para Pix, o código retornado é apenas demonstrativo.

Documentação: https://www.juntosefaz.com.br/gateway/docs

## Testes

Execute os testes de domínio:

```bash
dotnet test
```

Os testes cobrem criação válida, rejeição de valores inválidos e atualização do status a partir da resposta do gateway. Antes da entrega, também valide manualmente os cenários de integração no Swagger com um token de staging válido. Recomenda-se acrescentar testes de integração para o fluxo HTTP e falhas do gateway.

## Uso de IA

A IA foi utilizada como apoio à estruturação inicial do projeto, geração de código boilerplate, revisão da arquitetura e elaboração da documentação. O código deve ser revisado, executado e validado pelo candidato antes da entrega. O candidato deve compreender e conseguir explicar as decisões e os fluxos implementados.

## Próximos aprimoramentos recomendados

- Adicionar testes automatizados (domínio, serviço e integração HTTP).
- Implementar idempotência no endpoint de criação.
- Adicionar logs estruturados e correlation ID.
- Criar migrations EF Core e substituir `EnsureCreated` no fluxo final.
- Validar o status informado nos filtros e padronizar respostas de erro.
