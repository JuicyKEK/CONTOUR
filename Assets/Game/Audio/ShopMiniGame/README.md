# ShopSuspense_Hum.wav

Гул на 5 секунд нагнетания мини-игры магазина (выбор владельца 16.12: «A2+8»).

Источник: его файл Assets/Game/Audio/AudioHorroEffects/Ghosthack-CE_Braam Drone_Magnitude_D.wav, первые 5 с.
Обработка (gm/concepts/contour/fix_2026-12-16/sounds_hum):
- cut5.py: 0–5 с, 48 кГц стерео 16 бит, затухание 0,3 с в конце;
- swell.py: нарастание к концу, +12 дБ линейно (вариант A2);
- louder.py: +8 дБ с ограничителем пиков, пик −1 дБ.
Лицензия — как у исходного файла владельца.
