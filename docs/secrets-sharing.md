# Partager les secrets de l'équipe

Les identifiants communs (client OAuth Google, compte SMTP) sont dans [`secrets.enc.env`](../secrets.enc.env), chiffré avec [SOPS](https://github.com/getsops/sops) et [age](https://github.com/FiloSottile/age). Les deux outils sont libres et gratuits, sans serveur.

Chaque membre a sa propre paire de clés :

* la **clé publique** (`age1…`) est listée dans [`.sops.yaml`](../.sops.yaml), elle n'a rien de secret ;

* la **clé privée** reste sur sa machine et ne se transmet jamais.

Il n'y a aucun mot de passe commun. Les noms des variables restent lisibles dans le fichier, seules les valeurs sont chiffrées.

## Première installation

### 1. Installer les outils

| Système         | Commande                                                                                                 |
| --------------- | -------------------------------------------------------------------------------------------------------- |
| Arch            | `sudo pacman -S sops age`                                                                                |
| Debian / Ubuntu | `sudo apt install age`, et `sops` depuis les [releases GitHub](https://github.com/getsops/sops/releases) |
| macOS           | `brew install sops age`                                                                                  |
| Windows         | `winget install SecretsOPerationS.SOPS` puis `winget install FiloSottile.age`                            |

### 2. Créer sa clé

Linux :

```sh
mkdir -p ~/.config/sops/age
age-keygen -pq=false -o ~/.config/sops/age/keys.txt
chmod 600 ~/.config/sops/age/keys.txt
```

macOS :

```sh
mkdir -p ~/"Library/Application Support/sops/age"
age-keygen -pq=false -o ~/"Library/Application Support/sops/age/keys.txt"
chmod 600 ~/"Library/Application Support/sops/age/keys.txt"
```

Windows (PowerShell) :

```powershell
New-Item -ItemType Directory -Force "$env:APPDATA\sops\age"
age-keygen -pq=false -o "$env:APPDATA\sops\age\keys.txt"
```

`-pq=false` donne une clé classique et courte. Les versions d'`age` antérieures à 1.3 ne connaissent pas cette option : la retirer, elles créent ce type de clé par défaut.

La commande affiche la clé publique (`age1…`). L'envoyer à un membre qui a déjà accès, par exemple sur Discord : elle n'est pas secrète. Seule la ligne `age1…` se partage, jamais le contenu de `keys.txt` (la ligne `AGE-SECRET-KEY-…` est la clé privée). Pour la réafficher : `age-keygen -y` suivi du chemin de `keys.txt`.

Garder une copie de `keys.txt` dans un gestionnaire de mots de passe.

### 3. Donner l'accès (par un membre qui l'a déjà)

Vérifier avec la personne, de vive voix, que la clé publique est bien la sienne. Puis, sur une branche :

1. Ajouter la clé sous `age:` dans `.sops.yaml`, et la personne au tableau [Qui a accès](#qui-a-accès).

2. Rechiffrer pour la nouvelle liste :

   ```sh
   sops updatekeys secrets.enc.env
   ```

## Récupérer les secrets

Après avoir tiré la branche qui contient sa clé, depuis la racine du dépôt :

```sh
sops decrypt secrets.enc.env
```

Recopier les lignes affichées dans `.env`, à la place des lignes du même nom. Puis :

```sh
docker compose up -d --force-recreate server web
```

## Modifier ou ajouter un secret

```sh
sops edit secrets.enc.env
```

Le fichier s'ouvre en clair dans `$EDITOR`, et il est rechiffré à la fermeture. Avec VS Code : `EDITOR="code --wait" sops edit secrets.enc.env`.

Git ne sait pas fusionner deux versions de ce fichier. En cas de conflit, garder l'une des deux puis refaire l'autre modification avec `sops edit`.

## Retirer un accès (départ, clé perdue ou volée)

1. Enlever la clé de `.sops.yaml` et la ligne du tableau.

2. Rechiffrer, puis changer la clé de chiffrement des données :

   ```sh
   sops updatekeys secrets.enc.env
   sops rotate --in-place secrets.enc.env
   ```

3. **Changer les secrets eux-mêmes.** La personne a pu les lire, et les anciennes versions restent dans l'historique Git.

   * Google : console Google Cloud → **Google Auth Platform → Clients** → ajouter un nouveau secret, puis désactiver l'ancien.

   * SMTP : [mots de passe d'application](https://myaccount.google.com/apppasswords) → révoquer l'ancien, en créer un nouveau.

4. Enregistrer les nouvelles valeurs avec `sops edit`, commiter et prévenir l'équipe.

## À ne jamais faire

* Commiter `keys.txt` ou un `.env`.

* Envoyer un secret en clair par Discord, mail ou capture d'écran.

* Déchiffrer ou afficher un secret dans un workflow GitHub Actions : le dépôt est public, ses logs aussi.

## Pourquoi ce choix

| Solution                      | Écartée parce que                                                                      |
| ----------------------------- | -------------------------------------------------------------------------------------- |
| Messagerie (Discord, mail)    | Le secret reste en clair dans l'historique, sans contrôle d'accès                      |
| GitHub Actions Secrets        | En écriture seule : faits pour la CI, on ne peut pas les relire                        |
| Google Cloud Secret Manager   | Service payant                                                                         |
| Bitwarden, organisation libre | Limitée à 2 personnes                                                                  |
| Base KeePassXC partagée       | Un mot de passe maître commun, qu'il faut lui-même partager et changer à chaque départ |

Limite de la solution retenue : le dépôt est public, donc le fichier chiffré l'est aussi, pour toujours. Si une clé privée fuit, toutes les versions qu'elle pouvait ouvrir sont lisibles : changer les secrets sans attendre.

Pour le développement local, on peut souvent se passer des secrets communs : avec `SMTP_USER` vide, les mails s'affichent dans les logs du serveur, et chacun peut créer son propre client OAuth (voir le [README](../README.md#google-login)).

## Qui a accès

| Membre       | Clé publique (début) |
| -----------  | -------------------- |
| LORAY-guy    | `age1wjx29trh`       |
| Vivicatchub  | `age13rv6jlnw`       |
| Xeuveusk     | `age1fsapxgpe`       |
| LeonardLeroy | `age1lzhqseha`       |