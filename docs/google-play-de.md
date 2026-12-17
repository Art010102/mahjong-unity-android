# Google Play Listing Deutsch: Mahjong: Garten der Steine

Stand: 17. Dezember 2026. Standardsprache des Listings ist Deutsch.
Die App selbst startet ebenfalls auf Deutsch und bietet 40 Sprachen.

## Appname (maximal 30 Zeichen)

Mahjong: Garten der Steine

## Kurzbeschreibung (maximal 80 Zeichen)

100 ruhige Mahjong Level mit Sakura, Combo und persönlichen Rekorden.

Zeichen: 69.

## Vollständige Beschreibung (maximal 4000 Zeichen)

Mahjong: Garten der Steine ist ein ruhiges Mahjong Solitaire in einem
japanischen Garten. Fallende Sakurablüten, leuchtende Laternen, Bambus,
Drachen und Pagoden begleiten dich durch 100 handverlesene Level.

Finde freie Steinpaare und räume das Brett ab. Ein Stein ist frei, wenn
er oben nicht verdeckt ist und links oder rechts offen liegt. Blumen
passen zu jeder Blume, Jahreszeiten zu jeder Jahreszeit.

Das erwartet dich:

- 100 Level in 10 Kapiteln, vom Garten der Morgenröte bis zum Saal des
  Kaisers
- 20 verschiedene Formen: Schildkröte, Pyramide, Drache, Pagode,
  Schmetterling, Spirale und mehr
- Jede Anordnung hat garantiert eine Lösung, kein Level ist unmöglich
- Steigende Schwierigkeit von 48 Steinen auf 2 Ebenen bis 144 Steine
  auf 5 Ebenen
- Combo Punkte für schnelle Paare hintereinander
- Tipp, Zug zurücknehmen und Mischen, wenn du festhängst
- Sterne, Punkte und persönliche Rekorde für jedes Level: beste
  Punktzahl, beste Zeit und bestes Combo
- Ruhige Musik und sanfte Klänge, jederzeit abschaltbar
- 40 Sprachen, Deutsch ist die Standardsprache
- Ruhiges Banner am unteren Bildschirmrand, keine Vollbildwerbung
- Keine Käufe, kein Konto, das Spiel selbst funktioniert auch offline

Lehn dich zurück, atme durch und lass die Steine verschwinden. Ein
Level dauert wenige Minuten und passt in jede Pause.

## Kategorie und Tags

- Kategorie: Spiele, Puzzle
- Tags: Mahjong, Solitaire, Puzzle, Entspannung, Gedächtnis, Offline

## Grafiken, die noch gebraucht werden

- App Icon: 512 x 512 PNG, 32 Bit mit Alphakanal, maximal 1024 KB
- Feature Graphic: 1024 x 500 PNG oder JPG
- Mindestens 2, besser 4 bis 8 Telefon Screenshots, PNG oder JPG,
  Seitenverhältnis 16:9 oder 9:16, jede Seite 320 bis 3840 Pixel
- Optional Tablet Screenshots 7 Zoll und 10 Zoll

Vorschlag für Screenshots: Hauptmenü mit Sakura, ein mittleres Level,
die Levelkarte, die Rekorde und der Sieg Bildschirm mit Sternen.
Alle Screenshots auf Deutsch aufnehmen, passend zum Listing.

## Werbung, Datensicherheit und Inhalte

- Die App enthält Werbung: ein anchored adaptive Banner von Google
  AdMob am unteren Bildschirmrand, im Hauptmenü, auf der Levelkarte,
  in den Rekorden, in der Sprachauswahl und im Spiel. Keine
  Interstitials, keine Rewarded Ads, keine Werbung über den Steinen.
- Aktuell sind Googles offizielle Test IDs eingebaut, Testwerbung
  bringt kein Geld. Vor der Veröffentlichung in AdMob eine eigene
  App und eine eigene Banner Anzeigeneinheit anlegen und die zwei
  Werte in Assets/_Project/Scripts/Ads/AdsConfig.cs ersetzen,
  UseTestAds auf false setzen. Die App ID im Android Manifest wird
  beim nächsten Öffnen des Projekts automatisch synchronisiert.
  Ohne eigene IDs gibt es keinen Umsatz.
