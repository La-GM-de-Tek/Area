# AREA - Architecture

monolithe modulair , cut par fonctionnalité , noyau métier isolé , connecteurs enfichables

```mermaid
flowchart TD
    Web[Web React] -->|HTTP + OpenAPI| Server
    Mobile[Mobile Expo] -->|HTTP + OpenAPI| Server
    subgraph Server[Area.Server - ASP.NET Minimal APIs]
        Features[Features: Auth, Connections, Workflows, Runs, Catalog]
        Hooks[HookScheduler]
        Worker[RunWorker]
        Connectors[Connectors: GitHub, Discord, Gmail, YouTube, Weather, Timer]
        Infra[Infra: EF Core, chiffrement, rate limit]
    end
    Server --> Core[Area.Core: Engine, Templating, Validation, Retry, Ports]
    Server --> DB[(PostgreSQL + file des runs)]
```

## 1. Pourquoi

| Option                                 |  Verdict  | Pourquoi                                                                        |
| -------------------------------------- | :-------: | ------------------------------------------------------------------------------- |
| Monolithe modulaire par fonctionnalité |    OUI    | Un seul déploiement, 1 dossier par fonctionnalité / service                     |
| MVC                                    |    NON    | Range par type technique, un service éparpillé partout, pas de vue côté serveur |
| En couches classique                   |    NON    | Même problème que le MVC                                                        |
| Hexagonale partout                     | ATTENTION | Trop de cérémonie, gardée seulement pour connecteurs, chiffrement, horloge      |
| Microservices                          |    NON    | Trop lourd pour 4 personnes et 6 semaines                                       |

`Area.Core` dépend ni d'ASP.NET , ni d'EF , ni des SDK tiers
le compilateur le garantit , le moteur est testable seul

## 2. Arborescence

```
area/
├── server/
│   ├── Area.Core/
│   │   ├── Connectors/
│   │   ├── Workflows/
│   │   ├── Engine/
│   │   ├── Templating/
│   │   └── Ports/
│   ├── Area.Server/
│   │   ├── Features/{Auth,Connections,Workflows,Runs,Catalog}/
│   │   ├── Connectors/{GitHub,Discord,...}/
│   │   ├── Hooks/
│   │   ├── Worker/
│   │   ├── Infra/
│   │   └── Program.cs
│   └── Area.Tests/
├── web/src/{features,api,i18n,components}
├── mobile/src/{features,api,i18n,components}
├── docs/adr/
└── docker-compose.yml
```

## 3. Connecteurs

### EXEMPLE

```csharp
public interface IConnector
{
    string Id { get; }
    AuthKind Auth { get; }
    IReadOnlyList<ITrigger> Triggers { get; }
    IReadOnlyList<IReaction> Reactions { get; }
}

public interface ITrigger
{
    string Id { get; }
    ParamSchema Params { get; }
    IReadOnlyList<string> Outputs { get; }
    Task<PollResult> PollAsync(TriggerContext ctx, CancellationToken ct);
}

public interface IReaction
{
    string Id { get; }
    ParamSchema Params { get; }
    IReadOnlyList<string> Outputs { get; }
    Task<NodeOutput> ExecuteAsync(ReactionContext ctx, CancellationToken ct);
}
```

```mermaid
flowchart LR
    Program["Program.cs: AddConnector GitHubConnector"] --> Registry[ConnectorRegistry]
    Registry --> Catalog[Catalog endpoint]
    Registry --> Validation[Validation workflow]
    Registry --> Engine[Engine]
```

nouveau service = 1 dossier + 1 ligne
le connecteur reçoit un token déchiffré , ne touche pas la base

## 4. Workflow

```mermaid
flowchart LR
    T[trigger] --> M[main 0..n] --> C{condition ?}
    C -->|vrai| Then[then 0..n]
    C -->|faux| Else[else 0..n]
```

table `nodes` : `workflow_id , id , branch (main|then|else) , position , type , params jsonb`

- pas de max : `position` est un entier
- validation à l'enregistrement : 1 trigger, max 1 condition, `{{ x.key }}` pointe vers un noeud antérieur qui déclare `key`
- pas de graphe générique : cycles, fusions, conditions imbriquées impossibles par construction
- condition : `{ left, op, right }`, opérateurs fixes (`equals`, `contains`, `gt`, `lt`, `exists`)
- templating : remplacement de texte par regex, aucune évaluation

## 5. Hooks et exécution

