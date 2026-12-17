# Store Listing de-DE: Mahjong: Garten der Steine

Standardsprache des Listings in der Play Console: Deutsch (de-DE).
Die App startet ebenfalls auf Deutsch, 40 Sprachen sind im Spiel wählbar.

## Felder zum Kopieren

- Appname, Datei `title.txt`, Limit 30 Zeichen: Mahjong: Garten der Steine
- Kurzbeschreibung, Datei `short-description.txt`, Limit 80 Zeichen:
  100 ruhige Mahjong Level mit Sakura, Combo und persönlichen Rekorden.
- Vollständige Beschreibung, Datei `full-description.txt`, Limit 4000 Zeichen.
  Die Datei enthält nur den Beschreibungstext, ohne Überschriften, direkt kopierbar.

Genaue Zeichenzahlen prüft `python3 tools/check_store_listing.py`.

## Kategorie und Tags

- Kategorie: Spiele, Puzzle (Games, Puzzle)
- Tags in der Console aus der Vorschlagsliste wählen, passend sind:
  Mahjong, Solitaire, Puzzle, Entspannung, Gedächtnis, Offline, Sakura,
  Brettspiel, Einzelspieler

## Kontaktdaten

- Kontakt E-Mail: TODO vor dem Einreichen echte Entwickler E-Mail eintragen,
  zum Beispiel TODO-developer@example.com. Diese Adresse ist eine
  Platzhalter Adresse und darf so nicht eingereicht werden. Google zeigt
  die Kontakt E-Mail öffentlich im Store Eintrag.
- Website: TODO optional, leer lassen oder echte URL eintragen.
- Datenschutzerklärung URL: TODO öffentliche URL eintragen, siehe
  `store-listing/privacy-policy.html` und RELEASE_CHECKLIST.md.

## Grafiken

- `store-listing/graphics/icon-512.png`, 512 x 512 PNG.
- `store-listing/graphics/feature-graphic-1024x500.png`, 1024 x 500 PNG.
- `store-listing/graphics/promo-MOCKUP-1080x1920.png` ist ein Promo
  Mockup, kein Gameplay, nicht als Screenshot einreichen.
- Echte Screenshots: Anleitung in `store-listing/screenshots/README.md`.

Neu erzeugen oder aus den base64 Zwillingen wiederherstellen:
`python3 tools/generate_store_art.py` beziehungsweise
`python3 tools/generate_store_art.py --restore`.