- In AdMob unter Privacy and messaging die Consent Nachrichten
  anlegen, sonst kann die UMP Form im Spiel nichts anzeigen. Die
  App fragt Werbung erst an, wenn canRequestAds() es erlaubt, und
  zeigt die Datenschutzeinstellungen, wenn UMP eine Privacy Options
  Schaltfläche verlangt.
- Advertising ID: Ja, die App nutzt die Advertising ID über das
  Google Mobile Ads SDK, Berechtigung AD_ID ist deklariert. In der
  Play Console die Advertising ID Deklaration ausfüllen: Zwecke
  Werbung, Analyse und Betrugsprävention.
- Unser eigener Code liest die Advertising ID nicht und verknüpft
  sie nicht mit der lokalen anonymen User ID. Diese Verknüpfung
  wäre ohne ausdrückliche Einwilligung ein Verstoß gegen die Google
  Play Richtlinie zum Zurücksetzen der Advertising ID.
- Data safety Formular, nach Googles offizieller Deklaration für
  das Google Mobile Ads SDK. Erhoben und geteilt werden durch das
  SDK automatisch:
  - Device or other IDs: Android Advertising ID, App Set ID und
    gegebenenfalls IDs angemeldeter Konten auf dem Gerät.
  - App interactions: App Start, Tippen und Videoansichten.
  - Diagnostics: Crash Logs, App Startzeit, Hang Rate und
    Energieverbrauch.
  - Approximate location: aus der IP Adresse geschätzte allgemeine
    Position. Kein genauer Standort, keine Standort Berechtigung.
  - Zwecke für alle: Werbung, Analyse und Betrugsprävention.
  - Daten werden bei der Übertragung verschlüsselt. Nutzer können
    die Advertising ID in den Android Einstellungen zurücksetzen
    oder löschen.
- Lokal auf dem Gerät bleiben Fortschritt, Rekorde, Sprache, Ton
  Einstellung und die anonyme User ID im PlayerPrefs. Die User ID
  wird nicht an unsere Server gesendet, es gibt keine eigenen
  Server, und sie ist mit keinen persönlichen Daten verknüpft.
- Datenschutzerklärung: Text liegt in docs/privacy-policy-de.md
  und docs/privacy-policy-en.md. Für die Play Console muss sie
  unter einer öffentlichen URL erreichbar sein, zum Beispiel als
  Seite im Repository oder auf einer eigenen Website, und die URL
  wird in der Play Console eingetragen.
- Zielgruppe: alle Altersgruppen, keine Gewalt, keine Glücksspiel
  Elemente. Fragebogen zur Alterseinstufung entsprechend
  ausfüllen, Werbung im Fragebogen angeben.

## Technische Checkliste vor dem Upload

1. Release Build als Android App Bundle (.aab), nicht als APK.
2. Ziel API: Neue Apps müssen seit 31. August 2026 Android 16,
   API 36 oder höher, anvisieren. Im Projekt steht Ziel SDK auf
   automatisch höchstem installiertem SDK. Vor dem Build prüfen, dass
   im Editor ein Android SDK 36 oder höher installiert ist.
3. Min API 26, IL2CPP, ARM64 sind im Projekt bereits eingestellt.
4. Eigenen Upload Keystore erzeugen und sicher sichern, Passwörter
   getrennt aufbewahren. Play App Signing in der Console aktivieren.
5. Versionscode bei jedem Upload erhöhen, Versionsname pflegen.
6. AAB auf einem echten Gerät testen: Start auf Deutsch, Sprache
   wechseln, Rekorde, Ton an und aus, ein Level komplett spielen,
   Consent Form, Banner unten ohne Überdeckung der Steine,
   Datenschutzeinstellungen und User ID in den Rekorden prüfen.
   Mit Test IDs muss Testwerbung erscheinen, mit eigenen IDs
   niemals auf eigene Werbung klicken.
7. Persönliches Entwicklerkonto, das nach dem 13. November 2023
   erstellt wurde: zuerst geschlossener Test mit mindestens
   12 Testern über 14 Tage, danach Produktion beantragen.
8. Entwicklerkonto kostet einmalig 25 USD, Identität wird geprüft.
