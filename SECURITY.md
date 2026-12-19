# Security

To report a vulnerability, please use **Security → Report a vulnerability** on GitHub rather than a public issue.

## Review

This is a review by the authors, based on the OWASP Top 10 (2021), not an independent audit.

| Risk | What the plugin does |
|---|---|
| A01 Broken access control | Every route requires a signed-in user, except the script and the logo, which hold no data. The user comes from the access token; asking for someone else's data returns 403. Settings, draws and the list of videos are for administrators. Libraries, parental controls and playback rights are applied by Jellyfin for that user. |
| A02 Cryptographic failures | No secret is stored. Requests use the session of the Web client; the plugin never reads or saves its token. |
| A03 Injection | No SQL, shell command or HTML built from input. Titles and synopses are written as text. The names of draws are escaped in the metadata files. |
| A04 Insecure design | At most 10 movies per request and 60 draws per minute and per user. At least 3 seconds between two draws on a device. A trigger can never draw another trigger. |
| A05 Misconfiguration | Values out of bounds are refused on save and ignored if the file is edited by hand. |
| A06 Vulnerable components | No dependency is shipped: only the plugin's own file is installed. |
| A07 Authentication failures | Authentication is Jellyfin's. API keys without a user are refused for draws. |
| A08 Integrity failures | Releases are built by GitHub Actions; Jellyfin checks the checksum published in the manifest. |
| A09 Logging failures | Draws and errors are logged, without user name, session, token or path. |
| A10 Request forgery | The plugin makes no outgoing request. |

**Files.** The plugin only writes to, and only deletes from, its own folder, `data/keskonsregarde`. File names are made from random identifiers, never from a name typed by someone. The path of a custom video is only compared with those of the library, never opened, and `..` is refused.

**Known limits.** The name of a draw is visible to everyone who can see the library. The history of the last five suggestions is kept in memory only and is lost on restart.

---

# Français

Pour signaler une vulnérabilité, utilisez **Security → Report a vulnerability** sur GitHub plutôt qu'un ticket public.

Cette analyse est faite par les auteurs, d'après le Top 10 OWASP (2021). Ce n'est pas un audit indépendant.

| Risque | Ce que fait le plugin |
|---|---|
| A01 Contrôle d'accès | Chaque route exige un utilisateur connecté, sauf le script et le logo, qui ne contiennent aucune donnée. L'utilisateur est déduit du jeton d'accès ; demander les données d'un autre renvoie 403. Les réglages, les tirages et la liste des vidéos sont réservés aux administrateurs. Jellyfin applique les médiathèques, le contrôle parental et les droits de lecture de l'utilisateur. |
| A02 Cryptographie | Aucun secret n'est stocké. Les requêtes utilisent la session du client web ; le plugin ne lit ni n'enregistre jamais son jeton. |
| A03 Injection | Ni SQL, ni commande, ni HTML construits à partir d'une saisie. Les titres et synopsis sont écrits comme du texte. Les noms des tirages sont échappés dans les fichiers de métadonnées. |
| A04 Conception | 10 films par requête et 60 tirages par minute et par utilisateur au maximum. Au moins 3 secondes entre deux tirages sur un appareil. Un déclencheur ne peut jamais en tirer un autre. |
| A05 Configuration | Les valeurs hors limites sont refusées à l'enregistrement, et ignorées si le fichier est modifié à la main. |
| A06 Composants vulnérables | Aucune dépendance n'est livrée : seul le fichier du plugin est installé. |
| A07 Authentification | C'est celle de Jellyfin. Les clés d'API sans utilisateur sont refusées pour les tirages. |
| A08 Intégrité | Les versions sont construites par GitHub Actions ; Jellyfin vérifie la somme de contrôle publiée dans le manifeste. |
| A09 Journalisation | Les tirages et les erreurs sont journalisés, sans nom d'utilisateur, session, jeton ni chemin. |
| A10 Requêtes forgées | Le plugin n'émet aucune requête sortante. |

**Fichiers.** Le plugin n'écrit et ne supprime que dans son propre dossier, `data/keskonsregarde`. Les noms de fichiers viennent d'identifiants aléatoires, jamais d'un nom saisi. Le chemin d'une vidéo personnalisée est seulement comparé à ceux de la médiathèque, jamais ouvert, et `..` est refusé.

**Limites connues.** Le nom d'un tirage est visible de tous ceux qui voient la médiathèque. L'historique des cinq dernières suggestions reste en mémoire et se perd au redémarrage.
