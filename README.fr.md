<p align="center"><img src="logo.png" alt="Keskonsregarde" width="480"></p>

<h1 align="center">Keskonsregarde pour Jellyfin</h1>

<p align="center">
Vous ne savez pas quoi regarder ? Répondez à trois questions, ou lancez une vidéo sur votre TV,<br>
et Jellyfin choisit un film selon votre envie du moment.
</p>

<p align="center">
<img alt="Jellyfin 10.10+" src="https://img.shields.io/badge/Jellyfin-10.10%20to%2012.4%2B-00a4dc">
<img alt="Licence GPL-3.0" src="https://img.shields.io/badge/licence-GPL--3.0-blue">
</p>

<p align="center"><a href="README.md">Read in English</a></p>

---

## Fonctionnalités

- **Un quiz en trois étapes dans le navigateur** : découvrir ou revoir, le temps dont vous disposez, l'ambiance. Trois films s'affichent, prêts à être lancés.
- **Fonctionne aussi sur la TV** : cochez une case et une médiathèque **Keskonsregarde** apparaît sur Android TV et les autres applications. Lancez l'une de ses vidéos et un film au hasard démarre à sa place.
- **Prêt à l'emploi** : six tirages sont fournis (surprise, soirée rapide, se vider la tête, frisson, claque visuelle, réfléchir). Modifiez-les ou ajoutez les vôtres depuis le tableau de bord.
- **Respecte chaque utilisateur** : un tirage ne choisit que des films que l'utilisateur a le droit de regarder.
- **Toujours une réponse** : quand trop peu de films correspondent exactement, les plus proches complètent les suggestions, et chaque carte dit ce qui diffère.
- **Pas toujours les mêmes** : les cinq derniers films qui vous ont été proposés sont mis de côté tant qu'il y en a d'autres.
- **Rien à configurer hors de Jellyfin** : aucun autre plugin, aucun fichier à modifier, aucune vidéo à créer.
- **Français et anglais**, selon la langue de Jellyfin.

## Captures d'écran

| Quiz | Suggestions |
|---|---|
| ![Quiz](docs/fr/quiz.png) | ![Suggestions](docs/fr/results.png) |

| Médiathèque pour la TV | Tableau de bord |
|---|---|
| ![Médiathèque](docs/fr/library.png) | ![Tableau de bord](docs/fr/dashboard.png) |

## Installation

1. Dans Jellyfin, ouvrez **Tableau de bord → Extensions → Dépôts** et ajoutez un dépôt avec cette adresse :

   ```
   https://raw.githubusercontent.com/autopilot9926/Keskonsregarde/main/manifest.json
   ```

2. Ouvrez le **Catalogue**, sélectionnez **Keskonsregarde** et cliquez sur **Installer**.
3. Redémarrez Jellyfin quand il le demande (**Tableau de bord → Redémarrer**).
4. Rechargez une fois le client web. Le bouton **Keskonsregarde ?** apparaît en haut de chaque page.

Fonctionne avec **Jellyfin 10.10, 10.11 et 12.x** : le catalogue propose de lui-même la version adaptée à votre serveur. Testé avec Jellyfin 10.10.7, 10.11.0, 10.11.11, 12.0 et 12.4, l'image Docker officielle et l'image linuxserver.io, y compris derrière un reverse proxy avec une URL de base.

## Utilisation

### Dans le navigateur

Cliquez sur **Keskonsregarde ?** et répondez aux trois questions. Cliquez ensuite sur **Regarder**, sur **Relancer** pour trois autres films, ou sur **Modifier** pour changer vos réponses. La dernière étape permet aussi de préciser les genres, la note ou l'époque.

### Sur la TV et les autres applications

1. Ouvrez **Tableau de bord → Keskonsregarde** et cochez **Utiliser aussi sur la TV et les autres applications**.
2. Sur la TV, ouvrez la nouvelle médiathèque **Keskonsregarde** et lancez une vidéo, par exemple **Frisson**. Après quelques secondes, la vidéo se ferme et un film au hasard démarre.

