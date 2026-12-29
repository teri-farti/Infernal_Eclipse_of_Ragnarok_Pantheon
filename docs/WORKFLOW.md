# Рабочий процесс

## Сборка

Нужны SDK .NET с поддержкой net8.0 (базовый SDK 8), среда выполнения .NET 8 и установленный tModLoader для Terraria 1.4.4. Для манифестов достаточно Python 3.9+ без внешних пакетов. Выполняйте команды из корня репозитория. Переменная TMODLOADER_PATH указывает на каталог с tMLMod.targets и tModLoader.dll. Если она ещё не задана, можно получить путь интерактивно.

PowerShell

```powershell
$env:TMODLOADER_PATH = Read-Host 'Каталог tModLoader'
./scripts/build_all.ps1 -CompileOnly
./scripts/build_all.ps1
```

Bash на Linux, Steam Deck и macOS

```bash
read -r -p 'Каталог tModLoader: ' TMODLOADER_PATH
export TMODLOADER_PATH
./scripts/build_all.sh --compile-only
./scripts/build_all.sh
```

Первая команда сборки проверяет DLL, вторая упаковывает четыре .tmod с помощью локальных целей tModLoader. Проекты собираются последовательно, так как упаковщик использует общий каталог. Результат по умолчанию находится в `artifacts/tModLoader/Mods`. Для IDE откройте InfernalEclipseEcosystem.sln после установки переменной окружения. Если установленная версия tML не экранирует аргументы -build и -eac, используйте путь к рабочей копии без пробелов.

## Архивы для игроков

После `python scripts/build_release.py` и `python scripts/test_release.py` выполните `python scripts/build_portable.py`. В `dist/portable` появятся четыре полных ZIP и SHA256SUMS.txt. Проверьте их командой `python scripts/test_release.py --portable`. Публикация из `dist/release` по-прежнему содержит только собственные моды. Перед отдельной публикацией полных ZIP проверьте разрешения авторов сторонних материалов.

Для локальной сборки укажите `--archive` с каталогом проверенных файлов `<Workshop ID>/<версия tML>/<мод>.tmod` и `--resources` с каталогом `<ID>/pack.json` и `<ID>/Content`. По умолчанию используются `IEO_WORKSHOP` или `artifacts/pack100-pins`, а для ресурсов — `Mods/allinneeds/resource`. Ресурсы FullLight распаковываются в `Save/ResourcePacks`. Play проверяет моды и использует их прямо из `Mods`. Обычная установка tModLoader и сохранения других профилей остаются отдельно.

## Манифесты

В [реестре](MODLIST_MANIFEST.json) ключ мода соответствует внутреннему имени с учётом регистра, значение — строковый Workshop ID. Источник сверки — allinneeds/mods и allinneeds/resource. Версия tML взята из allinworks/Mods/tmlversion.txt. Это метка экспорта, версии сторонних модов не закреплены. Для воспроизведения манифестов локальные архивы не требуются.

```sh
python scripts/sync_modpacks.py --check
python scripts/sync_modpacks.py
python scripts/sync_modpacks.py --with-ru Core
python scripts/sync_modpacks.py --with-ru FullLight
```

В системах с командой python3 используйте её вместо python. Проверка --check ничего не записывает и возвращает ненулевой код при расхождении. Запуск без параметров обновляет три каталога modpacks. При изменении состава правьте реестр, согласуйте размеры секций в скрипте и списки IEoRP/build.txt, затем перегенерируйте файлы и повторите проверку. Добавление --check к --with-ru проверяет соответствующий объединённый вариант.

## Подготовка к тестированию

1. Выберите InfernalEclipse_Core или InfernalEclipse_FullLight из modpacks. Для русского языка используйте объединённый каталог из artifacts/ModPacks с суффиксом _RU. Отдельный RU_Addon содержит только три добавления. Замена основного enabled.json файлом дополнения отключит базовый список.
2. Создайте тестовую копию выбранного каталога. Вложенная папка Mods следует [формату экспорта tModLoader](https://github.com/tModLoader/tModLoader/blob/1.4.4/patches/tModLoader/Terraria/ModLoader/UI/UIModPacks.cs). enabled.json перечисляет все внутренние имена. install.txt содержит только Workshop ID сторонних модов по одному на строку. tmlversion.txt хранит версию загрузчика.
3. Подготовьте соответствующие .tmod в папке Mods тестовой копии. Собственные файлы возьмите из результата сборки, сторонние установите через Workshop по списку install.txt. Проверьте версии и обязательные зависимости. Перенесите каталог набора в Mods/ModPacks профиля tModLoader под свободным именем. Откройте Workshop → Mod Packs и проверьте список до активации. Манифесты не содержат бинарных файлов.
4. Для FullLight подпишитесь на восемь ресурсов по ID из ResourcePacks/enabled.json и включите их отдельно в меню ресурспаков. Скрипт apply_profile.py из релиза переносит этот порядок в config.json закрытого клиента. Порядок конфликтующих текстур проверяйте визуально.
5. Для сетевой проверки начните с Core, сверив стороны загрузки сторонних модов. Добавляйте IEoL и IEoRu только клиенту. Проверяйте на отдельном тестовом мире.

## Git

Основная ветка — main. Код модов хранится в mods с нижним регистром корневого имени. На Windows локальный Mods может указывать в тот же каталог. Не добавляйте архивы allinneeds, allinworks и withoutmods. Каталоги модулей используют PascalCase, имена служебных файлов сохраняют формат tML. Перед коммитом выполните проверку манифестов, сборку и `git diff --cached --check`. Для Bash сохраняйте исполняемый бит. Правила переводов строк задаёт .gitattributes.
