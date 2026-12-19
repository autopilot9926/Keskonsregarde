/*
 * Keskonsregarde - Web quiz.
 *
 * Added to the Web client by IndexHtmlMiddleware.
 * Titles and synopses come from metadata providers and are therefore untrusted: they are only ever
 * inserted with textContent. This file never uses innerHTML, and never reads or stores the token
 * itself: requests go through the ApiClient of Jellyfin.
 */
(function () {
    'use strict';

    if (window.__keskonsregarde) {
        return;
    }
    window.__keskonsregarde = true;

    const BUTTON_ID = 'kkButton';
    const RESULT_COUNT = 3;
    const LOGO_URL = new URL('logo.svg', document.currentScript?.src || new URL('../Keskonsregarde/web/', location.href)).href;

    const STRINGS = {
        fr: {
            button: 'Keskonsregarde ?',
            close: 'Fermer',
            back: 'Retour',
            step: 'Étape {0} sur 3',
            statusTitle: 'Découvrir ou revoir ?',
            durationTitle: 'Combien de temps devant vous ?',
            moodTitle: 'Quelle ambiance ?',
            Unwatched: 'Découvrir',
            UnwatchedHint: 'Un film jamais vu',
            Watched: 'Revoir',
            WatchedHint: 'Une valeur sûre',
            Any: 'Peu importe',
            Short: 'Court',
            ShortHint: 'Moins de 1 h 35',
            Medium: 'Moyen',
            MediumHint: 'De 1 h 35 à 2 h 10',
            Long: 'Long',
            LongHint: 'Plus de 2 h 10',
            Unwind: 'Se vider la tête',
            UnwindHint: 'Comédie, animation, aventure',
            Thrill: 'Frisson',
            ThrillHint: 'Horreur, thriller',
            Spectacle: 'Claque visuelle',
            SpectacleHint: 'SF, fantastique, action',
            Think: 'Réfléchir',
            ThinkHint: 'Drame, mystère, documentaire',
            moreOptions: 'Choisir les genres, la note ou l’époque',
            genres: 'Genres',
            rating: 'Note minimale',
            period: 'Époque',
            anyRating: 'Toutes',
            anyPeriod: 'Toutes',
            since: 'Depuis {0}',
            before: 'Avant {0}',
            draw: 'Tirer au sort',
            loading: 'Tirage en cours…',
            results: 'Ce soir, on regarde…',
            none: 'Votre compte n’a accès à aucun film pour le moment.',
            near: 'Peu de films correspondent exactement : voici aussi les plus proches.',
            allNear: 'Aucun film ne correspond exactement : voici les plus proches.',
            Genres: 'Autre ambiance', OtherWatched: 'Déjà vu', OtherUnwatched: 'Jamais vu', Duration: 'Autre durée', Rating: 'Note plus basse', Unrated: 'Pas de note', Period: 'Autre époque',
            error: 'Le tirage a échoué. Réessayez dans un instant.',
            tooMany: 'Trop de tirages d’affilée. Patientez une minute.',
            watch: 'Regarder',
            reroll: 'Relancer',
            edit: 'Modifier',
            minutes: '{0} min'
        },
        en: {
            button: 'What to watch?',
            close: 'Close',
            back: 'Back',
            step: 'Step {0} of 3',
            statusTitle: 'Something new or a rewatch?',
            durationTitle: 'How much time do you have?',
            moodTitle: 'What are you in the mood for?',
            Unwatched: 'Discover',
            UnwatchedHint: 'A movie you have never seen',
            Watched: 'Rewatch',
            WatchedHint: 'A safe bet',
            Any: 'Anything',
            Short: 'Short',
            ShortHint: 'Under 1 h 35',
            Medium: 'Medium',
            MediumHint: '1 h 35 to 2 h 10',
            Long: 'Long',
            LongHint: 'Over 2 h 10',
            Unwind: 'Unwind',
            UnwindHint: 'Comedy, animation, adventure',
            Thrill: 'Thrills',
            ThrillHint: 'Horror, thriller',
            Spectacle: 'Spectacle',
            SpectacleHint: 'Sci-fi, fantasy, action',
            Think: 'Food for thought',
            ThinkHint: 'Drama, mystery, documentary',
            moreOptions: 'Choose genres, rating or period',
            genres: 'Genres',
            rating: 'Minimum rating',
            period: 'Period',
            anyRating: 'Any',
            anyPeriod: 'Any',
            since: 'Since {0}',
            before: 'Before {0}',
            draw: 'Draw',
            loading: 'Drawing…',
            results: 'Tonight, let’s watch…',
            none: 'Your account has access to no movie yet.',
            near: 'Few movies match exactly, so here are the closest ones too.',
            allNear: 'No movie matches exactly: here are the closest ones.',
            Genres: 'Another mood', OtherWatched: 'Already watched', OtherUnwatched: 'Never watched', Duration: 'Another length', Rating: 'Lower rating', Unrated: 'Not rated', Period: 'Another period',
            error: 'The draw failed. Please try again in a moment.',
            tooMany: 'Too many draws in a row. Please wait a minute.',
            watch: 'Watch',
            reroll: 'Draw again',
            edit: 'Edit',
            minutes: '{0} min'
        }
    };

    const ICONS = {
        Any: 'casino', Unwatched: 'explore', Watched: 'replay', Short: 'hourglass_top', Medium: 'hourglass_full', Long: 'hourglass_bottom',
        Unwind: 'sentiment_very_satisfied', Thrill: 'bolt', Spectacle: 'rocket_launch', Think: 'psychology'
    };

    const CSS = `
#kkButton { display: inline-flex; align-items: center; gap: .5em; margin: 0 .3em; padding: .4em .7em;
  border: 0; border-radius: 2em; background: transparent; color: inherit; font: inherit; cursor: pointer; white-space: nowrap; }
#kkButton:hover, #kkButton:focus-visible { background: rgba(255, 255, 255, .12); }
#kkButton img { width: 1.6em; height: 1.6em; }
@media (max-width: 62em) { #kkButton span { display: none; } }
.kkDialog { width: min(52em, 94vw); max-height: 92vh; padding: 0; border: 0; border-radius: .6em; overflow: auto;
  background: var(--jf-palette-background-paper, #202020); color: var(--jf-palette-text-primary, #fff);
  font-family: inherit; font-size: 1rem; box-shadow: 0 1em 4em rgba(0, 0, 0, .7); }
.kkDialog::backdrop { background: rgba(0, 0, 0, .75); }
.kkDialog *, #kkButton { box-sizing: border-box; }
.kkHeader { display: flex; align-items: center; gap: .8em; padding: 1em 1.2em .4em; }
.kkHeader img { width: 2em; height: 2em; }
.kkHeader h2 { flex: 1; margin: 0; font-size: 1.35em; font-weight: 500; }
.kkHeader h2:focus { outline: none; }
.kkBody { padding: .6em 1.2em 1.4em; }
.kkMuted { color: var(--jf-palette-text-secondary, rgba(255, 255, 255, .7)); font-size: .88em; }
.kkProgress { height: 4px; margin: .5em 0 1.2em; border-radius: 2px; background: rgba(128, 128, 128, .3); overflow: hidden; }
.kkProgress div { height: 100%; background: linear-gradient(90deg, #AA5CC3, #00A4DC); }
.kkChoices { display: grid; grid-template-columns: repeat(auto-fit, minmax(13em, 1fr)); gap: .8em; }
.kkDialog button { min-height: 2.9em; padding: .6em 1.1em; border: 2px solid transparent; border-radius: .4em;
  background: rgba(128, 128, 128, .22); color: inherit; font: inherit; cursor: pointer; }
.kkDialog button:hover { background: rgba(128, 128, 128, .36); }
.kkDialog button:focus-visible, .kkDialog select:focus-visible, .kkDialog summary:focus-visible {
  outline: 2px solid var(--jf-palette-primary-main, #00a4dc); outline-offset: 2px; }
.kkDialog button:disabled { opacity: .4; cursor: default; }
.kkDialog button.kkPrimary { background: var(--jf-palette-primary-main, #00a4dc); color: #001b26; font-weight: 600; }
.kkDialog button.kkPrimary:hover { filter: brightness(1.12); }
.kkDialog button.kkChoice { display: flex; align-items: center; gap: 1em; min-height: 5em; text-align: start; }
.kkChoice > div { display: flex; flex-direction: column; gap: .25em; }
.kkChoice .material-icons { color: var(--jf-palette-primary-main, #00a4dc); font-size: 2em; }
.kkChoice strong { font-size: 1.1em; font-weight: 500; }
.kkDialog button[aria-pressed="true"] { border-color: var(--jf-palette-primary-main, #00a4dc); }
.kkDialog button.kkClose { min-height: 0; padding: .3em .7em; background: transparent; font-size: 1.3em; }
.kkMore { margin-top: 1.2em; }
.kkMore summary { padding: .4em 0; cursor: pointer; }
.kkMore fieldset { margin: .6em 0; padding: 0; border: 0; }
.kkMore legend { margin-bottom: .5em; }
.kkGenres { display: flex; flex-wrap: wrap; gap: .4em; max-height: 11em; padding: 3px; overflow: auto; }
.kkDialog .kkGenres button { min-height: 0; padding: .35em .9em; border-radius: 2em; }
.kkFields { display: flex; flex-wrap: wrap; gap: 1em; }
.kkFields label { display: flex; flex-direction: column; gap: .3em; }
.kkDialog select { min-width: 11em; padding: .6em; border: 1px solid rgba(128, 128, 128, .5); border-radius: .3em;
  background: var(--jf-palette-background-default, #101010); color: inherit; font: inherit; }
.kkActions { display: flex; flex-wrap: wrap; gap: .7em; margin-top: 1.3em; }
.kkCards { display: grid; grid-template-columns: repeat(3, 1fr); gap: 1em; }
.kkCard { display: flex; flex-direction: column; gap: .5em; min-width: 0; }
.kkCard h3 { margin: 0; font-size: 1.05em; font-weight: 500; overflow-wrap: anywhere; }
.kkCard p { display: -webkit-box; margin: 0; overflow: hidden; -webkit-box-orient: vertical; -webkit-line-clamp: 4; }
.kkNote { margin: 0 0 1em; }
.kkTags { display: flex; flex-wrap: wrap; gap: .4em; font-size: .8em; }
.kkTags span { padding: .15em .7em; border: 1px solid currentColor; border-radius: 1em; opacity: .8; }
.kkCard button { margin-top: auto; }
.kkPoster { max-height: 46vh; display: flex; align-items: center; justify-content: center; aspect-ratio: 2 / 3; border-radius: .4em;
  overflow: hidden; background: rgba(128, 128, 128, .18); }
.kkPoster img { width: 100%; height: 100%; object-fit: cover; }
.kkPoster img.kkNoPoster { width: 40%; height: auto; opacity: .5; }
@media (max-width: 40em) {
  .kkCards { grid-template-columns: 1fr; }
  .kkCard { display: grid; grid-template-columns: 6.5em 1fr; column-gap: 1em; align-content: start; }
  .kkCard .kkPoster { grid-row: 1 / span 5; align-self: start; }
}`;

    // ---------------------------------------------------------------- helpers

    function t(key, value) {
        const language = (document.documentElement.lang || navigator.language || 'en').toLowerCase();
        const text = STRINGS[language.startsWith('fr') ? 'fr' : 'en'][key];
        return value === undefined ? text : text.replace('{0}', value);
    }

    /** Creates an element. Strings become text nodes, so markup in them is displayed, never interpreted. */
    function el(tag, properties, ...children) {
        const node = document.createElement(tag);
        for (const [name, value] of Object.entries(properties || {})) {
            if (name.startsWith('aria-')) {
                node.setAttribute(name, value);
            } else {
                node[name] = value;
            }
        }
        node.append(...children.filter(child => child !== null && child !== undefined));
        return node;
    }

    function button(className, onclick, ...children) {
        return el('button', { type: 'button', className, onclick }, ...children);
    }

    function api(method, path, data) {
        const client = window.ApiClient;
        return client.ajax({
            type: method,
            url: client.getUrl(path),
            dataType: 'json',
            ...(data && { contentType: 'application/json', data: JSON.stringify(data) })
        });
    }

    // ---------------------------------------------------------------- quiz

    let dialog = null;
    let answers = null;
    let drawNumber = 0;

    function openQuiz() {
        if (dialog) {
            return;
        }

        answers = { WatchStatus: 'Any', Duration: 'Any', Mood: 'Any', Genres: [], MinCommunityRating: null, MinYear: null, MaxYear: null };
        dialog = el('dialog', { className: 'kkDialog' });
        dialog.setAttribute('aria-labelledby', 'kkTitle');
        dialog.addEventListener('close', () => {
            dialog.remove();
            dialog = null;
            drawNumber++;
        });
        dialog.addEventListener('click', event => {
            if (event.target === dialog) {
                dialog.close();
            }
        });
        // Otherwise the keyboard shortcuts of Jellyfin would react to keys meant for the quiz.
        dialog.addEventListener('keydown', event => event.stopPropagation());

        document.body.append(dialog);
        showStatus();
        dialog.showModal();
        dialog.querySelector('h2').focus();
    }

    function render(title, ...body) {
        const heading = el('h2', { id: 'kkTitle', tabIndex: -1 }, title);
        dialog.replaceChildren(
            el('div', { className: 'kkHeader' },
                el('img', { src: LOGO_URL, alt: '' }),
                heading,
                button('kkClose', () => dialog.close(), '×')),
            el('div', { className: 'kkBody' }, ...body));
        dialog.querySelector('.kkClose').setAttribute('aria-label', t('close'));
        dialog.scrollTop = 0;
        heading.focus();
    }

    function progress(step) {
        const bar = el('div');
        bar.style.width = `${step / 3 * 100}%`;
        return el('div', {},
            el('div', { className: 'kkMuted' }, t('step', step)),
            el('div', { className: 'kkProgress' }, bar));
    }

    function choices(field, values, next) {
        return el('div', { className: 'kkChoices' }, ...values.map(value => {
            const choice = button('kkChoice', () => {
                answers[field] = value;
                next();
            },
                el('span', { className: `material-icons ${ICONS[value]}`, 'aria-hidden': 'true' }),
                el('div', {}, el('strong', {}, t(value)), value === 'Any' ? null : el('span', { className: 'kkMuted' }, t(`${value}Hint`))));
            choice.setAttribute('aria-pressed', answers[field] === value);
            return choice;
        }));
    }

    function showStatus() {
        render(t('statusTitle'), progress(1), choices('WatchStatus', ['Unwatched', 'Watched', 'Any'], showDuration));
    }

    function showDuration() {
        render(t('durationTitle'), progress(2),
            choices('Duration', ['Short', 'Medium', 'Long', 'Any'], showMood),
            el('div', { className: 'kkActions' }, button('', showStatus, t('back'))));
    }

    function showMood() {
        const pickMood = () => {
            // A mood and a manual choice of genres exclude each other.
            answers.Genres = [];
            draw();
        };
        const moods = choices('Mood', ['Unwind', 'Thrill', 'Spectacle', 'Think', 'Any'], pickMood);
        const genres = el('div', { className: 'kkGenres' });

        render(t('moodTitle'), progress(3), moods, advancedOptions(genres),
            el('div', { className: 'kkActions' }, button('', showDuration, t('back'))));

        api('GET', 'Keskonsregarde/genres').then(available => {
            genres.replaceChildren(...available.Genres.map(genreButton));
        }).catch(() => { /* The moods remain usable without the list of genres. */ });
    }

    function genreButton(genre) {
        const node = button('', () => {
            const selected = !answers.Genres.includes(genre);
            answers.Genres = selected ? [...answers.Genres, genre].slice(-20) : answers.Genres.filter(name => name !== genre);
            [...node.parentElement.children].forEach(other =>
                other.setAttribute('aria-pressed', answers.Genres.includes(other.textContent)));
        }, genre);
        node.setAttribute('aria-pressed', answers.Genres.includes(genre));
        return node;
    }

    function advancedOptions(genres) {
        const rating = select([['', t('anyRating')], ...[5, 6, 7, 8].map(value => [value, `${value}+ / 10`])],
            answers.MinCommunityRating,
            value => { answers.MinCommunityRating = value ? Number(value) : null; });

        const periods = [['', t('anyPeriod')], ['2020-', t('since', 2020)], ['2010-', t('since', 2010)], ['2000-', t('since', 2000)],
            ['-1999', t('before', 2000)], ['-1979', t('before', 1980)]];
        const period = select(periods, periodOf(answers), value => {
            const [min, max] = value.split('-');
            answers.MinYear = min ? Number(min) : null;
            answers.MaxYear = max ? Number(max) : null;
        });

        const details = el('details', { className: 'kkMore' },
            el('summary', {}, t('moreOptions')),
            el('fieldset', {}, el('legend', { className: 'kkMuted' }, t('genres')), genres),
            el('div', { className: 'kkFields' },
                el('label', { className: 'kkMuted' }, t('rating'), rating),
                el('label', { className: 'kkMuted' }, t('period'), period)),
            el('div', { className: 'kkActions' }, button('kkPrimary', () => {
                answers.Mood = 'Any';
                draw();
            }, t('draw'))));
        details.open = answers.Genres.length > 0 || answers.MinCommunityRating !== null || periodOf(answers) !== '';
        return details;
    }

    function periodOf({ MinYear, MaxYear }) {
        return MinYear || MaxYear ? `${MinYear ?? ''}-${MaxYear ?? ''}` : '';
    }

    function select(options, current, onSelect) {
        const node = el('select', {}, ...options.map(([value, label]) => el('option', { value }, label)));
        node.value = current ?? '';
        node.onchange = () => onSelect(node.value);
        return node;
    }

    async function draw() {
        const current = ++drawNumber;
        render(t('loading'));

        let movies = [];
        let problem = null;
        try {
            movies = await api('POST', 'Keskonsregarde/suggest', { ...answers, Count: RESULT_COUNT });
        } catch (error) {
            problem = error?.status === 429 ? t('tooMany') : t('error');
        }

        // The dialog was closed, or another draw started, while waiting.
        if (current !== drawNumber) {
            return;
        }

        const near = movies.filter(movie => movie.Differences.length).length;
        render(t('results'),
            near ? el('p', { className: 'kkNote' }, t(near === movies.length ? 'allNear' : 'near')) : null,
            movies.length
                ? el('div', { className: 'kkCards' }, ...movies.map(card))
                : el('p', {}, problem ?? t('none')),
            el('div', { className: 'kkActions' },
                button('', draw, t('reroll')),
                button('', showStatus, t('edit'))));
    }

    function card(movie) {
        const facts = [
            movie.Year,
            movie.RuntimeMinutes && t('minutes', movie.RuntimeMinutes),
            movie.CommunityRating && `★ ${movie.CommunityRating.toFixed(1)}`
        ].filter(Boolean).join(' · ');

        return el('article', { className: 'kkCard' },
            el('div', { className: 'kkPoster' }, poster(movie)),
            el('h3', {}, movie.Name),
            el('div', { className: 'kkMuted' }, facts),
            movie.Differences.length ? el('div', { className: 'kkTags' }, ...movie.Differences.map(name => el('span', {}, differenceLabel(name, movie)))) : null,
            el('p', { className: 'kkMuted' }, movie.Overview ?? ''),
            button('kkPrimary', () => watch(movie), t('watch')));
    }

    /** Says in what way a movie differs from what was asked. */
    function differenceLabel(name, movie) {
        if (name === 'WatchStatus') {
            return t(answers.WatchStatus === 'Unwatched' ? 'OtherWatched' : 'OtherUnwatched');
        }
        return t(name === 'Rating' && !movie.CommunityRating ? 'Unrated' : name);
    }

    function poster(movie) {
        const placeholder = () => el('img', { src: LOGO_URL, alt: '', className: 'kkNoPoster' });
        if (!movie.HasPoster) {
            return placeholder();
        }

        const image = el('img', {
            src: window.ApiClient.getUrl(`Items/${encodeURIComponent(movie.Id)}/Images/Primary`, { maxHeight: 480, quality: 90 }),
            alt: ''
        });
        image.onerror = () => image.replaceWith(placeholder());
        return image;
    }

    /** Plays through the public remote control API, or opens the page of the movie if that is not possible. */
    async function watch(movie) {
        const client = window.ApiClient;
        dialog.close();

        try {
            const sessions = await client.getJSON(client.getUrl('Sessions', { deviceId: client.deviceId() }));
            const session = sessions.find(item => item.UserId === client.getCurrentUserId() && item.SupportsRemoteControl);
            if (session) {
                await client.ajax({
                    type: 'POST',
                    url: client.getUrl(`Sessions/${encodeURIComponent(session.Id)}/Playing`, { playCommand: 'PlayNow', itemIds: movie.Id })
                });
                return;
            }
        } catch {
            // Falls through to the page of the movie.
        }

        location.hash = `#/details?id=${encodeURIComponent(movie.Id)}&serverId=${encodeURIComponent(client.serverId())}`;
    }

    // ---------------------------------------------------------------- button

    let checkedUser = null;
    let enabled = false;
    let scheduled = false;

    function currentUser() {
        return window.ApiClient?.getCurrentUserId?.() || null;
    }

    /** Finds where the button goes: the header of the modern layout or that of the legacy one. */
    function findSlot() {
        if (/^#?\/(dashboard|configurationpage|metadata|video|login|selectserver|addserver|forgotpassword|wizard|quickconnect)/.test(location.hash.replace('#', ''))) {
            return null;
        }

        const legacy = document.querySelector('.skinHeader .headerRight');
        if (legacy && legacy.offsetParent) {
            return { parent: legacy, before: legacy.firstChild };
        }

        // Last element of the toolbar: the user menu.
        const toolbar = document.querySelector('.MuiAppBar-root .MuiToolbar-root');
        return toolbar ? { parent: toolbar, before: [...toolbar.children].filter(node => node.id !== BUTTON_ID).pop() } : null;
    }

    function placeButton() {
        const existing = document.getElementById(BUTTON_ID);
        const slot = enabled && currentUser() === checkedUser ? findSlot() : null;

        if (!slot) {
            existing?.remove();
        } else if (existing?.parentElement !== slot.parent) {
            existing?.remove();
            const node = el('button', { id: BUTTON_ID, type: 'button', title: t('button'), onclick: openQuiz },
                el('img', { src: LOGO_URL, alt: '' }),
                el('span', {}, t('button')));
            node.setAttribute('aria-label', t('button'));
            slot.parent.insertBefore(node, slot.before ?? null);
        }
    }

    async function refresh() {
        scheduled = false;
        const user = currentUser();

        if (user !== checkedUser) {
            checkedUser = user;
            enabled = false;
            let settings = null;
            if (user) {
                try {
                    settings = await api('GET', 'Keskonsregarde/settings');
                } catch {
                    // Without an answer, no button.
                }
            }
            enabled = settings?.WebButtonEnabled === true;
            setLibraryIcon(settings?.LibraryId);
        }

        placeButton();
    }

    // Jellyfin rebuilds its header while navigating, hence the observer. At most one check per frame.
    function schedule() {
        if (!scheduled) {
            scheduled = true;
            requestAnimationFrame(refresh);
        }
    }

    // ---------------------------------------------------------------- icon of the library

    const DIE = 'M19 3H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2V5a2 2 0 0 0-2-2zM7.5 18a1.5 1.5 0 1 1 0-3 1.5 1.5 0 0 1 0 3z'
        + 'm0-9a1.5 1.5 0 1 1 0-3 1.5 1.5 0 0 1 0 3zm4.5 4.5a1.5 1.5 0 1 1 0-3 1.5 1.5 0 0 1 0 3zm4.5 4.5a1.5 1.5 0 1 1 0-3 1.5 1.5 0 0 1 0 3z'
        + 'm0-9a1.5 1.5 0 1 1 0-3 1.5 1.5 0 0 1 0 3z';
    const iconStyle = el('style');

    /** Jellyfin shows a photo icon for this kind of library. Only the links to this one get the die, in every menu. */
    function setLibraryIcon(libraryId) {
        if (!/^[0-9a-f-]{32,36}$/i.test(libraryId || '')) {
            iconStyle.textContent = '';
            return;
        }

        const link = `a[href*="Id=${libraryId.replaceAll('-', '')}"]`;
        const mask = `url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'%3E%3Cpath d='${DIE}'/%3E%3C/svg%3E") center / contain no-repeat`;
        iconStyle.textContent = `${link} svg[data-testid="PhotoIcon"] { background: currentColor; -webkit-mask: ${mask}; mask: ${mask}; }
${link} svg[data-testid="PhotoIcon"] path { display: none; }
${link} .material-icons.photo::before { content: "\\eb40"; }`;
    }

    document.head.append(el('style', {}, CSS), iconStyle);
    new MutationObserver(schedule).observe(document.body, { childList: true, subtree: true });
    window.addEventListener('hashchange', schedule);

    // Sent by the dashboard page. The library takes a moment to be created.
    window.addEventListener('keskonsregarde-settings', () => setTimeout(() => {
        checkedUser = null;
        schedule();
    }, 3000));
    schedule();
})();
