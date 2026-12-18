# Décisions d'architecture (ADR)

Chaque ADR garde la raison d'un choix d'architecture important. Un ADR n'est jamais réécrit : un nouveau le remplace, et l'ancien passe au statut `Remplacé par N` avec un lien.

| #                                                                           | Décision                                                            | Statut                                                                                   | Date       |
| --------------------------------------------------------------------------- | ------------------------------------------------------------------- | ---------------------------------------------------------------------------------------- | ---------- |
| [1](#1--monolithe-modulaire-découpé-par-fonctionnalité)                     | Monolithe modulaire découpé par fonctionnalité                      | Accepté                                                                                  | 2026-12-04 |
| [2](#2--moteur-de-workflows-en-chaîne-linéaire-avec-une-seule-condition)    | Moteur de workflows en chaîne linéaire avec une seule condition     | Accepté                                                                                  | 2026-12-04 |
| [3](#3--hooks-par-polling-avec-déduplication-file-de-runs-en-base)          | Hooks par polling avec déduplication, file de runs en base          | [Remplacé par 5](#5--déduplication-et-file-de-runs-via-ef-core-sans-sql-écrit-à-la-main) | 2026-12-04 |
| [4](#4--identités-externes-liées-aux-comptes-locaux-par-e-mail-vérifié)     | Identités externes liées aux comptes locaux par e-mail vérifié      | Accepté                                                                                  | 2026-12-13 |
| [5](#5--déduplication-et-file-de-runs-via-ef-core-sans-sql-écrit-à-la-main) | Déduplication et file de runs via EF Core, sans SQL écrit à la main | Accepté                                                                                  | 2026-12-14 |

## 1 — Monolithe modulaire découpé par fonctionnalité

- Date : 2026-12-04
- Statut : Accepté

**Pourquoi un ADR.** Le style d'architecture décide où vit chaque ligne de code, comment l'équipe se répartit le travail et comment le produit est déployé. Le changer plus tard oblige à tout déplacer.

**Contexte.** 4 personnes, 6 semaines. Le produit doit se construire et tourner avec `docker compose`. Les services (GitHub, Discord, Gmail, YouTube, Weather, Timer) doivent pouvoir s'ajouter sans toucher au reste. Le moteur de workflows doit pouvoir se tester seul.

**Alternatives.**

| Option             | Pourquoi rejetée ici                                                                                  |
| ------------------ | ----------------------------------------------------------------------------------------------------- |
| MVC                | Range le code par type technique : un service finit éparpillé partout, et le serveur n'a pas de vues. |
| Couches classiques | Même problème que MVC.                                                                                |
| Hexagonal partout  | Trop de cérémonie pour ce projet : gardé seulement pour les connecteurs, le chiffrement et l'horloge. |
| Microservices      | Trop lourd pour 4 personnes et 6 semaines.                                                            |

**Décision.** Un seul serveur ASP.NET Core (`Area.Server`) découpé par fonctionnalité, un dossier par connecteur dans `Connectors/`. Un cœur métier séparé (`Area.Core`) sans aucune dépendance à ASP.NET, EF Core ou un SDK tiers.

**Conséquences.** Un seul déploiement et une seule image serveur. Ajouter un service, c'est un dossier dans `Connectors/` et une ligne `AddConnector<T>()`. `Area.Core` se teste sans serveur. Accepté : l'API, les hooks et le worker tournent dans le même processus, donc un crash du serveur arrête les trois.

## 2 — Moteur de workflows en chaîne linéaire avec une seule condition

- Date : 2026-12-04
- Statut : Accepté

**Pourquoi un ADR.** Le modèle de workflow décide du schéma de la base, du format de l'API, de l'éditeur web et du moteur. Le changer une fois des workflows enregistrés demande une migration des données.

**Contexte.** Le sujet fixe les limites : un seul déclencheur, une chaîne principale linéaire, au plus une condition non imbriquée qui envoie l'exécution dans l'une de deux branches, des branches qui terminent le workflow et ne se rejoignent jamais, au moins quatre réactions possibles sans que quatre soit un maximum, des données passées entre nœuds par références (`{{ trigger.subject }}`) vérifiées à l'enregistrement, et jamais d'évaluation de code utilisateur.

**Alternatives.**

| Option                                  | Pourquoi rejetée ici                                                                                                          |
| --------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------- |
| Graphe générique (nœuds + arêtes)       | Les cycles, les fusions et les conditions imbriquées sont interdits par le sujet : il faudrait les détecter pour les refuser. |
| Expressions évaluées dans le templating | Exécute du code fourni par l'utilisateur, ce que le sujet interdit.                                                           |

**Décision.** Un workflow est un `trigger`, puis `main` (0..n réactions), puis une `condition` optionnelle, puis `then` (0..n) ou `else` (0..n), comme le schéma `Workflow` de `docs/openapi.yaml`. Stocké dans une table `nodes` avec une `branch` (`main|then|else`) et une `position` entière, donc sans maximum. Vérifié à l'enregistrement : un seul déclencheur, au plus une condition, au moins une réaction, chaque `{{ x.key }}` pointe vers un nœud précédent qui déclare `key`. Les conditions sont de la forme `{ left, op, right }` avec des opérateurs fixes `equals`, `contains`, `gt`, `lt`, `exists`. Le templating est un simple remplacement de texte.

**Conséquences.** Les cycles, les fusions et les conditions imbriquées sont impossibles par construction. Accepté : pas de boucle, pas de seconde condition, pas de branches qui se rejoignent. Les ajouter demande un nouvel ADR qui remplace celui-ci.

## 3 — Hooks par polling avec déduplication, file de runs en base

- Date : 2026-12-04
- Statut : [Remplacé par 5](#5--déduplication-et-file-de-runs-via-ef-core-sans-sql-écrit-à-la-main)

**Pourquoi un ADR.** La façon dont les Actions sont détectées et dont les runs sont transportés décide des composants déployés, et garantit qu'un événement ne déclenche pas deux fois un workflow.

**Contexte.** Les hooks doivent détecter les Actions sans aucun client ouvert. Une même occurrence ne doit pas être traitée comme un nouvel événement à l'infini. Le produit tourne en local avec `docker compose`, sans URL publique.

**Alternatives.**

| Option                                  | Pourquoi rejetée ici                                                                       |
| --------------------------------------- | ------------------------------------------------------------------------------------------ |
| Webhooks                                | Demandent une URL publique joignable par chaque service, ce que nous n'avons pas en local. |
| Broker de messages pour la file de runs | Un composant de plus à déployer, alors que PostgreSQL est déjà là.                         |

**Décision.** Un `HookScheduler` interroge chaque déclencheur (`ITrigger.PollAsync`) avec un curseur et récupère les nouveaux événements et le curseur suivant. Une contrainte d'unicité sur `(workflow_id, external_event_id)` avec `ON CONFLICT DO NOTHING` écarte les événements déjà vus. Un nouvel événement crée un run `pending`. Un `RunWorker` prend les runs avec `SELECT ... FOR UPDATE SKIP LOCKED`, pour que plusieurs workers ne prennent jamais le même run.

**Conséquences.** Ni URL publique ni broker à déployer. La déduplication est garantie par la base. Accepté : un événement est vu au mieux au polling suivant, et chaque polling appelle l'API du service.

## 4 — Identités externes liées aux comptes locaux par e-mail vérifié

- Date : 2026-12-13
- Statut : Accepté

**Pourquoi un ADR.** Le sujet demande de documenter la façon dont les identités externes sont liées aux utilisateurs locaux. La règle décide qui entre dans quel compte : une mauvaise règle donne un compte à quelqu'un d'autre.

**Contexte.** Les utilisateurs se connectent avec un nom d'utilisateur et un mot de passe, ou avec Google (OpenID Connect). La même personne peut faire les deux, dans n'importe quel ordre. Une adresse e-mail ne prouve rien tant que personne ne l'a vérifiée : le compte local la confirme par mail, Google l'indique dans le claim `email_verified`. Le claim `sub` de Google identifie un compte Google pour toujours ; son e-mail peut changer.

**Alternatives.**

| Option                                                        | Pourquoi rejetée ici                                                                                                                       |
| ------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------ |
| Ne jamais lier, un compte par méthode de connexion            | La même personne se retrouve avec deux comptes et deux jeux de workflows.                                                                  |
| Lier dès que l'e-mail correspond                              | N'importe qui pourrait saisir l'adresse d'une victime chez un fournisseur qui ne la vérifie pas et obtenir le compte de la victime.        |
| Lier seulement depuis une page de réglages, une fois connecté | Le plus sûr, mais demande un écran et une route sur les deux clients, que le MVP n'a pas. Peut s'ajouter plus tard par-dessus cette règle. |

**Décision.** Table `user_identities`, unique sur `(provider, subject)`, chaque ligne pointant vers une ligne de `users`. Lors d'une connexion OpenID Connect :

1. La paire `(provider, sub)` est déjà connue : connexion à son utilisateur. L'e-mail n'est pas regardé.
2. Sinon, si le fournisseur indique que l'e-mail est vérifié et qu'un compte local a le même e-mail (sans tenir compte de la casse) : l'identité est liée à ce compte. Si ce compte n'avait jamais été confirmé, son mot de passe est supprimé et il devient confirmé.
3. Sinon, si l'e-mail appartient à un compte local mais n'est pas vérifié : refus (`error=account_exists`).
4. Sinon : création d'un compte, confirmé si l'e-mail est vérifié, sans mot de passe, nommé d'après la partie de l'e-mail avant le `@` (seuls `a-z 0-9 . _ -` sont gardés), avec `2`, `3`... ajouté à la fin si le nom est pris.

**Conséquences.** Un seul compte par personne, quelle que soit la méthode de connexion. L'étape 2 empêche le squat de compte : celui qui enregistre en premier l'adresse de quelqu'un d'autre n'a jamais prouvé qu'elle lui appartient, donc son mot de passe est supprimé quand le vrai propriétaire arrive par Google. Accepté : un compte créé via Google n'a pas de mot de passe et ne peut se connecter que par Google (une route « définir un mot de passe » pourra être ajoutée plus tard). Accepté : un utilisateur dont l'e-mail Google change garde son compte (étape 1), mais l'e-mail local n'est pas mis à jour.

## 5 — Déduplication et file de runs via EF Core, sans SQL écrit à la main

- Date : 2026-12-14
- Statut : Accepté
- Remplace : [3](#3--hooks-par-polling-avec-déduplication-file-de-runs-en-base)

**Pourquoi un ADR.** L'ADR 3 cite deux instructions PostgreSQL, `ON CONFLICT DO NOTHING` et `SELECT ... FOR UPDATE SKIP LOCKED`, qu'EF Core ne sait pas écrire. Les utiliser veut dire des chaînes SQL dans le code, hors du modèle : renommer une colonne ou une table ne les met pas à jour et rien ne le détecte avant l'exécution. L'équipe a choisi de passer uniquement par l'ORM. Les garanties de l'ADR 3 doivent rester : un événement ne déclenche jamais deux fois un workflow, et un run n'est jamais exécuté par deux workers.

**Contexte.** EF Core 10 avec Npgsql. LINQ n'a ni « insérer ou ignorer » ni opérateur de verrouillage de lignes. Plusieurs serveurs peuvent partager une même base : aujourd'hui `docker compose` en démarre un seul, mais rien n'interdit d'en démarrer plus.

**Alternatives.**

| Option                                                                         | Pourquoi rejetée ici                                                                                                                              |
| ------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------- |
| Garder le SQL de l'ADR 3 (`ExecuteSqlAsync`, `SqlQuery`)                       | Les chaînes SQL échappent au modèle : les noms de colonnes et de tables ne sont vérifiés qu'à l'exécution.                                        |
| Intercepteur de commandes ajoutant `FOR UPDATE SKIP LOCKED` à une requête LINQ | Du SQL écrit à la main déguisé, plus dur à lire que le SQL lui-même.                                                                              |
| Extension tierce (bibliothèque de bulk insert / upsert)                        | Une dépendance de plus pour deux requêtes.                                                                                                        |
| Jeton de concurrence optimiste (`xmin`) sur `runs`                             | Même garantie que la mise à jour conditionnelle ci-dessous, mais le perdant ne l'apprend qu'au `SaveChanges`, après avoir chargé et suivi le run. |

**Décision.** Tout passe par LINQ et `DbSet`. Le reste de l'ADR 3 reste valable : polling avec curseur, pas de webhook, `trigger_events` avec une contrainte d'unicité sur `(workflow_id, external_id)`, `runs` comme file, pas de broker.

1. Déduplication. Dans une seule transaction, le `HookScheduler` lit quels `external_id` du polling sont déjà dans `trigger_events`, ajoute seulement les nouveaux avec leur run `pending`, puis enregistre le curseur. La contrainte d'unicité reste la garantie finale : si un autre serveur a inséré le même événement entre-temps, `SaveChanges` échoue avec `23505`, toute la transaction est annulée (événements, runs et curseur) et l'événement est retrouvé comme déjà connu au polling suivant.
2. File de runs. Le `RunWorker` lit les identifiants des 10 runs `pending` les plus anciens, puis pour chacun lance un `ExecuteUpdate` qui passe le statut à `running` avec `WHERE id = @id AND status = 'pending'`. Une ligne mise à jour veut dire que le run est pris. Zéro veut dire qu'un autre worker l'a pris : on essaie le suivant. PostgreSQL exécute chaque mise à jour de façon atomique, donc deux workers ne prennent jamais le même run.

**Conséquences.** Plus aucune chaîne SQL dans le code serveur en dehors des migrations : chaque requête suit le modèle et les renommages sont détectés à la compilation. Garanties de l'ADR 3 conservées et vérifiées avec deux serveurs sur une même base (20 événements, 20 runs, 20 exécutions, aucun doublon). Accepté : avec plusieurs serveurs, une course à la déduplication coûte une annulation et l'événement est retardé d'un intervalle de polling, et EF Core journalise le `23505` en `fail` avant que le scheduler ne le traite. Accepté : sous forte contention, les workers se heurtent sur les mêmes premiers runs au lieu de sauter ceux qui sont verrouillés comme le ferait `SKIP LOCKED` : chaque collision coûte un `UPDATE` de plus, jamais une double exécution. Revenir à `SKIP LOCKED` si beaucoup de workers deviennent nécessaires demande un nouvel ADR qui remplace celui-ci.
