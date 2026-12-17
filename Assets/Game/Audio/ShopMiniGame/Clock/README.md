`ShopClock_TimeUp.wav` — часы магазина, время вышло (7:00). 11,07 с, моно, 44,1 кГц.

Источник: «Schlag Kuckucksuhr Beispiel 01.ogv», автор HNH, Wikimedia Commons (https://commons.wikimedia.org/wiki/File:Schlag_Kuckucksuhr_Beispiel_01.ogv), CC BY-SA 3.0 (https://creativecommons.org/licenses/by-sa/3.0/).

Что изменено: взят только удар молоточка по звуковой пружине, без кукушки; убраны щелчки хода часов поверх звона, конец звона плавно погашен. Три удара через 1,7 с, каждый на полтона ниже; 1 с тишины; четвёртый удар на 6 полутонов ниже первого, растянут вдвое без смены высоты и громче на 6 дБ. Скрипт сборки — gm/concepts/contour/fix_2026-12-16/sounds_clock/make_cuckoo_strikes.py.

По CC BY-SA 3.0 автора HNH и лицензию надо указать в титрах игры; изменённый звук распространяется под той же лицензией.

`ShopClock_Tick.wav` и `ShopClock_Tock.wav` — тиканье секундной стрелки, по очереди раз в секунду: громкий «тик» и на 11 дБ тише «так», как в записи. По 0,26 с, моно, 44,1 кГц, одна громкость на оба файла.

Источник: «Alarm clock ticking.ogg», Wikimedia Commons (https://commons.wikimedia.org/wiki/File:Alarm_clock_ticking.ogg), pdsounds.org, автор ezwa, общественное достояние. Указывать автора не обязательно.

Что изменено: убран фоновый шум (вычитание спектра, мягко), вырезано по одному тику каждого вида. Скрипты — denoise_ticks.py и cut_tick.py там же.
