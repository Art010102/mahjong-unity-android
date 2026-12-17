# Google Play Games, облачный прогресс и крашлоги: настройка

Код уже в игре, версия 1.5.1. Своих серверов и своего Google Cloud
для сейвов не нужно: прогресс живёт в Google аккаунте игрока
через Play Games Saved Games, крашлоги уходят в Firebase
Crashlytics. Осталось один раз настроить консоли и вставить
четыре значения в код: один ID Play Games и три значения Firebase.
Пока стоят заглушки, вход и крашлоги тихо выключены, игра работает
как раньше, офлайн с локальным прогрессом.

Официальные страницы, сверено 18 декабря 2026:

- Вход Play Games v2: https://developer.android.com/games/pgs/android/android-signin
- Saved Games: https://developer.android.com/games/pgs/android/saved-games
- Настройка в Play Console: https://developer.android.com/games/pgs/console/setup
- Включение Saved Games: https://developer.android.com/games/pgs/console/enable-features
- Crashlytics Android: https://firebase.google.com/docs/crashlytics/android/get-started
- Firebase Console: https://console.firebase.google.com/

## 1. Play Games Services в Play Console

1. Открой приложение в Play Console. Если приложения ещё нет,
   создай его, тип Game, пакет com.artemiev.mahjongsadplitok.
2. Слева Grow users, Play Games Services, Setup and management,
   Configuration.
3. Создай новый проект Play Games Services или выбери существующий
   Google Cloud проект, который предложит Console.
4. На странице Configuration под названием игры виден числовой
   Project ID, только цифры. Это и есть значение для кода.
5. Вставь его в Assets/_Project/Scripts/PlayGames/PlayGamesConfig.cs
   вместо 000000000000. При следующем открытии проекта Unity сама
   пропишет его в Android манифест. Больше ничего в коде трогать
   не надо.

## 2. OAuth credential и SHA-1

Без credential вход не заработает, это самая частая причина
ошибки конфигурации.

1. На той же странице Configuration, раздел Credentials, Add
   credential, тип Android.
2. Console предложит создать OAuth client в Google Cloud. Тип
   Android, package name com.artemiev.mahjongsadplitok, SHA-1
   отпечаток ключа, которым подписана сборка.
3. Для сборок из Google Play бери SHA-1 ключа Play App Signing:
   Play Console, Test and release, App integrity, App signing.
4. Для локального теста на телефоне сборка подписана другим
   ключом, отладочным или upload keystore. Для него нужен второй
   Android credential со своим SHA-1, иначе вход на телефоне
   упадёт, а из магазина будет работать. SHA-1 локального ключа
   показывает Unity в Publishing Settings или keytool по keystore.
5. Экран согласия OAuth: если Console попросит настроить, scopes
   games и games_lite, публикация сразу, проверка приложения для
   этих scopes не нужна. drive.appdata для Saved Games больше не
   требуется.
6. Сохрани credential и дождись, пока Console покажет его
   связанным с игрой.

## 3. Saved Games и тестеры Play Games (опция)

1. Configuration, Edit properties, Saved Games включить ON,
   Save. Активация может занять до 24 часов. Для немедленного
   теста на телефоне очисти данные приложения Google Play
   services в настройках Android.
2. По желанию, для проверки входа до публикации: Setup and
   management, Testers, добавь свой Google аккаунт. Пока
   конфигурация Play Games не опубликована, войти могут только
   тестеры. К закрытому тесту Google Play это отношения не имеет.
3. Когда всё проверено, опубликуй конфигурацию Play Games
   Services в Console, иначе обычные игроки войти не смогут.

## 4. Firebase Crashlytics

1. Открой https://console.firebase.google.com/ и создай проект,
   например Mahjong Garten der Steine. Google Analytics для
   крашлогов не обязателен, можно выключить.
2. В проекте Add app, Android, package name
   com.artemiev.mahjongsadplitok. SHA-1 для Crashlytics не нужен.
3. Скачай google-services.json. В репозиторий его класть не надо,
   из него нужны три значения:
   - ApiKey: client, api_key, current_key.
   - AppId: client, client_info, mobilesdk_app_id, вид
     1:1234567890:android:abcdef.
   - ProjectId: project_info, project_id.
4. Вставь три значения в Assets/_Project/Scripts/Crash/CrashConfig.cs
   вместо TODO заглушек.
5. Отчёты смотреть в Firebase Console, проект, DevOps and
   Engagement, Crashlytics. Первый отчёт может появиться через
   несколько минут после краша и следующего запуска игры.
6. Android vitals в Play Console работает сам без кода и без
   Firebase: Play Console, Quality, Android vitals. Там краши и
   ANR со всех устройств, но без наших custom keys.

## 5. Проверка на телефоне

1. Собери AAB или APK, установи на телефон, запусти. Вход в
   Play Games должен произойти сам при запуске, в меню справа
   сверху белая кнопка Google покажет имя игрока.
2. Пройди уровень, удали игру, установи заново, запусти. Звёзды,
   рекорды и открытые уровни должны вернуться из облака.
3. Тест крашлога: в главном меню пять раз нажми на штамп
   Version 1.5.1 внизу. Игра упадёт специально. Запусти её снова,
   через несколько минут отчёт появится в Firebase Crashlytics
   с ключами версии, языка, экрана и анонимного User ID.
4. Если вход не работает: проверь по порядку числовой ID в
   PlayGamesConfig.cs, credential с package name и SHA-1 именно
   того ключа, которым подписана установленная сборка, аккаунт
   в тестерах, включённый Saved Games, опубликованную
   конфигурацию.

## Что уже делает код

- Автовход при запуске: SDK Play Games v2 сам аутентифицирует
  игрока, игра проверяет isAuthenticated и один раз пробует
  signIn автоматически. Дальше только кнопка в меню, спама
  окнами нет. Выхода в v2 нет, аккаунт управляется в настройках
  Android.
- Кнопка Google в меню: белая, логотип G в фирменных цветах,
  состояния войти, вход выполнен с именем, недоступно. В
  редакторе видна и честно пишет, что вход работает на Android.
- Облачный сейв: один snapshot mahjong_progress, открытые
  уровни, звёзды, лучшие счета, времена, комбо, язык, звук.
  Синхронизация при входе, после победы и при сворачивании.
  Слияние без потерь, конфликт snapshot разрешается слиянием.
  Лимит snapshot 3 МБ, наш сейв около пары килобайт.
- Крашлоги: Crashlytics плюс NDK вариант для IL2CPP native
  крашей, необработанные C# исключения как non-fatal, custom
  keys версия, анонимный User ID, язык, экран, уровень,
  breadcrumbs по экранам. Advertising ID в крашлоги не кладётся.
- Разрешения приложения, весь список: INTERNET,
  ACCESS_NETWORK_STATE, AD_ID. Больше ничего.
