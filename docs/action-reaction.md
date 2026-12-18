# Système Action-REAction

Ce document explique comment le serveur relie une **Action** (un déclencheur : « il est 9 h », « il va pleuvoir demain ») à une ou plusieurs **REActions** (des effets : « écrire dans la console », plus tard « envoyer un message Discord »). Il décrit chaque pièce, le chemin complet d'un événement, la base de données, l'API, puis la marche à suivre pour ajouter une Action, une REAction ou un service.

Les décisions de fond sont dans [ARCHITECTURE.md](../ARCHITECTURE.md) et les ADR [2](adr/ADR.md#2--moteur-de-workflows-en-chaîne-linéaire-avec-une-seule-condition) et [5](adr/ADR.md#5--déduplication-et-file-de-runs-via-ef-core-sans-sql-écrit-à-la-main) (qui remplace la 3). Le format HTTP est celui de [openapi.yaml](openapi.yaml).

## Sommaire

1. [Vue d'ensemble](#1-vue-densemble)
2. [Vocabulaire](#2-vocabulaire)
3. [Où est le code](#3-où-est-le-code)
4. [Format d'un workflow](#4-format-dun-workflow)
5. [Validation à l'enregistrement](#5-validation-à-lenregistrement)
6. [De l'événement à la réaction](#6-de-lévénement-à-la-réaction)
7. [Base de données](#7-base-de-données)
8. [API HTTP](#8-api-http)
9. [Ajouter une Action, une REAction ou un service](#9-ajouter-une-action-une-reaction-ou-un-service)
10. [Tester](#10-tester)
11. [Configuration](#11-configuration)
12. [Limites connues et suite](#12-limites-connues-et-suite)

## 1. Vue d'ensemble

```mermaid
flowchart LR
    Client[Web / Mobile] -->|POST /workflows| API[Features/Workflows]
    API -->|WorkflowValidator| Core[(Area.Core)]
    API -->|INSERT| DB[(PostgreSQL)]
    Scheduler[Hooks/HookScheduler] -->|toutes les 30 s| DB
    Scheduler -->|ITrigger.PollAsync| Connecteurs
    Scheduler -->|trigger_events + runs pending| DB
    Worker[Worker/RunWorker] -->|réserve un run pending| DB
    Worker -->|WorkflowEngine.RunAsync| Engine[Area.Core/Engine]
    Engine -->|IReaction.ExecuteAsync| Connecteurs[Connectors: Timer, Weather, Console...]
    Worker -->|node_runs + statut| DB
```

En une phrase : l'utilisateur enregistre un workflow, le **HookScheduler** interroge régulièrement le déclencheur de chaque workflow actif, chaque nouvel événement crée un **run** en attente dans la base, et le **RunWorker** exécute ce run avec le **WorkflowEngine**, qui appelle les REActions dans l'ordre.

Trois propriétés tiennent l'ensemble :

- **Rien n'est codé en dur pour un service.** Le moteur, la validation, l'API et le catalogue ne connaissent que les interfaces `ITrigger` et `IReaction`. Un nouveau service se branche en une ligne dans `Program.cs`.
- **Un événement ne déclenche jamais deux fois le même workflow.** La base le garantit par une contrainte unique sur `(workflow_id, external_id)`.
- **Le cœur est testable seul.** `Area.Core` (modèle, validation, templating, moteur) ne dépend ni d'ASP.NET, ni d'EF Core, ni d'un SDK tiers.

## 2. Vocabulaire

| Terme                | Dans le code                           | Sens                                                                                                |
| -------------------- | -------------------------------------- | --------------------------------------------------------------------------------------------------- |
| Service / connecteur | `IConnector`                           | Un service tiers (Timer, Weather, Console...). Regroupe des Actions et des REActions.               |
| Action / déclencheur | `ITrigger`                             | Ce qui démarre un workflow. Interrogé par polling.                                                  |
| REAction / réaction  | `IReaction`                            | Un effet produit par le workflow.                                                                   |
| Type                 | `"timer.every_day_at"`                 | Identifiant d'une Action ou REAction : `<id du service>.<id du composant>`.                         |
| Workflow (une AREA)  | `Workflow`, table `workflows`          | Un déclencheur, une chaîne de réactions, une condition facultative et ses deux branches.            |
| Nœud                 | `ReactionNode`, table `nodes`          | Une réaction placée dans un workflow, avec un identifiant (`"n1"`) et des paramètres.               |
| Événement            | `TriggerEvent`, table `trigger_events` | Une occurrence de l'Action (« le 13/12 à 9 h »), avec un identifiant externe stable et des sorties. |
| Curseur              | `TriggerContext.Cursor`                | Mémoire du déclencheur entre deux polls (« dernier jour où j'ai tiré »).                            |
| Run                  | table `runs`                           | Une exécution d'un workflow pour un événement.                                                      |
| Node run             | table `node_runs`                      | Le résultat d'un nœud dans un run : statut, sorties, erreur.                                        |
| Sorties              | `Outputs`                              | Valeurs produites par un nœud, utilisables par les nœuds suivants via `{{ nœud.clé }}`.             |

## 3. Où est le code

```
server/
├── Area.Core/                          aucune dépendance technique
│   ├── Connectors/
│   │   ├── IConnector.cs, ITrigger.cs, IReaction.cs   contrats des services
│   │   ├── ParamSchema.cs              description des paramètres
│   │   ├── ParamTypes.cs               types connus (string, number, time, datetime) et leur vérification
│   │   └── ConnectorRegistry.cs        annuaire des services, FindTrigger / FindReaction par type
│   ├── Workflows/
│   │   ├── Workflow.cs                 modèle : Workflow, TriggerNode, ReactionNode, Condition, opérateurs
│   │   └── WorkflowValidator.cs        toutes les règles vérifiées à l'enregistrement
│   ├── Templating/Template.cs          lecture et remplacement des {{ nœud.clé }}
│   └── Engine/
│       ├── WorkflowEngine.cs           exécute un workflow pour un événement
│       ├── ConditionEvaluator.cs       évalue la condition
│       └── RunStatus.cs                statuts d'un run
├── Area.Server/
│   ├── Program.cs                      enregistrement des services, du moteur et des routes
│   ├── Connectors/
│   │   ├── Timer/                      timer.every_day_at, timer.date_reached
│   │   ├── Weather/                    weather.rain_forecast, weather.temperature_below
│   │   └── Console/                    console.print (réaction de test)
│   ├── Engine/                         EngineOptions et AddEngine (injection de dépendances)
│   ├── Hooks/HookScheduler.cs          polling des déclencheurs, déduplication, création des runs
│   ├── Worker/RunWorker.cs             prise des runs en file et exécution
│   ├── Features/
│   │   ├── Workflows/                  routes /workflows et DTO
│   │   ├── Runs/                       routes /runs et DTO
│   │   └── Catalog/                    /about.json
│   ├── Infra/
│   │   ├── AreaDbContext.cs            tables EF Core
│   │   ├── Entities/                   une entité par table + sa configuration
│   │   ├── JsonColumn.cs               stockage des dictionnaires en jsonb
│   │   ├── AreaDbContextFactory.cs     permet `dotnet ef` sans base ni variables d'environnement
│   │   └── Migrations/                 migrations générées par `dotnet ef`
└── Area.Tests/
    ├── Core/                           registre, templating, condition, validation, moteur
    ├── Connectors/                     Timer, Weather, console.print
    └── Features/                       /about.json, validation HTTP de /workflows
```

## 4. Format d'un workflow

Un workflow suit le schéma `Workflow` de [openapi.yaml](openapi.yaml). Exemple complet :

```json
{
  "name": "Gel à Paris",
  "enabled": true,
  "trigger": {
    "type": "weather.temperature_below",
    "params": { "city": "Paris", "threshold": 3 }
  },
  "main": [
    {
      "id": "annonce",
      "type": "console.print",
      "params": {
        "message": "Demain à {{ trigger.city }} : {{ trigger.temperature_min }} °C"
      }
    }
  ],
  "condition": {
    "left": "{{ trigger.temperature_min }}",
    "op": "lt",
    "right": "0"
  },
  "then": [
    {
      "id": "gel",
      "type": "console.print",
      "params": { "message": "Gel ! ({{ annonce.message }})" }
    }
  ],
  "else": [
    {
      "id": "frais",
      "type": "console.print",
      "params": { "message": "Frais mais pas de gel." }
    }
  ]
}
```

```mermaid
flowchart LR
    T[trigger] --> M[main 0..n] --> C{condition ?}
    C -->|vraie| Then[then 0..n]
    C -->|fausse| Else[else 0..n]
```

### Champs

| Champ            | Obligatoire    | Rôle                                                                            |
| ---------------- | -------------- | ------------------------------------------------------------------------------- |
| `name`           | oui            | Nom affiché, 100 caractères au plus.                                            |
| `enabled`        | non            | `true` par défaut à la création. Un workflow désactivé n'est plus interrogé.    |
| `trigger.type`   | oui            | Type d'une Action du catalogue, `<service>.<action>`.                           |
| `trigger.params` | selon l'Action | Paramètres de l'Action.                                                         |
| `main`           | non            | Réactions exécutées à chaque événement, dans l'ordre.                           |
| `condition`      | non            | `{ left, op, right }`. Choisit entre `then` et `else`.                          |
| `then`, `else`   | non            | Réactions exécutées après `main` selon la condition. Interdites sans condition. |

Un workflow doit contenir au moins une réaction, dans n'importe laquelle des trois listes. Il n'y a pas de maximum.

### Types

Le type d'un composant est l'identifiant du service, un point, puis l'identifiant du composant. `/about.json` donne les deux morceaux séparément : `services[].name` et `services[].actions[].name` (ou `reactions[].name`). Un client construit donc `${service.name}.${action.name}`. Chaque composant y liste aussi ses `outputs` : ce sont les clés utilisables dans les références `{{ nœud.clé }}` des nœuds suivants (le client web s'en sert pour proposer les valeurs à insérer).

| Type                        | Genre    | Paramètres                   | Sorties                           |
| --------------------------- | -------- | ---------------------------- | --------------------------------- |
| `timer.every_day_at`        | Action   | `time` (`HH:mm`, UTC)        | `date`, `time`                    |
| `timer.date_reached`        | Action   | `at` (date ISO 8601)         | `date`, `time`                    |
| `weather.rain_forecast`     | Action   | `city`                       | `city`, `date`, `rain_mm`         |
| `weather.temperature_below` | Action   | `city`, `threshold` (nombre) | `city`, `date`, `temperature_min` |
| `console.print`             | REAction | `message`                    | `message`                         |

### Paramètres

Les paramètres sont un objet JSON. Chaque valeur peut être une chaîne, un nombre ou un booléen. Le serveur les convertit en texte avant de les stocker : `3` devient `"3"`, `true` devient `"true"`, `null` revient à ne pas donner le paramètre. Un objet ou un tableau est refusé. Les réponses renvoient donc toujours des chaînes : le type attendu est donné par le catalogue (`parameters[].type`).

### Identifiants de nœuds

Chaque réaction a un `id` choisi par le client : lettres, chiffres et `_` seulement, unique dans tout le workflow. `trigger` et `condition` sont réservés, car ils désignent le déclencheur et le résultat de la condition.

### Références `{{ nœud.clé }}`

Une valeur de paramètre peut contenir des références aux sorties des nœuds **précédents** : `{{ trigger.city }}`, `{{ annonce.message }}`. Les espaces dans les accolades sont libres. Au moment de l'exécution, chaque référence est remplacée par la valeur produite ; si la valeur manque, elle est remplacée par une chaîne vide. C'est un simple remplacement de texte : aucune expression n'est évaluée.

Ce qui est visible depuis un nœud :

| Position du nœud | Peut référencer                        |
| ---------------- | -------------------------------------- |
| `trigger.params` | rien                                   |
| `main[i]`        | `trigger`, `main[0..i-1]`              |
| `condition`      | `trigger`, tout `main`                 |
| `then[i]`        | `trigger`, tout `main`, `then[0..i-1]` |
| `else[i]`        | `trigger`, tout `main`, `else[0..i-1]` |

Une branche ne voit jamais l'autre, puisqu'une seule des deux s'exécute.

### Condition

| `op`       | Vrai quand                                                 | `right`     |
| ---------- | ---------------------------------------------------------- | ----------- |
| `equals`   | `left` et `right` sont identiques (sensible à la casse)    | obligatoire |
| `contains` | `left` contient `right` (sensible à la casse)              | obligatoire |
| `gt`       | `left > right`, les deux lus comme nombres (point décimal) | obligatoire |
| `lt`       | `left < right`, les deux lus comme nombres                 | obligatoire |
| `exists`   | `left` n'est pas vide une fois les références remplacées   | ignoré      |

`left` et `right` acceptent des références. Si `gt` ou `lt` reçoivent autre chose que des nombres, la condition est fausse.

## 5. Validation à l'enregistrement

`POST /workflows` et `PUT /workflows/{id}` passent le workflow à `WorkflowValidator` avant d'écrire quoi que ce soit. Le validateur ne lit que le `ConnectorRegistry` : il fonctionne pour tout service enregistré, sans code spécifique.

Il vérifie, dans cet ordre :

1. Le type du déclencheur existe, et ses paramètres respectent son schéma.
2. Les identifiants de nœuds : format, mots réservés, doublons.
3. Chaque nœud de `main`, puis `then`, puis `else` : le type de réaction existe, et ses paramètres respectent son schéma.
4. La condition : opérateur connu, `left` présent, `right` présent sauf pour `exists`, références valides. `then` et `else` sans condition sont refusés.
5. Au moins une réaction au total.

Pour les paramètres, « respecter le schéma » veut dire :

- chaque paramètre `Required` est présent et non vide ;
- aucun paramètre inconnu ;
- chaque référence est bien formée (`{{ nœud.clé }}`), désigne un nœud précédent, et ce nœud déclare la clé dans ses `Outputs` ;
- une valeur sans référence a le bon type (`ParamTypes.Accepts`) : nombre pour `number`, `HH:mm` pour `time`, date ISO 8601 pour `datetime`. Une valeur avec référence n'est pas vérifiée, puisqu'on ne la connaîtra qu'à l'exécution.

En cas d'erreur, la réponse est un `400` au format Problem Details, avec un chemin par champ fautif :

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "name": ["Required."],
    "trigger.params.time": ["'25:00' is not a valid time."],
    "main[0].params.message": ["'n2' is not an earlier node."]
  }
}
```

## 6. De l'événement à la réaction

```mermaid
sequenceDiagram
    participant S as HookScheduler
    participant T as ITrigger
    participant DB as PostgreSQL
    participant W as RunWorker
    participant E as WorkflowEngine
    participant R as IReaction
    S->>DB: workflows actifs
    S->>T: PollAsync(params, curseur)
    T-->>S: événements + curseur suivant
    S->>DB: quels external_id sont déjà connus ?
    S->>DB: INSERT trigger_events + runs (pending) pour les événements nouveaux
    S->>DB: UPDATE curseur si trigger_revision inchangée
    W->>DB: SELECT runs pending, puis UPDATE ... WHERE status = 'pending'
    W->>E: RunAsync(workflow, sorties de l'événement)
    E->>R: ExecuteAsync(params avec références remplacées)
    R-->>E: sorties
    E-->>W: résultat de chaque nœud
    W->>DB: INSERT node_runs, UPDATE runs (succeeded / failed)
```

### 6.1 HookScheduler : détecter les Actions

`Hooks/HookScheduler.cs` est un `BackgroundService` lancé avec le serveur. Il fait un premier passage au démarrage, puis un toutes les `PollInterval` (30 s par défaut).

À chaque passage :

1. Il lit les identifiants des workflows dont `enabled = true`.
2. Il les interroge en parallèle, `PollParallelism` à la fois (4 par défaut). Chaque workflow a sa propre portée d'injection et son propre `DbContext` : une erreur sur l'un n'affecte pas les autres.
3. Pour chaque workflow, il relit la ligne, trouve l'Action par son type dans le registre, et appelle `PollAsync` avec les paramètres et le curseur enregistrés.
4. Si l'Action ne renvoie aucun événement et que le curseur n'a pas changé, il s'arrête là.
5. Sinon, dans **une transaction** :
   - il retire les doublons de la réponse (même `ExternalId` deux fois) ;
   - il demande à la base, en une requête LINQ, quels `ExternalId` de ce workflow sont déjà dans `trigger_events` ;
   - pour chaque événement jamais vu, il ajoute une ligne `trigger_events` et un run `pending` (`db.TriggerEvents.Add`, `db.Runs.Add`, `SaveChangesAsync`) ;
   - le curseur est mis à jour, **seulement si `trigger_revision` n'a pas changé** depuis la lecture ;
   - si la révision a changé, la transaction est annulée : rien n'est créé, le prochain passage repartira du nouveau déclencheur.

**Pourquoi deux protections, le curseur et la contrainte unique ?** Le curseur évite de rappeler inutilement les mêmes événements (« j'ai déjà tiré aujourd'hui »). La contrainte unique est la garantie finale : la vérification « déjà connu ? » puis l'insertion ne sont pas atomiques, donc deux serveurs qui pollent le même workflow au même instant peuvent tous deux croire l'événement nouveau. Le second à écrire reçoit alors une violation de contrainte unique (`23505`) : toute sa transaction est annulée (ni événement, ni run, ni curseur), l'erreur est journalisée en `Debug`, et son prochain passage trouvera l'événement déjà connu. Un seul run est donc créé. Avec un seul serveur, cette course n'arrive pas, puisque chaque workflow n'est interrogé que par une tâche à la fois.

EF Core journalise lui-même en `fail` toute violation de contrainte (catégories `Microsoft.EntityFrameworkCore.Update` et `...Database.Command`) avant que le scheduler ne la traite. Avec plusieurs serveurs, ces lignes sont donc attendues et sans conséquence.

**Pourquoi `trigger_revision` ?** Un utilisateur peut modifier le déclencheur pendant qu'un poll est en cours. Sans révision, le poll écraserait le curseur remis à zéro par la modification avec un curseur calculé pour l'ancien déclencheur. Chaque changement du type ou des paramètres du déclencheur incrémente la révision et efface le curseur (`WorkflowEntity.Define`).

**En cas d'erreur** (service injoignable, ville inconnue, Action supprimée du code...), l'exception est écrite dans les logs en `Warning` et le curseur n'est pas touché : le même poll sera retenté au passage suivant, sans perte d'événement.

### 6.2 RunWorker : la file des runs

`Worker/RunWorker.cs` est un second `BackgroundService`. La table `runs` sert de file d'attente, il n'y a pas de broker.

En boucle :

1. Il **réserve** un run `pending`, uniquement avec EF Core :
   - il lit les identifiants des 10 plus anciens runs `pending` (`Where`, `OrderBy`, `Take`) ;
   - pour chacun, dans l'ordre, il tente `ExecuteUpdateAsync` sur `WHERE id = … AND status = 'pending'` pour passer le run à `running` avec `started_at` ;
   - si une ligne est modifiée, le run est à lui ; si zéro ligne l'est, un autre worker l'a pris entre-temps et il passe au suivant.

   Cette mise à jour conditionnelle est atomique dans PostgreSQL : si deux workers visent le même run, le second attend le verrou de ligne du premier, relit la condition, voit `running` et ne modifie rien. Deux workers (deux instances du serveur, par exemple) ne prennent donc jamais le même run.

   L'ADR 3 prévoyait `SELECT … FOR UPDATE SKIP LOCKED` ; l'[ADR 5](adr/ADR.md#5--déduplication-et-file-de-runs-via-ef-core-sans-sql-écrit-à-la-main) l'a remplacé. EF Core n'a aucun opérateur LINQ pour verrouiller des lignes (`FOR UPDATE`, `SKIP LOCKED`) : il faudrait écrire ce SQL à la main. La garantie est la même ; la différence est qu'avec beaucoup de workers en parallèle, ils se disputent les mêmes premiers runs au lieu de les sauter, d'où la liste de 10 candidats.

2. S'il n'y a rien à faire, il attend `WorkerIdleDelay` (2 s par défaut) et recommence.
3. Il charge le run, le workflow avec ses nœuds, et l'événement déclencheur.
4. Il appelle `WorkflowEngine.RunAsync` avec le workflow tel qu'il est **au moment de l'exécution** et les sorties de l'événement.
5. Il écrit un `node_runs` par nœud exécuté, puis passe le run à `succeeded` ou `failed` avec `finished_at`.

Statuts d'un run aujourd'hui :

```mermaid
stateDiagram-v2
    [*] --> pending: événement nouveau
    pending --> running: réservé par un worker
    running --> succeeded: tous les nœuds ont réussi
    running --> failed: un nœud a échoué
```

`retrying` et `dead`, prévus par le contrat, appartiennent à la fonctionnalité `ENG-RETRY` (voir [§12](#12-limites-connues-et-suite)).

### 6.3 WorkflowEngine : exécuter les réactions

`Area.Core/Engine/WorkflowEngine.cs` ne connaît ni la base ni HTTP. Il reçoit un `Workflow`, les sorties de l'événement et l'identifiant du run, et renvoie la liste des résultats de nœuds.

1. Il crée un dictionnaire `valeurs` : `trigger` → sorties de l'événement. Le déclencheur est aussi le premier résultat du run, pour qu'on voie dans `/runs` ce qui a déclenché l'exécution.
2. Pour chaque nœud de `main`, dans l'ordre :
   - il cherche la réaction par son type dans le registre ; si elle n'existe plus, le nœud échoue (`Unknown reaction '...'`) ;
   - il remplace les références de chaque paramètre avec `Template.Render(params, valeurs)` ;
   - il appelle `ExecuteAsync` avec un `ReactionContext` : paramètres remplacés, jeton d'accès (`null` pour l'instant), clé d'idempotence `"{runId}:{nodeId}"` ;
   - si la réaction lève une exception, le nœud échoue avec le message de l'exception et **la chaîne s'arrête** ;
   - sinon ses sorties sont ajoutées à `valeurs` sous son identifiant.
3. Si `main` a réussi et qu'il y a une condition, `ConditionEvaluator` l'évalue. Le résultat est enregistré comme un nœud `condition` dont la sortie `result` vaut `true` ou `false`.
4. Il exécute `then` ou `else` de la même façon.

Un arrêt du serveur (annulation du `CancellationToken`) n'est pas transformé en échec de nœud : il remonte au worker.

## 7. Base de données

Les tables sont créées par la migration `AddWorkflows` (`Area.Server/Infra/Migrations/`, après `InitialAuth`), appliquée automatiquement au démarrage par `MigrateDatabaseAsync` (`Infra/InfraServiceCollectionExtensions.cs`, désactivable avec `Database:MigrateOnStartup=false`). Les noms suivent la convention snake_case (`EFCore.NamingConventions`). Le scheduler et le worker passent uniquement par EF Core (LINQ, `SaveChangesAsync`, `ExecuteUpdateAsync`) : aucune requête SQL n'est écrite à la main.

```mermaid
erDiagram
    workflows ||--o{ nodes : "contient"
    workflows ||--o{ trigger_events : "reçoit"
    workflows ||--o{ runs : "lance"
    trigger_events ||--o{ runs : "déclenche"
    runs ||--o{ node_runs : "produit"
```

| Table            | Colonnes                                                                                                                                                                                            | Remarques                                                                              |
| ---------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------- |
| `workflows`      | `id`, `user_id`, `name`, `enabled`, `trigger_type`, `trigger_params` (jsonb), `trigger_cursor`, `trigger_revision`, `condition_left`, `condition_op`, `condition_right`, `created_at`, `updated_at` | Pas de condition quand `condition_op` est nul. Index sur `enabled` et `user_id`.       |
| `nodes`          | `id`, `workflow_id`, `node_id`, `branch` (`main`, `then`, `else`), `position`, `type`, `params` (jsonb)                                                                                             | Unique `(workflow_id, node_id)`. `position` est un entier : pas de limite de longueur. |
| `trigger_events` | `id`, `workflow_id`, `external_id`, `outputs` (jsonb), `received_at`                                                                                                                                | **Unique `(workflow_id, external_id)`** : la déduplication.                            |
| `runs`           | `id`, `workflow_id`, `trigger_event_id`, `status`, `created_at`, `started_at`, `finished_at`                                                                                                        | Index `(status, created_at)` pour la file.                                             |
| `node_runs`      | `id`, `run_id`, `position`, `node_id`, `status`, `outputs` (jsonb), `error`                                                                                                                         | Ordre d'exécution donné par `position`.                                                |

Toutes les clés étrangères sont en `ON DELETE CASCADE` : supprimer un workflow supprime ses nœuds, ses événements, ses runs et leurs résultats ; supprimer un utilisateur supprime ses workflows.

La migration `AddWorkflowOwner` supprime les workflows créés avant elle : ils n'ont pas de propriétaire et n'existent que dans des bases de développement.

Les dictionnaires (`params`, `outputs`) sont des `Dictionary<string, string>` côté C#, stockés en `jsonb` grâce à `Infra/JsonColumn.cs`.

### Changer le schéma

Depuis `server/`, avec l'outil déclaré dans `dotnet-tools.json` :

```sh
dotnet tool restore
dotnet ef migrations add <NomDuChangement> --project Area.Server --output-dir Infra/Migrations
```

Aucune base ni variable d'environnement n'est nécessaire : `AreaDbContextFactory` fournit le contexte à `dotnet ef`. La migration sera appliquée au prochain démarrage du serveur.

## 8. API HTTP

Toutes les routes suivent [openapi.yaml](openapi.yaml). Les erreurs sont au format Problem Details (`application/problem+json`).

Toutes les routes `/workflows` et `/runs` demandent une session (`Authorization: Bearer <jeton>`, sinon `401`). Chaque workflow appartient à l'utilisateur qui l'a créé (`workflows.user_id`) : la liste ne montre que les siens, et le workflow ou le run d'un autre utilisateur répond `404`, jamais `403`, pour ne rien révéler de son existence.

| Route                    | Effet                                                                     | Réponses                          |
| ------------------------ | ------------------------------------------------------------------------- | --------------------------------- |
| `GET /workflows`         | Liste les workflows, du plus ancien au plus récent.                       | `200`                             |
| `POST /workflows`        | Valide puis crée un workflow.                                             | `201` + en-tête `Location`, `400` |
| `GET /workflows/{id}`    | Lit un workflow.                                                          | `200`, `404`                      |
| `PUT /workflows/{id}`    | Remplace tout le workflow. `enabled` absent = inchangé.                   | `200`, `400`, `404`               |
| `PATCH /workflows/{id}`  | Corps `{ "enabled": bool }` : active ou désactive.                        | `200`, `400`, `404`               |
| `DELETE /workflows/{id}` | Supprime le workflow et tout son historique.                              | `204`, `404`                      |
| `GET /runs?workflowId=`  | Les 100 derniers runs, les plus récents d'abord, filtrables par workflow. | `200`                             |
| `GET /runs/{id}`         | Un run avec le résultat de chaque nœud.                                   | `200`, `404`                      |

Exemple de run :

```json
{
  "id": "01a270bb-9339-71d9-ac52-b49adde19e25",
  "workflowId": "01a270bb-8f4a-7fb5-b585-8a07bc29917f",
  "status": "succeeded",
  "startedAt": "2026-12-13T18:47:51.211999+00:00",
  "finishedAt": "2026-12-13T18:47:51.427953+00:00",
  "nodes": [
    {
      "id": "...",
      "nodeId": "trigger",
      "status": "succeeded",
      "outputs": { "date": "2026-12-13", "time": "18:46" }
    },
    {
      "id": "...",
      "nodeId": "hello",
      "status": "succeeded",
      "outputs": { "message": "Il est 18:46 le 2026-12-13" }
    },
    {
      "id": "...",
      "nodeId": "again",
      "status": "succeeded",
      "outputs": { "message": "Echo: Il est 18:46 le 2026-12-13" }
    }
  ]
}
```

Un nœud en échec porte en plus un champ `error`.

## 9. Ajouter une Action, une REAction ou un service

Le moteur, le validateur, le catalogue `/about.json` et l'API lisent tout depuis le `ConnectorRegistry`. Ajouter un composant ne demande donc **aucune modification** en dehors du dossier du service, sauf une ligne dans `Program.cs` pour un service nouveau.

### 9.1 Ajouter une REAction

1. Créer une classe qui implémente `IReaction` dans le dossier du service :

   ```csharp
   using Area.Core.Connectors;

   namespace Area.Server.Connectors.Console;

   public sealed class ShoutReaction(ILogger logger) : IReaction
   {
       public string Id => "shout";

       public string Description => "Prints a message in upper case.";

       public ParamSchema Params { get; } = new([
           new ParamDefinition("message", ParamTypes.String, "Text to shout."),
           new ParamDefinition("times", ParamTypes.Number, "How many times.", Required: false),
       ]);

       public IReadOnlyList<string> Outputs { get; } = ["shouted"];

       public Task<NodeOutput> ExecuteAsync(ReactionContext ctx, CancellationToken ct)
       {
           var times = ctx.Params.TryGetValue("times", out var t) && int.TryParse(t, out var n) ? n : 1;
           var shouted = string.Join(' ', Enumerable.Repeat(ctx.Params["message"].ToUpperInvariant(), times));
           logger.LogInformation("{Shouted}", shouted);
           return Task.FromResult(new NodeOutput(new Dictionary<string, string> { ["shouted"] = shouted }));
       }
   }
   ```

2. L'ajouter à la liste `Reactions` du connecteur :

   ```csharp
   public IReadOnlyList<IReaction> Reactions { get; } = [new PrintReaction(logger), new ShoutReaction(logger)];
   ```

3. Écrire un test dans `Area.Tests/Connectors/`.

C'est tout : `console.shout` apparaît dans `/about.json`, est accepté par `POST /workflows`, ses paramètres sont vérifiés, et `{{ mon_noeud.shouted }}` devient utilisable dans les nœuds suivants.

**Règles pour une REAction :**

| Membre         | Règle                                                                                                                                                                                                                       |
| -------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `Id`           | Stable, en `snake_case`. Il fait partie du type stocké dans les workflows : le renommer casse les workflows existants.                                                                                                      |
| `Params`       | Décrire **tous** les paramètres acceptés : un paramètre absent du schéma est refusé. Utiliser les constantes de `ParamTypes`.                                                                                               |
| `Outputs`      | Déclarer **toutes** les clés renvoyées : seules les clés déclarées peuvent être référencées.                                                                                                                                |
| `ExecuteAsync` | Reçoit des paramètres déjà validés et dont les références sont remplacées. Un paramètre qui contenait une référence n'a pas été vérifié par type : le relire prudemment (`TryParse`). Un paramètre facultatif peut manquer. |
| Échec          | Lever une exception. Son message est stocké dans `node_runs.error` et visible par l'utilisateur : n'y mettre ni jeton ni secret.                                                                                            |
| Idempotence    | Si l'API tierce accepte une clé d'idempotence, lui passer `ctx.IdempotencyKey` (`"{runId}:{nodeId}"`).                                                                                                                      |
| Annulation     | Passer `ct` à tous les appels asynchrones.                                                                                                                                                                                  |
| Valeurs        | Tout est en `string`. Formater les nombres et les dates avec `CultureInfo.InvariantCulture`.                                                                                                                                |

### 9.2 Ajouter une Action

1. Créer une classe qui implémente `ITrigger`. Exemple : une Action qui tire chaque lundi à une heure donnée.

   ```csharp
   using System.Globalization;
   using Area.Core.Connectors;

   namespace Area.Server.Connectors.Timer;

   public sealed class EveryMondayAtTrigger(TimeProvider time) : ITrigger
   {
       public string Id => "every_monday_at";

       public string Description => "Fires every Monday at the given time (UTC).";

       public ParamSchema Params { get; } = new([new ParamDefinition("time", ParamTypes.Time, "Time of day, HH:mm (UTC).")]);

       public IReadOnlyList<string> Outputs { get; } = ["date"];

       public Task<PollResult> PollAsync(TriggerContext ctx, CancellationToken ct)
       {
           var now = time.GetUtcNow().UtcDateTime;
           var at = TimeOnly.ParseExact(ctx.Params["time"], "HH:mm", CultureInfo.InvariantCulture);
           var today = DateOnly.FromDateTime(now).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

           if (now.DayOfWeek != DayOfWeek.Monday || TimeOnly.FromDateTime(now) < at || ctx.Cursor == today)
           {
               return Task.FromResult(new PollResult([], ctx.Cursor));
           }

           var outputs = new Dictionary<string, string> { ["date"] = today };
           return Task.FromResult(new PollResult([new TriggerEvent(today, outputs)], today));
       }
   }
   ```

2. L'ajouter à la liste `Triggers` du connecteur (`TimerConnector`).
3. Écrire un test dans `Area.Tests/Connectors/` avec un faux `TimeProvider` (voir `TimerTriggerTests`).

**Règles pour une Action :**

| Membre                    | Règle                                                                                                                                                                                                                                                                                  |
| ------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `PollAsync`               | Appelée à chaque passage du scheduler (toutes les 30 s par défaut). Ne doit produire **aucun effet** : elle ne fait que regarder.                                                                                                                                                      |
| `TriggerEvent.ExternalId` | Identifiant **stable** de l'occurrence : le même fait doit toujours donner le même identifiant (date du jour, id de l'issue GitHub, id du mail...). C'est lui que la base déduplique.                                                                                                  |
| `NextCursor`              | Ce dont l'Action a besoin au prochain poll pour ne pas renvoyer les mêmes événements. Rendre `ctx.Cursor` tel quel quand rien n'a changé.                                                                                                                                              |
| Premier poll              | `ctx.Cursor` vaut `null` à la création du workflow et après chaque modification du déclencheur. Décider si l'Action doit alors renvoyer l'existant ou seulement noter où elle en est (pour GitHub : ne pas déclencher sur les 500 issues déjà ouvertes, mais retenir la dernière vue). |
| Erreur                    | Lever une exception : elle est journalisée et le poll est retenté au passage suivant, avec le même curseur.                                                                                                                                                                            |
| Temps                     | Recevoir un `TimeProvider` plutôt que lire `DateTime.UtcNow`, pour pouvoir tester.                                                                                                                                                                                                     |
| `Outputs`                 | Déclarer toutes les clés de `TriggerEvent.Outputs`, comme pour une REAction.                                                                                                                                                                                                           |

### 9.3 Ajouter un service

1. Créer `Area.Server/Connectors/<Service>/` avec une classe qui implémente `IConnector` :

   ```csharp
   using Area.Core.Connectors;

   namespace Area.Server.Connectors.Discord;

   public sealed class DiscordConnector(IHttpClientFactory http) : IConnector
   {
       public string Id => "discord";

       public AuthKind Auth => AuthKind.OAuth2;

       public IReadOnlyList<ITrigger> Triggers { get; } = [new MessagePostedTrigger(http)];

       public IReadOnlyList<IReaction> Reactions { get; } = [new SendMessageReaction(http)];
   }
   ```

2. L'enregistrer dans `Program.cs` :

   ```csharp
   builder.Services
       .AddConnectorRegistry()
       .AddConnector<TimerConnector>()
       .AddConnector<WeatherConnector>()
       .AddConnector<ConsoleConnector>()
       .AddConnector<DiscordConnector>();
   ```

Le connecteur est un singleton : ses dépendances (`IHttpClientFactory`, `TimeProvider`, `ILogger<T>`...) sont injectées par son constructeur. Le registre refuse au démarrage deux services de même `Id`, ou deux Actions (ou REActions) de même `Id` dans un service.

Les services OAuth2 (`Auth = AuthKind.OAuth2`) reçoivent le jeton d'accès du propriétaire du workflow dans `TriggerContext.AccessToken` et `ReactionContext.AccessToken`. Le scheduler et le worker le lisent dans `service_connections` (`Features/Connections/ConnectionTokens.cs`), déchiffré et rafraîchi une minute avant expiration ; le connecteur ne touche jamais la base. Un service non connecté (ou révoqué) lève `ConnectionRequiredException` : le workflow n'est pas interrogé, et le nœud échoue avec un message qui invite à reconnecter. Enregistrer un workflow qui utilise un service non connecté est refusé (400). Pour un nouveau service OAuth2, déclarer aussi ses paramètres OAuth (URLs, scopes) dans `Features/Connections/OAuthServices.cs`, avec le même nom que l'`Id` du connecteur. Exemple complet : `Connectors/Gmail/`.

### 9.4 Ajouter un type de paramètre

Pour un nouveau type (par exemple `email`), ajouter une constante et sa règle dans `Area.Core/Connectors/ParamTypes.cs`. Un type inconnu de `ParamTypes` est accepté sans vérification.

### 9.5 Ajouter un opérateur de condition

Ajouter la constante et l'inclure dans `ConditionOperators.All` (`Workflow.cs`), puis son cas dans `ConditionEvaluator.Evaluate`. Mettre à jour l'enum `Condition.op` de [openapi.yaml](openapi.yaml).

## 10. Tester

### Tests automatiques

```sh
cd server
dotnet test
```

| Fichier                             | Ce qui est couvert                                                                                                                        |
| ----------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------- |
| `Core/ConnectorRegistryTests.cs`    | Recherche par type, refus des doublons.                                                                                                   |
| `Core/TemplateTests.cs`             | Remplacement des références, valeurs manquantes, texte non concerné.                                                                      |
| `Core/ConditionEvaluatorTests.cs`   | Chaque opérateur, nombres et non-nombres.                                                                                                 |
| `Core/WorkflowValidatorTests.cs`    | Types inconnus, paramètres manquants, inconnus ou mal typés, références vers un nœud suivant ou l'autre branche, identifiants, condition. |
| `Core/WorkflowEngineTests.cs`       | Passage des sorties de nœud en nœud, clé d'idempotence, choix de branche, arrêt au premier échec, réaction disparue.                      |
| `Connectors/PrintReactionTests.cs`  | `console.print` écrit le message et le renvoie.                                                                                           |
| `Features/AboutEndpointTests.cs`    | Format de `/about.json`, `outputs` de chaque composant.                                                                                   |
| `Features/WorkflowEndpointTests.cs` | Session obligatoire, réponse `400` Problem Details, paramètres objets refusés, cycle de vie complet, isolation entre utilisateurs.        |

`Core/Fakes.cs` fournit un faux service `test` (Action `test.tick`, REAction `test.echo`) pour tester le cœur sans service réel. Ces tests n'ont pas besoin de base : la fabrique de test (`AboutEndpointTests.Factory`) désactive les migrations au démarrage et retire le scheduler et le worker. `WorkflowEndpointTests` fait exception : les routes demandent une session, il crée donc de vrais comptes sur le PostgreSQL de `AuthApiFactory` (Testcontainers, Docker requis).

### Test manuel de bout en bout avec `console.print`

1. Lancer la pile depuis la racine du dépôt, puis suivre les logs du serveur :

   ```sh
   docker compose up -d --build
   docker compose logs -f server
   ```

2. Dans un autre terminal, créer un workflow qui tire tout de suite. `every_day_at` tire dès que l'heure UTC du jour est passée, donc une heure déjà passée déclenche au premier poll :

   ```sh
   curl -X POST http://localhost:8080/workflows \
     -H 'content-type: application/json' \
     -d '{
       "name": "Test console",
       "trigger": { "type": "timer.every_day_at", "params": { "time": "00:00" } },
       "main": [
         { "id": "hello", "type": "console.print",
           "params": { "message": "Il est {{ trigger.time }} le {{ trigger.date }}" } },
         { "id": "again", "type": "console.print",
           "params": { "message": "Echo : {{ hello.message }}" } }
       ]
     }'
   ```

3. Dans les 30 secondes, les logs affichent :

   ```
   1 new run(s) queued for workflow 01a2....
   [console.print] Il est 00:00 le 2026-12-13
   [console.print] Echo : Il est 00:00 le 2026-12-13
   Run 01a2... of workflow 'Test console' finished: succeeded.
   ```

4. Le détail est dans `GET http://localhost:8080/runs`.

Pour tester la météo et la condition, utiliser `weather.temperature_below` avec un seuil haut (`"threshold": 100`) : l'Action tire à coup sûr, et la condition `{{ trigger.temperature_min }} lt 0` choisit `then` ou `else` selon la vraie prévision. Pour `timer.date_reached`, donner une date ISO 8601 quelques secondes dans le futur.

Chaque événement ne tire qu'une fois : relancer le même test le même jour ne produit rien. Créer un nouveau workflow, ou attendre le lendemain.

## 11. Configuration

Section `Engine` de la configuration (fichier `appsettings.json` ou variables d'environnement avec `__`) :

| Clé               | Défaut     | Variable d'environnement  | Rôle                                      |
| ----------------- | ---------- | ------------------------- | ----------------------------------------- |
| `PollInterval`    | `00:00:30` | `Engine__PollInterval`    | Délai entre deux passages du scheduler.   |
| `PollParallelism` | `4`        | `Engine__PollParallelism` | Workflows interrogés en même temps.       |
| `WorkerIdleDelay` | `00:00:02` | `Engine__WorkerIdleDelay` | Attente du worker quand la file est vide. |

Les logs des requêtes SQL d'EF Core (`Microsoft.EntityFrameworkCore.Database.Command`) sont limités à `Warning`, sinon la boucle du worker remplirait la console toutes les 2 secondes. Au tout premier démarrage sur une base vide, EF journalise une erreur sur `__EFMigrationsHistory` avant de créer la table : c'est normal.

## 12. Limites connues et suite

| Limite                     | Conséquence                                                                                                                                                                         | Suite prévue                                                                                                                                       |
| -------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------- |
| Gmail : 20 mails par poll  | `gmail.mail_received` lit au plus 20 nouveaux mails par passage ; au-delà, les plus anciens sont sautés. `gmail.send_mail` n'a pas de clé d'idempotence côté Gmail.                 | Paginer si besoin ; l'idempotence d'envoi relève d'`ENG-RETRY`.                                                                                    |
| Pas de retry               | Un nœud en échec fait passer le run à `failed`, définitivement.                                                                                                                     | `ENG-RETRY` : statuts `retrying` et `dead`, backoff, `POST /runs/{id}/replay`. Les `node_runs` réussis permettront de sauter les nœuds déjà faits. |
| Run bloqué en `running`    | Si le serveur s'arrête ou plante pendant un run, ou si l'écriture finale échoue, le run reste `running` et n'est jamais repris. Le relancer pourrait refaire un effet déjà produit. | À traiter avec `ENG-RETRY` (reprise des runs `running` trop anciens, en s'appuyant sur la clé d'idempotence).                                      |
| Intervalle de poll unique  | Toutes les Actions sont interrogées au même rythme ; la météo appelle Open-Meteo à chaque passage.                                                                                  | Si besoin, un intervalle minimal par Action.                                                                                                       |
| Déduplication par workflow | Modifier l'heure d'un `every_day_at` le jour même ne le fait pas tirer une seconde fois : l'événement du jour (`external_id` = date) est déjà enregistré.                           | Comportement voulu : un fait ne déclenche qu'une fois.                                                                                             |
| Paramètres en texte        | Les nombres et booléens reviennent en chaînes dans les réponses.                                                                                                                    | Le type est donné par le catalogue.                                                                                                                |
