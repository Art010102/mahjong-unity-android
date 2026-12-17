# Пакет Google Play Console

Всё для загрузки Mahjong: Garten der Steine в Google Play, кроме самой
сборки AAB и скриншотов с устройства.

- `de-DE/` тексты листинга: название, короткое и полное описание,
  категория, теги, контактный email заглушка TODO.
- `graphics/` иконка 512 x 512, feature graphic 1024 x 500 и промо
  MOCKUP 1080 x 1920. Рядом с каждым PNG лежит base64 двойник
  `.png.b64.txt`, потому что репозиторий пушится текстом и бинарные
  файлы могут не уехать. Восстановление:
  `python3 tools/generate_store_art.py --restore`.
  Перегенерация из арта игры: `python3 tools/generate_store_art.py`.
- `screenshots/README.md` как снять настоящие скриншоты в Unity Device
  Simulator и какие экраны нужны. MOCKUP скриншотом не является.
- `console-answers-ru.md` готовые ответы всех анкет Console: реклама,
  Advertising ID, Data safety, рейтинг, аудитория, доступ, финансы,
  здоровье, новости.
- `privacy-policy.html` политика конфиденциальности на немецком и
  английском для публичного URL, например GitHub Pages. Pages не
  включён, email и URL пока заглушки TODO.
- `RELEASE_CHECKLIST.md` шаги загрузки по порядку и блокеры вне кода.

Проверка пакета цифрами: `python3 tools/check_store_listing.py`.
