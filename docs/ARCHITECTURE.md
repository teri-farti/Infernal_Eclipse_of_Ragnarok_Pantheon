# Архитектура Infernal Eclipse

Целевая платформа — Terraria 1.4.4, tModLoader, .NET 8 и C# 12. У каждого проекта одна точка входа `Core/<имя>.cs` с базовым классом `Mod`. Ниже описана целевая архитектура. Реализованные команды, контракты, проверки и ограничения сборки перечислены в [отчёте этапа 2](STAGE2.md). Интерфейс, шейдеры, сборка графических ресурсов и совместимые версии описаны в [руководстве по графике](VISUALS.md).

## Граф загрузки

Стрелка идёт от потребителя к зависимости. Обязательность в сборке и зависимость загрузчика учитываются отдельно.

| Потребитель | Связь | Цель |
| --- | --- | --- |
| IEoOC (Both) | автономное ядро | нет зависимостей от других проектов |
| IEoRP (Both) | modReferences | IEoOC |
| IEoRP | weakReferences и sortAfter | 23 Content, 22 CrossMods, RecipeBrowser |
| IEoL (Client) | sortAfter | IEoRP |
| IEoRu (Client) | translationMod, weakReferences для IEoRP, IEoOC, IEoL и sortAfter | CalamityRuTranslate, NoxusBossRu, IEoRP, IEoOC, IEoL |

При сборке `ProjectReference` задаёт порядок IEoOC → IEoRP и предоставляет общий тип EclipsePanel без копирования DLL ядра. При загрузке обязательную связь задаёт `build.txt`. Слабые ссылки допускают отсутствие внешнего мода. Порядок загрузки действует только при наличии цели. Полный состав из [реестра](MODLIST_MANIFEST.json) нужен для запланированной прогрессии.

Разрешение внешних имён сосредоточено в CrossModRefs и адаптерах CrossMod. Адаптеры проверяют доступность сторонних типов и методов во время загрузки. При отсутствии интеграции отключается только связанная функция с записью причины. Для вызовов между нашими модулями предусмотрены ModCallRouter с версией контракта, проверкой аргументов и явным результатом. Ядро не ссылается на контент, графику и перевод. При выгрузке SafeDetourManager снимает перехваты в обратном порядке, системы освобождают подписки и кэши.

## IEoRP и прогрессия

- PantheonProgressionSystem проверяет победу над Лунным лордом, запрос призыва Хранителя и результат резервного копирования на сервере. Призыв использует идентификатор 0. Система сохраняет прежние флаги мира для совместимости со старыми сохранениями.
- Источники лута для призыва — CalamityMod, InfernumMode, NoxusBoss, WoTM, ThoriumMod, FargowiltasSouls, SOTS, Redemption, ContinentOfJourney, EbonianMod, Consolaria, Clamity и CalamityEntropy. Определения NPC и предметов размещаются в Content. Рецепт и PantheonChecklistUI должны читать один набор требований. Переход к RecipeBrowser доступен при наличии интеграции.
- ClassDamageConverterSystem отвечает за сопоставление классов и типов урона. ClassStatsTabUI показывает результат. Численные ограничения принадлежат IEoOC. PantheonModMenu остаётся лёгким вариантом без клиентских зависимостей.

## IEoOC и эксплуатация мира

| Область | Ответственность и границы |
| --- | --- |
| Multiplayer | PacketQuarantineManager изолирует неисправный обработчик ModPacket с диагностикой. PrioritySyncQueue отдаёт приоритет боевым обновлениям. BossReconnectResync передаёт фазы, арену и таймеры при возврате игрока. CoopIFramesArbiter согласует окна неуязвимости на сервере. ClientSideSyncGuard отделяет клиентские расширения от проверки общего состояния. |
| Optimization | MiniProfilerSystem собирает затраты по модам для HUD и perf. VisualNoiseBudgetSystem регулирует визуальные эффекты в бою. ShaderTextureWarmup планирует порционную загрузку ресурсов Luminance и боссов на клиенте. Бюджеты для пыли, освещения, TileEntities, памяти, пула снарядов и ограничителя аудиоканалов разделены. Повторное использование объектов требует сброса состояния и сохранения сетевой идентичности. |
| Protection | WorldSnapshotManager сохраняет согласованную пару .wld и .twld до рискованных операций. UnkillableBossDetector сигнализирует о зависании, UnstuckFightManager отвечает за сброс. SafeBootGuard предлагает безопасный режим после двух последовательных сбоев, успешный запуск обнуляет счётчик. |
| Diagnostics и Compatibility/CrashFixes | DiagnosticsLogger связывает события с модом и версией. Команда `report` экспортирует отчёт с маскировкой имени пользователя. SafeBootModalUI открывает окно восстановления при входе в главное меню. Исправления сторонних модов изолируются по версии и отключаются независимо. |
| Rebalance | Общие правила в Core, отдельные таблицы для боссов, врагов, оружия, брони и аксессуаров. SoftCapTooltipPreview показывает исходное и итоговое значение из того же расчёта, что и игровая система, например `capped: +42% -> +28%`. |

