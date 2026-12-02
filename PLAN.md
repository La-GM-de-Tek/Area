# AREA — Plan (Milestone 1)

Décisions de la réunion du 01/12/2026 (Ethan, Valentin, Léo, Evan). Détail : [`docs/choix_finaux.md`](docs/choix_finaux.md).

## 1. Stack

### Back-end : ASP.NET Core (C#)

Rapide, avec OpenAPI, OIDC et OAuth2 intégrés. C'est aussi l'occasion d'apprendre le C#, utile en game dev et très demandé à Lyon.

| Techno           | Verdict | Pourquoi                                                       |
| ---------------- | :-----: | -------------------------------------------------------------- |
| **ASP.NET Core** |   ✅    | Performant, OpenAPI / OIDC / OAuth2 natifs, nouveau langage.   |
| Fastify (Node)   |   ❌    | Bon contrat OpenAPI, mais rien de nouveau à apprendre.         |
| NestJS           |   ❌    | Structuré mais lourd, OpenAPI moins direct.                    |
| FastAPI (Python) |   ❌    | Simple, mais moins performant.                                 |
| Go               |   ❌    | Rapide, mais peu de SDK pour les services tiers.               |
| Elixir / Phoenix |   ❌    | Robuste, mais inconnu de l'équipe et full-stack (déconseillé). |

### Mobile : Expo (React Native)

On teste sur un vrai téléphone en scannant un QR code, et Android (exigé par le sujet) est ciblé nativement.

| Techno                  | Verdict | Pourquoi                                                     |
| ----------------------- | :-----: | ------------------------------------------------------------ |
| **Expo (React Native)** |   ✅    | Test immédiat via Expo Go, même langage (TS) que le web.     |
| Kotlin natif            |   ❌    | Très bon sur Android, mais un langage de plus pour l'équipe. |
| Flutter                 |   ❌    | Dart inconnu de l'équipe, rien à partager avec le web.       |

### Web : React + Vite

SPA simple, séparée du serveur, et même langage (TS) et même logique de composants que le mobile.

| Techno           | Verdict | Pourquoi                                               |
| ---------------- | :-----: | ------------------------------------------------------ |
| **React + Vite** |   ✅    | Écosystème riche (builder, i18n, a11y), proche d'Expo. |
| Vue              |   ❌    | Correct, mais rien à partager avec le mobile.          |
| Svelte           |   ❌    | Léger, mais inconnu de l'équipe.                       |
| Angular          |   ❌    | Très complet, mais lourd et inconnu de l'équipe.       |

### Base de données : PostgreSQL

Relationnel pour les users, workflows et exécutions, avec `jsonb` pour les paramètres des nœuds.

| Techno          | Verdict | Pourquoi                                                             |
| --------------- | :-----: | -------------------------------------------------------------------- |
| **PostgreSQL**  |   ✅    | Relationnel + `jsonb`, bien intégré à .NET, image Docker officielle. |
| MySQL / MariaDB |   ❌    | Proche, mais JSON moins bien indexable.                              |
| MongoDB         |   ❌    | Pas d'intégrité entre users, services et workflows.                  |
| SQLite          |   ❌    | Mal adapté aux écritures concurrentes de plusieurs workers.          |

## 2. Services

6 services, dont 4 en OAuth2 : seuils `S >= M + 1` et « moitié en OAuth2 » respectés.

| Service | OAuth2 | Actions / REActions                                         |
| ------- | :----: | ----------------------------------------------------------- |
| GitHub  |   ✅   | Issue crée, PR Merge, Créer issue, Ajouter commentaire      |
| Discord |   ✅   | Message posté, Envoyer message                              |
| Gmail   |   ✅   | Mail reçu, Envoyer mail                                     |
| YouTube |   ✅   | Vidéo ajoutée, Ajouter commentaire                          |
| Météo   |   —    | Prévision de pluie (service simple)                         |
| Timer   |   —    | Tout les jours à, Date atteinte (pour tester les workflows) |

Il faut `A + R >= 10` au total (pour 4 membres) et au moins 2 composants par service.

Faire un système création par user des action-reaction.

## 3. Fonctionnalités additionnelles

Total **8 points** = minimum requis pour 4 membres (`D >= 2 × M`). Modifiable une seule fois, au Milestone 2.

| ID            | Pts | En bref                                                                          |
| ------------- | :-: | -------------------------------------------------------------------------------- |
| `ENG-RETRY`   |  2  | Relancer une AREA qui plante, sans refaire un effet déjà produit.                |
| `ENG-ADR`     |  1  | Au moins 3 ADR, dont un sur le moteur de workflows.                              |
| `SEC-AUTH`    |  2  | Liste blanche des redirections, callbacks rejoués rejetés, limite de tentatives. |
| `SEC-CRYPTO`  |  2  | Tokens tiers chiffrés en base, clé hors du code et de la base.                   |
| `SYS-SECRETS` |  1  | Aucun secret dans Git, `.env.example` complet, scan Gitleaks.                    |

`SEC-AUTH` et `SEC-CRYPTO` exigent une note de preuve (modèle [`pdf/area-security_evidence.pdf`](pdf/area-security_evidence.pdf)).

## 4. Outils

Tout reste dans l'écosystème GitHub, plus Discord pour parler.

| Besoin        | Outil                  | Écartés             |
| ------------- | ---------------------- | ------------------- |
| CI/CD         | GitHub Actions         | Jenkins, GitLab CI  |
| Tâches        | GitHub Projects        | Jira, Trello        |
| Communication | Discord                | Slack               |
| Docs          | Markdown dans le dépôt | Notion, Google Docs |
| Secrets       | Gitleaks               | —                   |

## 5. Calendrier

Proposition de sprints d'une semaine, MVP 4 semaines après le début du projet.

| Sprint | Dates         | Objectif                                            |
| ------ | ------------- | --------------------------------------------------- |
| S1     | 23/11 → 02/12 | Exploration, POC                                    |
| **M1** | **02/12**     | **Plan**                                            |
| S2     | 03/12 → 06/12 | Socle, CI, squelettes des 3 projets                 |
| S3     | 07/12 → 13/12 | Auth, moteur de workflows, hooks                    |
| S4     | 14/12 → 16/12 | Intégration du MVP                                  |
| **M2** | **16/12**     | **MVP** (+ révision éventuelle des fonctionnalités) |
| Pause  | 16/12 → 03/01 | Marge                                               |
| S5     | 04/01 → 10/01 | Autres services, fonctionnalités additionnelles     |
| S6     | 11/01 → 17/01 | Preuves de sécurité, accessibilité, docs            |

## 6. Conseils architecture du maître Léandre

### Architectures à considérer

- Monolithe
- Monolithe modulaire
- Hexagonale
- En couches / en oignon, modulaire

### Design patterns

| Pattern                  | Avis | Remarque                                       |
| ------------------------ | :--: | ---------------------------------------------- |
| Observer                 |  ✅  |                                                |
| Factory                  |  ✅  |                                                |
| Chaîne de responsabilité |  ✅  |                                                |
| Singleton                |  ⚠️  | Correct si bien fait, mais à double tranchant. |
| Blackboard               |  ❌  | Mauvais choix ici.                             |

### Transfert de données

Utiliser des DTO, et définir clairement comment les données transitent entre les couches.
