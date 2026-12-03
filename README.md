# PayFlow API

API REST para criar e consultar pagamentos de uma loja demonstrativa. A aplicação persiste as transações localmente em PostgreSQL e integra a criação com o ambiente de testes do gateway Juntos Se Faz.

> **Sandbox:** o gateway simula as operações, não persiste transações e não movimenta dinheiro real. O código Pix retornado é demonstrativo e não pode ser pago.

## Tecnologias

- .NET 10 e ASP.NET Core Web API
- Controllers e Swagger/OpenAPI
- PostgreSQL, Entity Framework Core e migrations
- HttpClient para integração com Juntos Se Faz
- Docker Compose
- xUnit para testes automatizados

## Arquitetura

O projeto mantém separação por responsabilidades:

- `PayFlow.Domain`: entidade `Payment`, métodos, estados e regras de domínio.
- `PayFlow.Application`: contratos, abstrações e orquestração do caso de uso de pagamentos.
- `PayFlow.Infrastructure`: repositório PostgreSQL, configuração do EF Core e cliente do gateway.
- `PayFlow.Api`: controllers, validação HTTP, Swagger e composição da aplicação.

O pagamento é gravado localmente como `Pending` antes da chamada ao gateway. Uma falha de integração é persistida como `Failed`; uma resposta válida do gateway atualiza o estado e a informação `Simulated`.

## Pré-requisitos

- .NET 10 SDK
- Docker Desktop com Docker Compose, ou PostgreSQL 17
- Credencial de staging do Juntos Se Faz para testar a integração

## Configuração local

Copie o arquivo `.env.example` para `.env` na raiz do repositório e use-o como referência para preencher a configuração local. O `.env` é carregado pela aplicação antes da configuração do ASP.NET Core. Variáveis já definidas no ambiente do processo têm precedência.

O arquivo `.env` é local, está ignorado pelo Git e não deve ser enviado ao repositório. Não armazene credenciais em `appsettings.json`.

O campo opcional `JuntosSeFaz__TestStatus` do `.env.example` permite simular `pending`, `approved`, `declined` ou `failed` **somente quando a aplicação está em Development**. Em outros ambientes esse valor não é enviado ao gateway; o cliente da API não pode escolher o estado do pagamento.

## Banco de dados

Inicie o PostgreSQL:

```bash
docker compose up -d postgres
```

O Compose disponibiliza PostgreSQL na porta `5432` com banco e credenciais locais demonstrativos definidos em [docker-compose.yml](./docker-compose.yml). Para usar uma instância própria, ajuste a conexão no `.env`.

Instale a ferramenta EF Core uma vez, se ainda não estiver disponível:

```bash
dotnet tool install --global dotnet-ef --version 10.0.0
```

Aplique as migrations antes de iniciar a API:

```bash
dotnet ef database update --project src/PayFlow.Infrastructure --startup-project src/PayFlow.Api
```

A migration inicial cria o schema quando o banco está vazio. Ela também reconhece a tabela `payments` criada pela versão anterior com `EnsureCreated` e adiciona a coluna `Simulated`, preservando os registros locais existentes.

Para criar uma migration após mudanças futuras no modelo:

```bash
dotnet ef migrations add NomeDaMigration --project src/PayFlow.Infrastructure --startup-project src/PayFlow.Api --output-dir Persistence/Migrations
```

## Executar a API

Na raiz do repositório:

```bash
dotnet restore
dotnet run --project src/PayFlow.Api
```

O perfil local inicia a aplicação em `http://localhost:5000` com ambiente `Development`.

Swagger UI: <http://localhost:5000/swagger>

## Endpoints

| Método | Rota | Descrição |
|---|---|---|
| `POST` | `/api/payments` | Cria pagamento no gateway e salva o resultado localmente |
| `GET` | `/api/payments` | Lista pagamentos com paginação e filtro opcional por status |
| `GET` | `/api/payments/{id}` | Consulta pagamento pelo ID interno (GUID) |
| `GET` | `/api/payments/reference/{reference}` | Consulta pagamento pela referência |

### Criar pagamento

```http
POST /api/payments
Content-Type: application/json
```

