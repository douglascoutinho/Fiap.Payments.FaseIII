# Fiap.Payments

API de **pagamentos** da plataforma Fiap Cloud Games. Ela recebe os pedidos de compra feitos no catálogo, **simula o pagamento** (80% aprovado e 20% reprovado) e publica o resultado para o catálogo (que coloca o jogo na biblioteca do usuário) e para a Azure Function de notificações (que envia o e-mail).

| O que faz | Como |
|---|---|
| Recebe os pedidos de compra | Consome a fila `queue-order-placed` do **Azure Storage Queue** |
| Simula o pagamento | `SimuladorPagamento` (80% aprovado, 20% reprovado) |
| Avisa o catálogo | Publica em `catalogo-payment-processed-event` |
| Avisa as notificações | Publica em `notificacao-payment-processed-event` (consumida pela Azure Function) |
| Histórico dos pagamentos | **MongoDB** (NoSQL), com o driver oficial `MongoDB.Driver` |
| Consulta do histórico | `GET /api/Evento`, protegido por **JWT** gerado pela API de usuários (perfil `Administrador`) |

## Sumário

1. [Arquitetura](#arquitetura)
2. [Estrutura do projeto](#estrutura-do-projeto)
3. [Pré-requisitos](#pré-requisitos)
4. [Início rápido (Docker Compose)](#início-rápido-docker-compose)
5. [Executando sem container (dotnet run)](#executando-sem-container-dotnet-run)
6. [Usando a API](#usando-a-api)
7. [Configuração](#configuração)
8. [Fluxo de compra e filas do Azure](#fluxo-de-compra-e-filas-do-azure)
9. [Eventos no MongoDB](#eventos-no-mongodb)
10. [Docker: build e publicação da imagem](#docker-build-e-publicação-da-imagem)
11. [Executando no Kubernetes](#executando-no-kubernetes)
12. [Problemas comuns](#problemas-comuns)
13. [Pontos de atenção](#pontos-de-atenção)

## Arquitetura

```
 Catálogo ──▶ queue-order-placed ──▶ ┌──────────────────────┐ ──▶ catalogo-payment-processed-event ───▶ Catálogo
                                     │  Fiap.Payments.Api   │
                                     │  (ASP.NET Core 8)    │ ──▶ notificacao-payment-processed-event ─▶ Azure Function
                                     └──────────┬───────────┘                                           (e-mail)
                                                │
                                                ▼
                                             MongoDB (eventos dos pagamentos)
```

- A API **não tem banco relacional**. Toda a comunicação com as outras APIs é feita pelas filas do Azure.
- A mesma mensagem de resultado é publicada nas **duas** filas (catálogo e notificações). Antes, uma exchange do RabbitMQ fazia essa entrega.
- A gravação do evento no MongoDB não deixa o processamento mais lento. Se o MongoDB estiver fora do ar, o pagamento continua sendo processado e a falha vai para o log.
- A API de pagamentos **não gera tokens**: o login é feito na API de usuários.

## Estrutura do projeto

```
.
├── README.md
├── k8s/                          # Manifestos Kubernetes (aplicar em ordem numérica)
│   ├── 01-secret-payments-key.yaml
│   ├── 02-deployment-payments.yaml
│   ├── 03-svc-payments-api.yaml
│   └── 04-mongodb.yaml
└── src/
    ├── docker-compose.yml        # Ambiente local: Azurite + MongoDB + API
    ├── Fiap.Payments.sln
    ├── Fiap.Payments.Api/        # Consumidor da fila, Swagger, JWT, fila do Azure, Dockerfile
    ├── Fiap.Payments.Domain/     # Eventos, simulador e regras de domínio
    └── Fiap.Payments.Infra/      # Acesso ao MongoDB
```

## Pré-requisitos

| Para | Você precisa de |
|---|---|
| Qualquer caminho | [Git](https://git-scm.com/downloads) |
| Docker Compose (recomendado) | [Docker Desktop](https://www.docker.com/products/docker-desktop/) |
| Rodar sem container | [.NET SDK 8.0](https://dotnet.microsoft.com/download) e Docker (apenas para o MongoDB e o Azurite) |
| Kubernetes | [kubectl](https://kubernetes.io/docs/tasks/tools/) e um cluster local (Docker Desktop com Kubernetes ligado, kind ou minikube) |
| Consultar `/api/Evento` | Um token da API de usuários (`Fiap.Users`) |
| Fila no Azure real (opcional) | Uma conta de armazenamento do Azure. Sem ela, o projeto usa o emulador local (Azurite) |

## Início rápido (Docker Compose)

Sobe a API, o MongoDB e o emulador da fila (Azurite).

**1. Clone o repositório**

```bash
git clone https://github.com/douglascoutinho/<nome-do-repositorio>.git
cd <nome-do-repositorio>/src
```

**2. Suba o ambiente**

```bash
docker compose up --build -d
```

**3. Confira se está tudo no ar**

```bash
docker compose ps
docker compose logs -f api-payments
```

O log deve mostrar `Consumidor da fila 'queue-order-placed' iniciado.`

**4. Abra o Swagger**

http://localhost:8084/swagger/index.html

| Serviço | Endereço |
|---|---|
| Swagger da API | http://localhost:8084/swagger/index.html |
| MongoDB | `mongodb://localhost:27019` |
| Azurite (fila) | `http://127.0.0.1:10003/devstoreaccount1` |

> As portas do MongoDB (**27019**) e do Azurite (**10003**) são diferentes das usadas nos composes das APIs de usuários e de catálogo, e o compose tem nome próprio (`fiap-payments`). Assim, todas as APIs rodam ao mesmo tempo na mesma máquina.

**Comandos úteis**

```bash
docker compose down        # para os containers (mantém os dados do Mongo e do Azurite)
docker compose down -v     # para e apaga os volumes (Mongo e Azurite)
docker compose up --build -d api-payments   # recompila só a API depois de alterar o código
```

**Usando uma conta real do Azure em vez do emulador**

Defina a variável antes de subir (nunca coloque a string real em arquivo versionado):

```bash
# Linux / macOS
export AZURE_STORAGE_CONNECTION_STRING="<connection-string-da-conta>"
# Windows (PowerShell)
$env:AZURE_STORAGE_CONNECTION_STRING = "<connection-string-da-conta>"

docker compose up --build -d
```

**Trocando a chave do JWT**

O compose usa a chave de demonstração, a mesma das outras APIs. Para usar outra, defina `JWT_KEY` (mínimo de 16 caracteres) antes de subir, **igual à da API de usuários**.

## Executando sem container (dotnet run)

**1. Suba as dependências**

```bash
cd src
docker compose up -d mongo azurite
```

**2. Aponte a API para elas**

Guarde os valores nos *user secrets* (fora do repositório):

```bash
cd Fiap.Payments.Api
dotnet user-secrets set "MongoDb:ConnectionString" "mongodb://localhost:27019"
dotnet user-secrets set "AzureStorage:ConnectionString" "DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==;QueueEndpoint=http://127.0.0.1:10003/devstoreaccount1;"
```

A chave acima é a chave pública conhecida do Azurite, que só serve para o emulador.

**3. Rode a API**

```bash
dotnet run --launch-profile http
```

Swagger: http://localhost:5223/swagger. No Visual Studio, abra `Fiap.Payments.sln`, defina `Fiap.Payments.Api` como projeto de inicialização e pressione F5.

## Usando a API

A API de pagamentos trabalha sozinha, por fila: não existe endpoint para "pagar". O único endpoint de negócio consulta o histórico.

| Método e rota | Acesso | Descrição |
|---|---|---|
| `GET /api/Evento` | Administrador | Consulta os eventos gravados no MongoDB |
| `GET /api/Ambiente/Variavel-Secret-V2` | Público | Diagnóstico das variáveis de ambiente (não devolve nenhum segredo) |

### Obter o token (na API de usuários)

Com a API de usuários rodando (por exemplo, em `http://localhost:8081`), faça o login em `POST /api/Auth` e copie o token da resposta (válido por 30 minutos). No Swagger desta API, clique em **Authorize** e cole o token **com a palavra `Bearer` na frente**:

```
Bearer eyJhbGciOiJIUzI1NiIs...
```

> O token só é aceito se a chave (`Jwt:Key`) e o emissor (`Jwt:Issuer`, `Fiap.Cloud.Games`) forem os mesmos nas duas APIs.

## Configuração

Em variáveis de ambiente, o `:` do `appsettings` vira `__` (por exemplo, `MongoDb:ConnectionString` vira `MongoDb__ConnectionString`).

| Variável | Descrição | Padrão |
|---|---|---|
| `ASPNETCORE_URLS` | Endereço de escuta da API | `http://+:8084` (container) |
| `ASPNETCORE_ENVIRONMENT` | Ambiente da aplicação | `Development` |
| `Jwt__Key` | Chave de assinatura dos tokens (mínimo de 16 caracteres). **Igual à da API de usuários** | chave de demonstração |
| `Jwt__Issuer` | Emissor do token | `Fiap.Cloud.Games` |
| `AzureStorage__ConnectionString` | Connection string da conta de armazenamento das filas. Vazia, usa o Azurite (`UseDevelopmentStorage=true`) | vazia |
| `MongoDb__ConnectionString` | String de conexão do MongoDB | `mongodb://localhost:27017` |
| `MongoDb__Database` | Nome do banco no MongoDB | `fiap_payments` |
| `MongoDb__EventosCollection` | Nome da coleção de eventos | `eventos_pagamento` |

## Fluxo de compra e filas do Azure

| Fila | Quem publica | Quem consome | Para que serve |
|---|---|---|---|
| `queue-order-placed` | Catálogo | **API de pagamentos** | Pedido de compra aguardando pagamento |
| `catalogo-payment-processed-event` | **API de pagamentos** | Catálogo | Resultado do pagamento. Se aprovado, o jogo entra na biblioteca |
| `notificacao-payment-processed-event` | **API de pagamentos** | Azure Function de notificações | Resultado do pagamento, para enviar o e-mail |
| `queue-order-placed-poison` | **API de pagamentos** | (ninguém) | Pedidos inválidos ou que falharam 5 vezes |

As filas são criadas automaticamente. A API consulta a fila `queue-order-placed` a cada 2 segundos, e um pedido só sai dela depois de processado com sucesso. Se o processamento falhar (por exemplo, Azure fora do ar), o pedido volta para a fila e é tentado de novo, até 5 vezes.

**Formato do pedido** (publicado pelo catálogo, em JSON, texto puro)

```json
{
  "Key": "3f2b8f0e-1c1a-4c1e-9d55-0a7c3c1d9a11",
  "Event": "OrderPlacedEvent",
  "Data": {
    "IdUsuario": 1,
    "Nome": "Maria Silva",
    "Email": "maria@exemplo.com",
    "IdJogo": 1,
    "Preco": 99.9
  }
}
```

**Formato do resultado** (publicado nas duas filas de saída)

```json
{
  "Key": "3f2b8f0e-1c1a-4c1e-9d55-0a7c3c1d9a11",
  "Event": "PaymentProcessedEvent",
  "Data": {
    "IdUsuario": 1,
    "Nome": "Maria Silva",
    "Email": "maria@exemplo.com",
    "IdJogo": 1,
    "Preco": 99.9,
    "StatusPagamento": 1
  }
}
```

`StatusPagamento` é `1` (Aprovado) ou `2` (Reprovado).

**Testando o fluxo completo**

1. Suba as APIs de usuários, catálogo e pagamentos (e use a **mesma conta do Azure** nas três, senão elas não enxergam as mesmas filas). A Azure Function de notificações precisa apontar para essa mesma conta.
2. No catálogo, cadastre um jogo (`POST /api/Jogo`).
3. Faça o pedido (`POST /api/Biblioteca`).
4. Em poucos segundos: o log desta API mostra `Pedido recebido`, o jogo aparece em `GET /api/Biblioteca` (se aprovado), e a Function envia a notificação.

**Testando só esta API**

Com o [Azure Storage Explorer](https://azure.microsoft.com/products/storage/storage-explorer/), adicione o JSON do pedido na fila `queue-order-placed` (use o `IdJogo` de um jogo que exista no catálogo). Depois veja as mensagens que apareceram em `catalogo-payment-processed-event` e `notificacao-payment-processed-event`. Se o catálogo estiver rodando, ele consome a mensagem dele na hora.

**Conta real do Azure:** informe a connection string em `AzureStorage__ConnectionString`. Ela está no portal em *Conta de armazenamento → Segurança + rede → Chaves de acesso → Cadeia de conexão*.

## Eventos no MongoDB

Cada pedido gera documentos na coleção `eventos_pagamento` (banco `fiap_payments`):

| Tipo | Quando é gravado |
|---|---|
| `PedidoRecebido` | Ao ler um pedido da fila `queue-order-placed` |
| `PagamentoAprovado` | Quando a simulação aprova e o resultado é publicado |
| `PagamentoReprovado` | Quando a simulação reprova e o resultado é publicado |

O campo `Detalhes` traz a chave do pedido, o preço e o e-mail.

**Consultando pela API** (perfil `Administrador`)

```
GET /api/Evento?tipo=PagamentoAprovado&idJogo=1&idUsuario=1&de=2026-12-01&ate=2026-12-31&offSet=0&limit=50
```

Todos os filtros são opcionais. O `limit` aceita de 1 a 200 e o resultado vem do mais recente para o mais antigo.

**Consultando pelo terminal**

```bash
# Docker Compose
docker exec mongo-payments mongosh fiap_payments --quiet --eval "db.eventos_pagamento.find().sort({DataHora:-1}).limit(5).toArray()"

# Kubernetes
kubectl exec deploy/mongodb-deployment -- mongosh fiap_payments --quiet --eval "db.eventos_pagamento.find().sort({DataHora:-1}).limit(5).toArray()"
```

**Consultando pelo MongoDB Compass:** conecte em `mongodb://localhost:27019` (Docker Compose) ou, no Kubernetes, abra o túnel `kubectl port-forward svc/mongodb-svc 27017:27017` e conecte em `mongodb://localhost:27017`. Abra o banco `fiap_payments`.

## Docker: build e publicação da imagem

O `Dockerfile` usa **multi-stage build** (SDK 8.0 para compilar e runtime ASP.NET 8.0 na imagem final) e roda com o usuário não-root `app`, na porta `8084`.

O contexto de build é a **pasta `src`** (a que contém `Fiap.Payments.Api`, `Fiap.Payments.Domain` e `Fiap.Payments.Infra`):

```bash
cd src
docker build -f Fiap.Payments.Api/Dockerfile -t <seu-usuario-dockerhub>/src-api-payments:v4 .
docker login
docker push <seu-usuario-dockerhub>/src-api-payments:v4
```

Use uma **tag nova a cada publicação** (`v2`, `v3`...). Com a mesma tag, o Kubernetes pode continuar usando a imagem antiga.

## Executando no Kubernetes

### Passo 1: Secret com a conta do Azure Storage

O Deployment lê a connection string da fila de um Secret que **não está versionado**. É o **mesmo Secret** das APIs de usuários e de catálogo: se você já o criou no cluster, pule este passo. Sem ele, o pod fica em `CreateContainerConfigError`.

```powershell
# Windows (PowerShell): copie a connection string no portal e rode
$cs = (Get-Clipboard -Raw).Trim()
kubectl create secret generic azure-storage-credentials --from-literal=connection-string="$cs"
Remove-Variable cs
```

```bash
# Linux / macOS (cole a string quando o terminal pedir)
read -rs CS
kubectl create secret generic azure-storage-credentials --from-literal=connection-string="$CS"
unset CS
```

> O nome da chave precisa ser exatamente `connection-string`. **Use a mesma conta do Azure das outras APIs e da Function de notificações.**

### Passo 2: Ajuste a imagem

Em `k8s/02-deployment-payments.yaml`, troque a imagem pela que você publicou:

```yaml
image: <seu-usuario-dockerhub>/src-api-payments:v4
```

### Passo 3: Aplique os manifestos

```bash
kubectl apply -f k8s/
kubectl get pods,svc
```

| Arquivo | Recurso | Descrição |
|---|---|---|
| `01-secret-payments-key.yaml` | Secret `payments-key-credentials` | Chave do JWT (`Jwt__Key`), igual à da API de usuários |
| `02-deployment-payments.yaml` | Deployment `payments-api-deployment` | API na porta 8084, com readiness probe TCP |
| `03-svc-payments-api.yaml` | Service `payments-api` | `ClusterIP`, porta **8094** para o container 8084 |
| `04-mongodb.yaml` | Deployment `mongodb-deployment` e Service `mongodb-svc` | MongoDB 7 dentro do cluster, porta 27017 |
| *(criado no passo 1)* | Secret `azure-storage-credentials` | Connection string do Azure Storage |

> **MongoDB compartilhado:** o `04-mongodb.yaml` é igual ao das APIs de usuários e de catálogo. Se você já o aplicou em outro projeto, aplicar de novo não muda nada, e as APIs usam o mesmo servidor com bancos separados (`fiap_users`, `fiap_catalog` e `fiap_payments`).

### Passo 4: Verifique

```bash
kubectl get pods                                  # payments-api e mongodb em 1/1 Running
kubectl logs deploy/payments-api-deployment --tail=30
```

O log deve mostrar `Consumidor da fila 'queue-order-placed' iniciado.`

### Passo 5: Acesse da sua máquina

```bash
kubectl port-forward svc/payments-api 8094:8094
```

Swagger: http://127.0.0.1:8094/swagger/index.html

### Atualizando a API depois de uma alteração

```bash
cd src
docker build -f Fiap.Payments.Api/Dockerfile -t <seu-usuario-dockerhub>/src-api-payments:v3 .
docker push <seu-usuario-dockerhub>/src-api-payments:v3
kubectl set image deployment/payments-api-deployment container-payments-api=<seu-usuario-dockerhub>/src-api-payments:v3
kubectl rollout status deployment/payments-api-deployment
```

Atualize também a tag no `02-deployment-payments.yaml`.

### Removendo tudo

Para remover só os pagamentos, apague os arquivos `01` a `03`. O `kubectl delete -f k8s/` remove também o MongoDB, que as outras APIs podem estar usando.

### Comunicação entre serviços no cluster

| Serviço | Endereço no cluster | Porta do container |
|---|---|---|
| users-api | `http://users-api:8091` | 8081 |
| catalog-api | `http://catalog-api:8092` | 8082 |
| payments-api | `http://payments-api:8094` | 8084 |
| mongodb-svc | `mongodb-svc:27017` | 27017 |

> As APIs não se chamam por HTTP: a comunicação entre catálogo, pagamentos e notificações é toda pelas filas do Azure.

## Problemas comuns

| Sintoma | Causa provável | O que fazer |
|---|---|---|
| O catálogo publica o pedido, mas nada acontece | As APIs estão em contas do Azure diferentes, ou o consumidor desta API não subiu | Compare a conta (`GET /api/Ambiente/Variavel-Secret-V2` mostra o nome da conta) e veja o log desta API |
| Pedidos acumulando em `queue-order-placed` | A API de pagamentos está parada ou sem acesso ao Azure | Veja o log (`Falha ao consultar a fila`) e a connection string |
| Mensagem em `queue-order-placed-poison` | JSON inválido, mensagem sem `Data`, ou falha repetida 5 vezes | Veja o log da API, corrija e reenvie para a fila principal |
| O jogo entra na biblioteca, mas o e-mail não sai | A Function de notificações não lê `notificacao-payment-processed-event`, ou está em outra conta do Azure | Confira a fila no portal e os logs da Function |
| `GET /api/Evento` devolve **500** | A API não alcança o MongoDB (timeout de 3 s) | Confira o pod do Mongo e `MongoDb__ConnectionString` |
| **401** em `/api/Evento` com um token novo | `Jwt__Key` ou `Jwt__Issuer` diferentes entre as APIs, ou token expirado (30 min) | Use a mesma chave em todas as APIs e envie `Bearer <token>` |
| **403** em `/api/Evento` | O usuário tem perfil `Usuario` | Use um token de `Administrador` |
| Pod em `CreateContainerConfigError` | O Secret `azure-storage-credentials` não existe, ou a chave não se chama `connection-string` | Recrie o Secret como no passo 1 |
| Pod em `ImagePullBackOff` | A imagem ou a tag não existe no Docker Hub | Confira o `docker push` e o nome da imagem no Deployment |
| `docker build`: `COPY Fiap.Payments.Api/...: not found` | Contexto de build errado | Rode da pasta `src`, com o `.` no final do comando |
| `kubectl apply -f k8s/...: path does not exist` | Comando rodado na pasta errada | Rode na raiz do repositório, a pasta que contém `k8s` |
| `docker compose up`: porta já em uso | Outro container usa a 8084, 27019 ou 10003 | Pare o outro container ou mude a porta no `docker-compose.yml` |
| `Endpoints` do Service como `<none>` | O pod não está `Ready` | `kubectl describe pod` e confira o selector `app: svc-payments-api` |

## Pontos de atenção

Este é um projeto acadêmico. Antes de usar algo parecido em produção, revise:

- **Entrega "pelo menos uma vez":** se um pedido for entregue duas vezes (por exemplo, depois de uma falha de rede), ele é processado duas vezes. Como o status é sorteado, o catálogo pode receber dois resultados diferentes para o mesmo pedido. Para evitar, guarde a chave (`Key`) dos pedidos já processados e ignore as repetidas.
- **Pagamento simulado:** o resultado é sorteado (80% aprova). Não há integração com nenhum meio de pagamento real.
- **Segredos no repositório:** a chave de demonstração do JWT (`A506DE7F-...`) está no `appsettings.Development.json` e nos manifestos. Em produção, gere uma chave própria e crie o Secret por `kubectl create secret`, sem versionar.
- **Connection string do Azure:** nunca versione a string real. O `docker-compose.yml` só traz a chave pública conhecida do Azurite.
- **Dados não persistem no cluster:** o MongoDB usa `emptyDir`, e os eventos se perdem quando o pod é recriado.
- **Ambiente `Development` fixo:** o Dockerfile e o Deployment definem `ASPNETCORE_ENVIRONMENT=Development`, o que mantém o Swagger ligado. Em produção, use `Production`.
- **MongoDB sem senha:** adequado para o laboratório, já que só é acessível dentro do cluster ou pelo túnel.

## Licença

Veja o arquivo [LICENSE](LICENSE).