L'application doit accepter le contrôle à distance de Jellyfin, comme l'application Android TV officielle. Si vous limitez les médiathèques de certains utilisateurs, donnez-leur aussi accès à celle-ci. Si rien ne démarre, le journal du serveur dit pourquoi : cherchez `Trigger`.

Si l'application a perdu sa connexion au serveur, la vidéo continue jusqu'à son retour, pendant deux minutes au plus, puis le film démarre. Fermer la vidéo annule le tirage.

## Réglages

Tout se trouve dans **Tableau de bord → Keskonsregarde**. Chaque tirage a un nom, une ambiance, une durée et un statut de visionnage, et en option des genres, des années, une note minimale ou une vidéo à vous. L'icône de lecture essaie un tirage sans rien lancer.

| Réglage | Par défaut | Description |
|---|---|---|
| Utiliser sur la TV et les autres applications | Non | Crée la médiathèque et ses vidéos. Décocher les supprime. |
| Afficher le bouton dans le navigateur | Oui | Pris en compte au prochain chargement de la page. |
| Afficher le titre du film choisi | Oui | Court message sur la TV. `{title}` et `{year}` sont remplacés. |
| Message si aucun film n'est disponible | Aucun film disponible. | Affiché sur la TV si le compte n'a accès à aucun film. |
| Délai avant le film | 1500 ms | À augmenter si un appareil lent reste sur la vidéo. |
| Délai minimal entre deux tirages | 5 s | Par appareil, 3 s au minimum. |

## Comment les films sont choisis

1. Chaque film reçoit une note pour l'ambiance d'après **tous** ses genres, et pas un seul. Le fantastique ne suffit pas à faire une claque visuelle : *Le Seigneur des anneaux* convient, *Blanche-Neige* non. Pour **Claque visuelle**, les films récents et les fichiers 4K sont aussi mieux notés.
2. Les films qui conviennent à l'ambiance et à vos autres critères sont tirés au hasard. Plus un film convient et plus il est bien noté, plus il sort souvent. Les films d'une même saga ne prennent pas toutes les places.
3. S'il y en a moins de trois, les plus proches complètent : un film dix minutes trop long passe avant un film d'une autre ambiance. L'ambiance compte le plus, puis le statut de visionnage, la durée, la note et l'époque.
4. Les cinq dernières suggestions ne reviennent que s'il ne reste rien d'assez proche.

Les ambiances s'appuient sur les genres de vos films. Les noms français, anglais, allemands, espagnols, italiens, portugais et néerlandais sont reconnus :

| Ambiance | Recherche | Évite |
|---|---|---|
| Se vider la tête | Comédie, animation, familial, aventure | Horreur, guerre, thriller, drame |
| Frisson | Horreur, thriller, puis mystère et policier | Familial, animation, comédie |
| Claque visuelle | Science-fiction, action, fantastique, aventure | Familial, animation, comédie, romance, films très anciens |
| Réfléchir | Documentaire, drame, mystère, histoire | Horreur, familial, action |

## Sécurité

- **Chacun reste dans ses médiathèques.** Le serveur identifie l'utilisateur par sa session, jamais par ce qu'envoie le navigateur, et applique ses accès aux médiathèques et le contrôle parental.
- **Les réglages sont réservés aux administrateurs**, et chaque valeur est vérifiée par le serveur.
- **Les titres et synopsis sont affichés en texte brut** : une métadonnée ne peut pas exécuter de code dans la page.
- **Rien de sensible dans les journaux** : ni nom d'utilisateur, ni jeton, ni chemin de fichier.
- **Aucune modification de votre installation.** Le plugin n'écrit jamais dans les fichiers de Jellyfin ni dans vos médias. Il garde seulement ses vidéos dans le dossier de données de Jellyfin, et les supprime à la désinstallation.

L'analyse complète est dans [SECURITY.md](SECURITY.md#français).

## Licence

[GPL-3.0](LICENSE)