```json
{
  "customerName": "Maria Silva",
  "customerEmail": "maria@example.com",
  "amount": 149.90,
  "method": "Pix",
  "description": "Compra de produto digital"
}
```

Métodos aceitos: `Pix`, `CreditCard` e `DebitCard`. O valor deve ser positivo; nome, e-mail e descrição são validados.

Exemplo de resposta `201 Created`:

```json
{
  "id": "92c21af4-d842-47a3-bb65-ba4c01e26d4b",
  "reference": "PF-b93737faacca4e0b89555f859c343d76",
  "amount": 149.90,
  "currency": "BRL",
  "method": "Pix",
  "status": "Pending",
  "gatewayPaymentId": "payments_cfa6ecf10cd0c018",
  "pixCode": "SIMULATED_PIX_NOT_PAYABLE_payments_cfa6ecf10cd0c018",
  "failureReason": null,
  "createdAt": "2026-12-03T14:17:11.6917335+00:00",
  "updatedAt": "2026-12-03T14:17:12.5510459+00:00",
  "simulated": true
}
```

Os IDs e datas acima são exemplos. `simulated` informa que o gateway executou uma simulação; o código Pix não é pagável.

### Listar pagamentos

```http
GET /api/payments?page=1&pageSize=20&status=Pending
```

`page` começa em `1`; `pageSize` aceita valores de `1` a `100`. Filtros de status aceitos: `Pending`, `Approved`, `Declined` e `Failed`. Valores desconhecidos ou numéricos retornam `400 Bad Request`.

Exemplo de resposta `200 OK`:

```json
{
  "items": [],
  "totalCount": 0
}
```

### Consultar um pagamento

```http
GET /api/payments/92c21af4-d842-47a3-bb65-ba4c01e26d4b
GET /api/payments/reference/PF-b93737faacca4e0b89555f859c343d76
```

## Respostas HTTP

- `201 Created`: pagamento criado e resposta válida recebida do gateway. O status de negócio retornado pode ser `Pending`, `Approved`, `Declined` ou `Failed`.
- `200 OK`: consulta ou listagem concluída.
- `400 Bad Request`: dados, enum, filtro ou paginação inválidos.
- `404 Not Found`: pagamento local não encontrado.
- `502 Bad Gateway`: falha, timeout ou resposta inválida do gateway. A tentativa permanece registrada como `Failed`.

## Integração com Juntos Se Faz

A aplicação chama `POST /payments` em `https://www.juntosefaz.com.br/gateway/api/v1/` usando autenticação Bearer. O token é lido da configuração externa; o nome canônico da variável de ambiente é documentado no `.env.example`.

O sandbox retorna pagamentos simulados, incluindo o identificador do gateway, o estado e, para Pix, um código não pagável. O ambiente não mantém histórico: as consultas e filtros da PayFlow leem os registros armazenados no PostgreSQL local.

## Testes

Execute a suíte completa:

```bash
dotnet test PayFlow.sln
```

Os testes cobrem criação válida, rejeição de valores inválidos e atualização do status a partir da resposta do gateway. Antes da entrega, também valide manualmente os cenários de integração no Swagger com um token de staging válido. Recomenda-se acrescentar testes de integração para o fluxo HTTP e falhas do gateway.


## Utilização de Inteligência Artificial

Durante o desenvolvimento deste projeto, utilizei ferramentas de inteligência artificial como apoio:

ChatGPT: apoio na interpretação dos requisitos do desafio, planejamento da estrutura da aplicação, discussão de decisões arquiteturais, análise de possíveis soluções, identificação de problemas e elaboração da documentação.

GitHub Copilot: sugestões de código e auxílio durante a implementação e ajustes de componentes da aplicação.

O auxílio dessas ferramentas foi utilizado em diferentes etapas do desenvolvimento, incluindo a estruturação da API, integração com o gateway de pagamentos, validações, tratamento de erros, persistência e testes automatizados.

As sugestões geradas foram analisadas e adaptadas ao contexto do projeto, em vez de serem consideradas automaticamente corretas. A implementação foi revisada e ajustada ao longo do desenvolvimento.

A responsabilidade pelas decisões técnicas, pelo resultado final e pela compreensão do código é minha. Estou preparado para explicar as escolhas realizadas e os principais fluxos da aplicação.
