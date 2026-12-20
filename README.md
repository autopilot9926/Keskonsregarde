<p align="center"><img src="logo.png" alt="Keskonsregarde" width="480"></p>

<h1 align="center">Keskonsregarde for Jellyfin</h1>

<p align="center">
Can't decide what to watch? Answer three questions, or play one video on your TV,<br>
and Jellyfin picks a movie that matches your mood.
</p>

<p align="center">
<img alt="Jellyfin 10.10+" src="https://img.shields.io/badge/Jellyfin-10.10%20to%2012.4%2B-00a4dc">
<img alt="License GPL-3.0" src="https://img.shields.io/badge/license-GPL--3.0-blue">
</p>

<p align="center"><a href="README.fr.md">Lire en français</a></p>

---

## Features

- **A three-step quiz in the browser**: new or already watched, how much time you have, what mood you are in. Three movies come up, ready to play.
- **Works on TV too**: tick one box and a **Keskonsregarde** library appears on Android TV and other apps. Play one of its videos and a random movie starts in its place.
- **Ready to use**: six draws are provided (surprise, quick evening, unwind, thrills, spectacle, food for thought). Change them or add your own from the dashboard.
- **Respects each user**: a draw only picks movies that the user is allowed to watch.
- **Always an answer**: when too few movies match exactly, the closest ones complete the suggestions, and each card says what differs.
- **Never the same three**: the last five movies suggested to you are set aside while there are others to offer.
- **Nothing to configure outside Jellyfin**: no other plugin, no file to edit, no video to create.
- **English and French**, following Jellyfin's language.

## Screenshots

| Quiz | Suggestions |
|---|---|
| ![Quiz](docs/quiz.png) | ![Suggestions](docs/results.png) |

| Library for TV | Dashboard |
|---|---|
| ![Library](docs/library.png) | ![Dashboard](docs/dashboard.png) |

## Installation

1. In Jellyfin, open **Dashboard → Plugins → Repositories** and add a repository with this URL:

   ```
   https://raw.githubusercontent.com/autopilot9926/Keskonsregarde/main/manifest.json
   ```

2. Open **Catalog**, select **Keskonsregarde** and click **Install**.
3. Restart Jellyfin when asked (**Dashboard → Restart**).
4. Reload the web client once. The **What to watch?** button now appears at the top of every page.

Works with **Jellyfin 10.10, 10.11 and 12.x**: the catalog offers the build that suits your server by itself. Tested with Jellyfin 10.10.7, 10.11.0, 10.11.11, 12.0 and 12.4, the official Docker image and the linuxserver.io image, including behind a reverse proxy with a base URL.

## Usage

### In the browser

Click **What to watch?** and answer the three questions. Then click **Watch**, **Draw again** for three other movies, or **Edit** to change your answers. The last step can also be refined by genre, rating or period.

### On TV and in other apps

1. Open **Dashboard → Keskonsregarde** and tick **Also use it on TV and in other apps**.
2. On the TV, open the new **Keskonsregarde** library and play a video, for example **Thrills**. After a few seconds, the video closes and a random movie starts.

The app must accept remote control from Jellyfin, as the official Android TV app does. If you restrict users to certain libraries, give them access to this one too. If nothing starts, the server log says why: look for `Trigger`.

If the app has lost its connection to the server, the video keeps playing until it comes back, for two minutes at most, then the movie starts. Closing the video cancels the draw.

## Settings

Everything is in **Dashboard → Keskonsregarde**. Each draw has a name, a mood, a running time and a watched status, and optionally genres, years, a minimum rating or a video of your own. The play icon tries a draw without starting anything.

| Setting | Default | Description |
|---|---|---|
| Use it on TV and in other apps | Off | Creates the library and its videos. Unticking removes them. |
| Show the button in the browser | On | Applied the next time the page is loaded. |
| Show the title of the chosen movie | On | Short message on the TV. `{title}` and `{year}` are replaced. |
| Message when no movie is available | No movie available. | Shown on the TV if the account has access to no movie. |
| Delay before the movie | 1500 ms | Increase it if a slow device stays on the video. |
| Minimum time between two draws | 5 s | Per device, 3 s at least. |

## How movies are chosen

1. Each movie gets a score for the mood from **all** its genres, not just one. Fantasy alone does not make a spectacle: *The Lord of the Rings* qualifies, *Snow White* does not. For **Spectacle**, recent movies and 4K files also score higher.
2. Movies that suit the mood and meet your other criteria are drawn at random. The better the fit and the rating, the more often a movie comes out. Movies of one saga do not take all the places.
3. If there are fewer than three, the closest ones are added: a movie ten minutes too long comes before a movie of another mood. The mood counts most, then the watched status, the running time, the rating and the period.
4. The last five suggestions only come back when nothing close enough is left.

Moods rely on your movies' genres. English, French, German, Spanish, Italian, Portuguese and Dutch names are recognized:

| Mood | Looks for | Avoids |
|---|---|---|
| Unwind | Comedy, animation, family, adventure | Horror, war, thriller, drama |
| Thrills | Horror, thriller, then mystery and crime | Family, animation, comedy |
| Spectacle | Science fiction, action, fantasy, adventure | Family, animation, comedy, romance, very old movies |
| Food for thought | Documentary, drama, mystery, history | Horror, family, action |

## Security

- **Each user stays in their own library.** The server identifies the user from their session, never from what the browser sends, and applies their library access and parental controls.
- **Settings are for administrators only**, and every value is checked on the server.
- **Titles and synopses are displayed as plain text**, so metadata cannot run code in the page.
- **Nothing sensitive in the logs**: no user name, token or file path.
- **No changes to your installation.** The plugin never writes to Jellyfin's files or to your media. It only keeps its videos in Jellyfin's data folder, and uninstalling it removes them.

The full review is in [SECURITY.md](SECURITY.md).

## License

[GPL-3.0](LICENSE)
