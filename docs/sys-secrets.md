# SYS-SECRETS — Preuves

> « Prove secrets do not leak through source, images or logs. »

Dernière vérification : 12/12/2026, sur `dev`.

Toutes les commandes se lancent depuis la racine du dépôt.

## 1. Scan des secrets sur le contenu et l'historique

Gitleaks scanne tout l'historique Git à chaque PR et à chaque push sur `main`, dans le job `Secrets (Gitleaks + .env.example)` de `.github/workflows/ci.yml`.

Même commande que la CI, avec la même version et la même empreinte SHA-256 (valeurs `GITLEAKS_VERSION` et `GITLEAKS_SHA256` de `ci.yml`) :

```sh
GITLEAKS_VERSION=8.30.1 \
GITLEAKS_SHA256=551f6fc83ea457d62a0d98237cbad105af8d557003051f41f3e7ca7b3f2470eb \
bash scripts/ci/install-gitleaks.sh
gitleaks git . --redact --verbose
```

Sans rien installer, avec l'image Docker officielle de Gitleaks :

```sh
docker run --rm -v "$PWD:/repo:ro" zricethezav/gitleaks:v8.30.1 git /repo --redact --verbose
```

Résultat attendu : `no leaks found`. Aucun secret n'a jamais été commité, il n'y a donc rien à révoquer.

## 2. `.env.example` complet

Chaque variable lue par le code ou par `docker-compose.yml` est déclarée dans `.env.example`, avec un commentaire et une valeur sans danger (`change-me`). Le script vérifie aussi qu'aucun vrai `.env` n'est suivi par Git. Il tourne dans la CI.

```sh
bash scripts/ci/check-env-example.sh
```

Résultat attendu : `.env.example OK : 11 variable(s) déclarée(s) et décrite(s), aucune variable manquante.`

## 3. Un clone neuf démarre avec le fichier d'exemple

Cloner dans un dossier `area` : Docker Compose nomme les images d'après ce dossier (`area-server`, `area-web`), ce qu'utilise le point 4.

```sh
git clone -b dev https://github.com/La-GM-de-Tek/Area.git area && cd area
cp .env.example .env
docker compose up -d --build
curl -s -o /dev/null -w '%{http_code}\n' http://localhost:8080/health
curl -s -o /dev/null -w '%{http_code}\n' http://localhost:8081/
```

Résultat attendu : `200` pour le serveur et pour le client web.

## 4. Les secrets arrivent par l'environnement, jamais par l'image

- `.env` est ignoré par Git (`.gitignore`) et par Docker (`server/.dockerignore`, `web/.dockerignore`) : il n'entre jamais dans une image.
- `docker-compose.yml` passe les secrets aux conteneurs via `environment:`, avec `${VAR:?}` : la pile refuse de démarrer si une variable manque.
- `appsettings*.json` ne contient aucun mot de passe.

Avec la pile du point 3 démarrée :

```sh
docker image inspect area-server area-web --format '{{.Config.Env}}'
docker history --no-trunc area-server | grep -i -e password -e key
docker compose exec server sh -c 'ls -a /app | grep -i env'
```

Résultat attendu : aucune variable `POSTGRES_PASSWORD`, `TOKEN_ENCRYPTION_KEY` ni `GOOGLE_CLIENT_SECRET` ni `SMTP_PASSWORD` dans les images, aucune ligne pour les deux dernières commandes.

## 5. Aucun secret dans les logs

Mettre des valeurs reconnaissables dans `.env`, relancer la pile, l'utiliser, puis chercher ces valeurs dans tous les logs.

```sh
sed -i -e 's/^POSTGRES_PASSWORD=.*/POSTGRES_PASSWORD=pw-canary-7f3a/' \
       -e 's/^TOKEN_ENCRYPTION_KEY=.*/TOKEN_ENCRYPTION_KEY=key-canary-9b2c/' .env
docker compose down -v && docker compose up -d --build
curl -s http://localhost:8081/api/about.json > /dev/null
curl -s http://localhost:8080/health > /dev/null
docker compose logs --no-color | grep -E 'pw-canary|key-canary'
```

Résultat attendu : aucune ligne.

## 6. Partage des secrets dans l'équipe

Les identifiants communs sont chiffrés avec SOPS et age dans `secrets.enc.env`. Procédure et justification : [secrets-sharing.md](secrets-sharing.md).

```sh
grep -E '^(GOOGLE|SMTP)' secrets.enc.env
```

Résultat attendu : toutes les valeurs commencent par `ENC[AES256_GCM,`.

## À maintenir jusqu'au rendu final

- Chaque nouveau secret (identifiants OAuth, etc.) va dans `.env.example`, avec une description et une valeur sans danger, et arrive par `environment:` dans `docker-compose.yml`.
- `TOKEN_ENCRYPTION_KEY=change-me-base64-32-bytes` n'est pas une clé valide. Quand SEC-CRYPTO la lira, remplacer l'exemple par une clé valide sans valeur réelle, sinon le point 3 ne démarrera plus.
- Refaire les 6 vérifications avant le rendu final.
