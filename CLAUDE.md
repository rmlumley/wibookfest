# Wisconsin Book Festival schedule builder (proof of concept)

Static site for Netlify, no database. Users pick events from the Fall
Celebration lineup and get a shareable link, an .ics download, and a
1080×1920 Instagram Story image drawn on <canvas>.

## Decisions
- Event data: title, authors (featured authors only, not hosts or
  moderators), date, start, end, venue, room, url.
- Each event is keyed by its URL slug, plus a permanent short number used
  in share links (#s-4.9.15). Never renumber or reuse a number.
- Picks live in the URL hash, mirrored to localStorage.
- Source site: wisconsinbookfestival.org (Drupal 10). Its robots.txt
  blocks paginated schedule pages, so don't scrape ?page=N.
  Individual event pages are fine to fetch.