```mermaid
sequenceDiagram
    participant S as HookScheduler
    participant C as Connecteur
    participant DB as PostgreSQL
    participant W as RunWorker
    S->>DB: triggers à poller
    S->>C: PollAsync(curseur)
    C-->>S: événements + curseur
    S->>DB: external_id déjà connus ?
    S->>DB: INSERT trigger_events + runs pending, curseur (1 transaction)
    W->>DB: 10 plus anciens pending
    W->>DB: UPDATE status = running WHERE status = pending
    W->>W: exécute les nœuds
    W->>DB: node_runs
```

- tout passe par EF Core (LINQ), aucun SQL écrit à la main ([ADR 5](docs/adr/ADR.md#5--deduplication-and-run-queue-through-ef-core-without-hand-written-sql))
- dédup : lecture des `external_id` connus puis insertion des nouveaux ; unique `(workflow_id, external_id)` en garantie finale, conflit `23505` -> rollback, repris au poll suivant
- prise d'un run : `ExecuteUpdate` conditionnel (`status = pending`), 1 ligne modifiée = run pris, 0 = candidat suivant
- polling plutôt que webhooks : pas besoin d'URL publique
- base comme file : pas de broker, plusieurs workers possibles

## 6. Retry / idempotence (ENG-RETRY)

```mermaid
stateDiagram-v2
    [*] --> pending
    pending --> running
    running --> succeeded
    running --> failed
    running --> retrying
    retrying --> running
    retrying --> dead
    dead --> pending: replay
```

- config : `MaxAttempts`, `BaseDelay`, backoff exponentiel
- noeuds déjà réussis sautés au retry / replay, sorties réutilisées
- clé d'idempotence `run_id:node_id` passée au connecteur
- limite : crash entre réponse API et écriture `succeeded` -> effet rejouable possible

## 7. Auth et sécurité

```mermaid
flowchart LR
    User --> UI[user_identities: OIDC, qui]
    User --> SC[service_connections: OAuth2, quoi]
    SC --> TP[ITokenProtector AES-GCM]
    TP --> Key[clé en variable d'env]
```

- token stocké : `v{keyVersion}:{nonce}:{ciphertext}:{tag}`, rotation par version
- `state` + PKCE côté serveur, usage unique, expiration
- liste blanche exacte des `redirect_uri`
- `AddRateLimiter` -> 429 + `Retry-After`
- aucun token dans les logs

## 8. Flux des données

```mermaid
flowchart LR
    Client -->|JSON| Req[Request DTO] --> Handler --> Core --> EF[EF entities]
    Handler --> Res[Response DTO] -->|JSON| Client
```

- entités EF jamais exposées
- types TS générés depuis l'OpenAPI (`openapi-typescript`)
- test : OpenAPI servi comparé à un snapshot

## 9. Clients

- `features/<x>/` : écrans, composants, hooks
- `api/` : client généré + TanStack Query
- `i18n/` : i18next
- builder web lit le catalogue, aucun service en dur

## 10. Déploiement

```mermaid
flowchart LR
    web[web nginx] --> server[server: API + hooks + worker]
    server --> db[(postgres)]
    mobile[mobile-build] --> apk[/APK volume/]
```

## 11. Patterns

| Pattern                  | Où                                  |
| ------------------------ | ----------------------------------- |
| Factory / Registry       | `ConnectorRegistry`                 |
| Strategy                 | `ITrigger`, `IReaction`, opérateurs |
| Observer                 | hook -> `trigger_events` -> worker  |
| Chaîne de responsabilité | parcours des nœuds, middlewares     |
| Singleton                | registre via DI uniquement          |

## 12. ADR (ENG-ADR)

1. style d'architecture
2. moteur de workflows
3. polling + dédup vs webhooks (remplacé par 5)
4. liaison des identités externes (OIDC) aux comptes locaux
5. dédup et file de runs via EF Core, sans SQL écrit à la main
6. chiffrement des tokens

- [Modular Monolith with DDD (kgrzybek)](https://github.com/kgrzybek/modular-monolith-with-ddd)
- [Vertical Slice Architecture (Jimmy Bogard)](https://jimmybogard.com/vertical-slice-architecture/)
- [Huginn](https://github.com/huginn/huginn)
- [Activepieces, polling triggers](https://www.activepieces.com/docs/build-pieces/piece-reference/triggers/polling-trigger)
- [Zapier, déduplication](https://docs.zapier.com/integrations/build/deduplication)
- [Postgres SKIP LOCKED comme file](https://www.prisma.io/blog/you-dont-need-a-job-queue-postgres-already-has-skip-locked)