### Генерация и восстановление

1. WorldSizeAdapter рассчитывает доступное место, WorldSizeWarningUI показывает рекомендацию на экране создания мира.
2. ReservationMap учитывает границы биомов и структур. StructureShiftPlacer ищет свободную позицию со сдвигом. При неудаче фиксируется конфликт с именем GenPass.
3. BiomeSeamSmoother обрабатывает стыки вне защищённых участков. ProgressionChestGuard проверяет обязательные сундуки и алтари, предусматривает резервный сундук у спавна для недоступного лута.
4. GenPassTimingLogger регистрирует длительность проходов. WorldAuditSystem читает карту конфликтов без изменения мира. StructureRepairSystem ограничивает пересборку выбранной структурой после проверки полномочий, границ и успешного снимка.

Интерфейс команд использует единый префикс `/ieooc`. Обработчики `diff`, `perf` и `worldaudit` выводят различия модов, профиль нагрузки и аудит мира. Изменяющие мир `unstuck` и `repair <structure>` требуют проверки прав на сервере. Настройки разделены между OptimizationConfig, CompatibilityConfig, RebalanceConfig и WorldProtectionConfig. Клиентские бюджеты не должны влиять на игровой результат.

## Клиентские расширения

**IEoL.** BlackHoleModMenu получает приоритет над PantheonModMenu при первом выборе стандартного меню или при переходе из базовой сборки. RenderCoordinator пересоздаёт собственные буферы после сброса устройства и освобождает их при переходе в мир. BlackHoleRenderer и ShaderLoader отвечают за чёрную дыру и HLSL. GraphicsCapabilities и PowerProfileDetector определяют профиль слабого ПК или Steam Deck с масштабом линзирования, лимитом FPS меню и переходом на SpriteBatch от батареи. VisualConfig хранит выбор пользователя. UI отвечает за тёмную тему. ClientSideGraphicsBridge координирует 11 модов Graphics. Luminance и HighFPSSupport остаются в Core, их визуальные адаптеры живут в IEoL.

**IEoRu.** Английские ключи принадлежат исходным модулям. Переводы и заполнение пробелов кроссмодов собраны в Localization/ru-RU_Mods.*.hjson. RuCompatibilityGuard и ClientSideRuBridge учитывают установленные CalamityRuTranslate и NoxusBossRu. TranslationOverrideSystem применяет локальные дополнения после внешних переводов. UntranslatedKeyLogger формирует локальный шаблон PR с именем мода, версией, ключом, исходной строкой и местом для перевода. Настройки ведёт LocalizationConfig. Переводы не меняют сетевые идентификаторы.

## Состав и проверка

| Набор | Workshop | Собственные | Всего модов | Ресурспаки |
| --- | ---: | --- | ---: | ---: |
| Core | 71 | IEoOC, IEoRP | 73 | 0 |
| FullLight | 82 | IEoOC, IEoRP, IEoL | 85 | 8 |
| RU_Addon | 2 | IEoRu | +3 | 0 |

Core объединяет А Content, Б Libraries, В CrossMods и Г QualityOfLife. FullLight добавляет Д Graphics. Дополнение Е Russian даёт 76 или 88 модов после объединения. В отличие от локальной выборки allinworks, Core включает InfernalEclipseAPI, HomewardRagnarok, homejourfarg, RagnarokOfRedemptionAPI, CalamityCrossmodVulnerabilities и WHummusMultiModBalancing. Седьмой мод ColoredFargoRelics относится к Graphics и входит в FullLight.

Перед выпуском проверить запуск каждой комбинации, отдельный сервер с ядром, подключение клиентов с графикой и переводом, отсутствие необязательных интеграций, повторную загрузку и восстановление мира на копии. Сборка DLL и сверка списков не подтверждают совместимость сторонних версий.
