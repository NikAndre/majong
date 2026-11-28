Только Stealth: все генерации Midjourney (Pro) этого пака выполнять в режиме Stealth. Проверь в `/settings`, что Stealth включён, до первой генерации (арт не должен попасть в публичную галерею до релиза 22.12).

# Новый год — промпты

Палитра: `#C8102E` красный, `#1F6B3A` хвоя, `#F2C14E` золото, `#F4F8FB` снег, `#12233F` ночь. Бриф: `style.md`. Риски по силуэтам и оттенкам: `report.md`, раздел «До генерации: риски».

Базовый промпт (из роадмапа, слова не менять):

```
game tile icon of [OBJECT], single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, [PACK STYLE], vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset
```

Параметры MJ: `--ar 1:1 --style raw --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame`. К роадмапу добавлено в `--no`: `numbers, tiny details, multiple objects, frame` (иконки читаются на мелкой плитке, одна на кадр). Версию MJ (v7 и т.д.) не менять в течение пака: запиши, какая стоит, в `Source~/raw/style/version.txt`.

## Три варианта `[PACK STYLE]`

| Вариант | Текст | Зачем |
|---|---|---|
| A | `cozy winter holiday style, red green and gold accents, light snow dusting` | Роадмап дословно, эталон для сравнения |
| B | `cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms` | Добавлено про крупные формы: на плитке 256 px (и мельче) не нужны мелкие детали |
| C | `cozy winter holiday style, red green and gold accents, tiny snow cap only, chunky rounded shapes, big simple forms` | Как B, но вместо россыпи снега только маленькая «шапка»: меньше шума в силуэте |

В этапе 2 по умолчанию подставлен вариант B (мой прогноз). Если в этапе 1 победил A или C, замени в таблице этапа 2 одним поиском-заменой в редакторе строку B на выбранную (строка B стоит в промптах одним и тем же куском).

---

# Этап 1. Поиск стиля

Цель: выбрать одну формулировку `[PACK STYLE]`, одну эталонную картинку (`--sref`) и один `--seed` для всех 24 иконок. Серийно ничего не генерируем, пока этап 1 не закрыт.

Пробные иконки выбраны с разными силуэтами: ёлка (треугольник), подарок (куб), снеговик (два круга), мандарин (круг с листом), колокольчик (раструб), олень (голова с рогами, сложный случай).

## 1a. Три варианта стиля на трёх иконках

Без `--sref`. `--seed 1001` одинаковый везде, чтобы сравнивать только формулировку. 9 заданий, каждое даёт сетку из 4 картинок.

**A / ёлка**
```
game tile icon of a chunky three-tier green Christmas tree with a gold star on top and a few red baubles, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --seed 1001 --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame
```

**A / подарок**
```
game tile icon of a green gift box with a wide gold ribbon and a big gold bow, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --seed 1001 --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame
```

**A / снеговик**
```
game tile icon of a cute snowman with a carrot nose, a dark blue top hat and a small red scarf, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --seed 1001 --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame
```

**B / ёлка**
```
game tile icon of a chunky three-tier green Christmas tree with a gold star on top and a few red baubles, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --seed 1001 --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame
```

**B / подарок**
```
game tile icon of a green gift box with a wide gold ribbon and a big gold bow, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --seed 1001 --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame
```

**B / снеговик**
```
game tile icon of a cute snowman with a carrot nose, a dark blue top hat and a small red scarf, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --seed 1001 --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame
```

**C / ёлка**
```
game tile icon of a chunky three-tier green Christmas tree with a gold star on top and a few red baubles, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, tiny snow cap only, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --seed 1001 --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame
```

**C / подарок**
```
game tile icon of a green gift box with a wide gold ribbon and a big gold bow, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, tiny snow cap only, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --seed 1001 --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame
```

**C / снеговик**
```
game tile icon of a cute snowman with a carrot nose, a dark blue top hat and a small red scarf, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, tiny snow cap only, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --seed 1001 --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame
```

Сохрани сетки (скриншоты или скачанные 2×2) в `Source~/raw/style/` под именами `1a_<вариант>_<объект>.png`, например `1a_B_tree.png`.

## 1b. Остальные три пробные иконки на лучшем варианте

Когда выбран вариант стиля (см. «Как выбрать»), сгенерируй ещё три иконки на нём. Ниже вариант B; для A или C замени строку стиля (она одинакова в вариантах, см. таблицу выше). `--seed 1001`, без `--sref`.

**мандарин**
```
game tile icon of a bright orange tangerine with two green leaves and a short stem, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --seed 1001 --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame
```

**колокольчик**
```
game tile icon of a golden Christmas bell with a red ribbon bow and two holly leaves, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --seed 1001 --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame
```

**олень**
```
game tile icon of a cute brown reindeer head with big antlers and a round red nose, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --seed 1001 --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame
```

Файлы: `Source~/raw/style/1b_<объект>.png`.

## Как выбрать лучший результат

Смотри на каждую картинку уменьшенной до ~64 px (или отойди от экрана) и отвечай:

1. Обводка тёмная, толстая, ровная; одна на весь объект.
2. Один блик, сверху-слева; нет второго источника света.
3. Объект один, на белом фоне, без текста, без снега-мусора вокруг.
4. Заполнение кадра 70–75%: не впритык к краю, не крошечный.
5. Силуэт читается в чёрной заливке (прищурься или сделай ч/б в любом просмотрщике).
6. Цвета соответствуют палитре, красный и зелёный насыщенные, но не кислотные.
7. Три иконки из этапа 1a выглядят «из одной игры»: общая толщина обводки, глянец, степень скругления.

Выбери вариант `[PACK STYLE]`, который чаще выигрывает по пунктам 3, 5 и 7. Из лучшей сетки выбери одну картинку-эталон (рекомендую ёлку или подарок: простые формы).

## Как получить `--sref` и `--seed`

1. **Эталон `--sref`.** Нажми U на лучшей картинке (или открой её в веб-версии), скопируй ссылку на изображение (правый клик, Copy image address; в Stealth ссылки на твои задания открываются с твоей учётной записи, этого достаточно). Подставляй `--sref <ссылка>`. Если хочешь короткий код: выполни тот же промпт с `--sref random`, в параметрах задания MJ покажет числовой код стиля; его тоже можно использовать как `--sref <число>`. Предпочитаю ссылку на картинку: она точнее передаёт стиль уже подобранной иконки.
2. **Сид `--seed`.** Discord: поставь реакцию-конверт на задании, бот пришлёт `Job ID` и `seed`. Веб-версия: открой задание, в параметрах скопируй seed. Если сид не нужен для повторяемости, оставь `1001` (он был в промптах этапа 1).
3. Проверка: сгенерируй с найденными `--sref` и `--seed` снова ёлку и колокольчик. Если выглядят как «из одной игры» с эталоном, стиль зафиксирован. Если нет, попробуй `--sw 200` (вес стиля) и запиши итоговые параметры.
4. Запиши результат в `Source~/raw/style/chosen.txt` в формате:
   ```
   style_variant: A|B|C
   sref: <ссылка или число>
   seed: <число>
   sw: <значение или 100 по умолчанию>
   mj_version: <версия>
   ```
   и положи эталонную картинку как `Source~/raw/style/reference.png`.
5. Пришли мне (или напиши в чат) содержимое `chosen.txt`, я проверю картинки через Read и подтвержу этап 2.

---

# Этап 2. Серия 24 иконок

Подставь в каждый промпт: `<ЭТАЛОН>` на ссылку/код `--sref`, `<SEED>` на сид из этапа 1 (`chosen.txt`). Если вес стиля менялся, добавь `--sw <число>` в конец.
По каждому промпту сделай 3–4 варианта (U/V, кнопка перегенерации), файлы клади в `Source~/raw/<id>_<n>.png` (`<n>` от 1).
Строка стиля в таблице: вариант B. Замена: `cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms` (поиск-замена в редакторе на выбранную строку A или C).

Позиции с пометкой «РИСК» разобраны в `report.md`. Для них даны основной вариант (id как в роадмапе, либо рекомендованная замена) и запасной (id с суффиксом, генерируется только если основной не пройдёт тест читаемости, либо если владелец выбрал запас сразу). Список роадмапа не менялся: решение за владельцем.

Оттенок (hue) в колонке справа — назначенный доминирующий цвет, его держим в генерации (для `pack.json`).

| № | id | hue | объект | промпт целиком |
|---|---|---|---|---|
| 1 | christmas_tree | green | ёлка | `game tile icon of a chunky three-tier green Christmas tree with a gold star on top and a few red baubles, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 2 | red_ball | red | красный шар | `game tile icon of a shiny round red Christmas ball ornament with a gold cap and a small loop, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 3 | wreath | green | РИСК: венок (замена синего шара, силуэт «кольцо с дырой») | `game tile icon of a round green Christmas wreath with a clear hole in the middle, a red bow at the bottom and a few red berries, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 3з | blue_drop | blue | запасной к №3: синяя игрушка-капля (если владелец хочет оставить синий цвет; силуэт вытянутая капля, не круг) | `game tile icon of a tall elongated teardrop-shaped blue Christmas ornament with a gold cap and a white swirl stripe, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 4 | star | gold | звезда | `game tile icon of a chunky golden five-pointed star with softly rounded tips, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 5 | gift | green | подарок (зелёный с золотой лентой, чтобы разгрузить красный) | `game tile icon of a green gift box with a wide gold ribbon and a big gold bow, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 6 | snowman | white | снеговик | `game tile icon of a cute snowman with a carrot nose, a dark blue top hat and a small red scarf, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 7 | mitten | blue | РИСК: варежка (голубая, с белой манжетой) | `game tile icon of a single chunky blue knitted mitten with a white fur cuff and a clearly separated thumb, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 7з | scarf | blue | запасной к №7: шарф (длинный силуэт с кисточками, не путается с носком) | `game tile icon of a chunky blue knitted scarf loosely tied in a loop with two short hanging ends and white stripes, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 8 | stocking | red | РИСК: носок для подарков (красный, кант белый, носок загнут вправо) | `game tile icon of a red Christmas stocking with a wide white fur cuff, a gold heel patch and the toe curved to the right, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 9 | candy_cane | red | леденец-трость | `game tile icon of a thick red and white striped candy cane with a hooked top and a small green ribbon bow, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 10 | gingerbread | brown | имбирный пряник | `game tile icon of a smiling gingerbread man cookie with white icing outline and two red buttons, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 11 | tangerine | orange | мандарин | `game tile icon of a bright orange tangerine with two green leaves and a short stem, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 12 | bell | gold | колокольчик | `game tile icon of a golden Christmas bell with a red ribbon bow and two holly leaves, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 13 | candle | white | РИСК: свеча (низкая и толстая, в круглой подставке с остролистом) | `game tile icon of a short fat cream-colored candle with a small bright flame, standing in a wide green holly-leaf holder with two red berries, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 13з | lantern | gold | запасной к №13: фонарь со свечой (силуэт «арка с ручкой») | `game tile icon of a golden Christmas lantern with a curved handle on top and a glowing warm candle inside, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 14 | snowflake | white | РИСК: снежинка (шесть толстых лучей, ледяной голубой с белым) | `game tile icon of a chunky six-armed icy white and light blue snowflake with thick rounded arms and a hexagon center, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 14з | gingerbread_house | brown | запасной к №14: пряничный домик (силуэт «домик с крышей») | `game tile icon of a small gingerbread house with a white icing snow roof, a red door and a gold window, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 15 | santa_hat | red | РИСК: шапка Деда Мороза (кончик свисает вбок, силуэт не «конус») | `game tile icon of a red Santa Claus hat with a wide white fur brim and a white pompom, the pointed tip drooping to the side, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 16 | sled | brown | санки | `game tile icon of a small brown wooden sled with golden curled runners and a red rope, side view, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 17 | reindeer | brown | олень | `game tile icon of a cute brown reindeer head with big antlers and a round red nose, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 18 | sparkler | gold | РИСК: бенгальский огонь (по диагонали, крупный взрыв искр; путается со свечой и хлопушкой) | `game tile icon of a hand-held sparkler stick tilted diagonally with a big bright golden starburst of sparks at the top, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 18з | nutcracker | red | запасной к №18: щелкунчик (высокая фигурка, руки вдоль тела, без оружия) | `game tile icon of a cute toy nutcracker figure in a red coat with gold buttons and a tall black hat, arms down at its sides, no weapon, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 19 | cracker | green | хлопушка | `game tile icon of a Christmas party popper cone with green and gold stripes and colorful confetti and streamers bursting out of the wide end, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 20 | clock | blue | часы на полночь (будильник с двумя звонками и ножками; без цифр) | `game tile icon of a dark blue alarm clock with two small bells on top, two little legs, a gold rim and both hands pointing straight up at twelve, no numbers, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 21 | light_bulb | gold | РИСК: лампочка гирлянды (наклон 30°, крупная колба; путается с колокольчиком и шаром) | `game tile icon of a big warm yellow Christmas string-light bulb tilted at 30 degrees with a small gray metal socket and a short bit of green wire, glowing, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 21з | holly_sprig | green | запасной к №21: веточка остролиста (три листа и три ягоды) | `game tile icon of a holly sprig with three glossy green pointed leaves and three round red berries, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 22 | icicle | blue | РИСК: сосулька (три сосульки на снежном карнизе; насыщенный голубой, чтобы читалась на слоновой кости) | `game tile icon of a cluster of three saturated cyan-blue icicles of different lengths hanging from a short white snowy ledge, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 22з | penguin | blue | запасной к №22: пингвин в красном шарфе (круглая фигурка с крыльями) | `game tile icon of a cute round penguin with a small red scarf and tiny flippers, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 23 | skates | blue | РИСК: коньки (одна фигурка, длинное лезвие; путается с носком) | `game tile icon of a single ice skate with a light blue boot, white fur trim, white laces and a long shiny silver blade, side view, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 23з | earmuffs | blue | запасной к №23: меховые наушники (дуга с двумя шарами) | `game tile icon of fluffy blue winter earmuffs with a curved band and two round furry cups, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |
| 24 | cocoa_mug | brown | кружка какао | `game tile icon of a chunky brown mug of hot cocoa with a big handle, whipped cream and two white marshmallows on top, single object, centered, soft 3D cartoon style, bold dark outline, glossy highlight top-left, cozy winter holiday style, red green and gold accents, light snow dusting, chunky rounded shapes, big simple forms, vibrant saturated colors, simple readable silhouette, plain white background, no text, no shadow on background, mobile puzzle game asset --ar 1:1 --style raw --sref <ЭТАЛОН> --seed <SEED> --no text, letters, numbers, logo, background shadow, tiny details, multiple objects, frame` |

Основной набор: строки без суффикса «з» (24 штуки). Запасные (7з, 13з, 14з, 18з, 21з, 22з, 23з, 3з) генерировать по решению владельца или после теста читаемости.

---

# Фон 1080×2400

Параметры: `--ar 9:20` (ровно пропорция 1080×2400). `--style raw`, `--sref` не использовать с полным весом: фон в другом жанре, чем иконки. Если фон «выпадает» из стиля иконок, добавь `--sref <ЭТАЛОН> --sw 50`. Падающий снег не рисуем (частицы в движке).

Общая часть `--no`: `text, letters, numbers, logo, signs, people, characters, snowflakes, snowfall, bright center`.

**Вариант 1**
```
vertical mobile game background, quiet snowy night street, deep navy blue #12233F sky, snow-covered small houses with warm glowing windows along the left and right edges and at the bottom, strings of warm golden and red Christmas lights along both side edges, the center of the image dark, empty and softly blurred with a gentle vignette, cozy winter holiday style, soft 3D cartoon style, smooth gradients, no characters --ar 9:20 --style raw --no text, letters, numbers, logo, signs, people, characters, snowflakes, snowfall, bright center
```

**Вариант 2** (больше гирлянд, спокойнее центр)
```
vertical mobile game background, snowy village street at night, tall dark blue empty blurred center, thick garlands of Christmas lights draped along the left edge, right edge and top corners, snowdrifts and cozy house fronts with lit windows at the bottom, street lamps at the edges, deep navy and gold palette, cozy winter holiday style, soft 3D cartoon style, depth of field, dark vignette --ar 9:20 --style raw --no text, letters, numbers, logo, signs, people, characters, snowflakes, snowfall, bright center
```

**Вариант 3** (чуть живее, с ёлкой на краю)
```
vertical mobile game background, snowy night town street, a decorated Christmas tree with warm lights at the lower left edge, string lights along both sides, snowy rooftops and glowing windows at the edges, very dark blue blurred empty center, soft out-of-focus bokeh lights at the edges only, cozy winter holiday style, soft 3D cartoon style, smooth and clean --ar 9:20 --style raw --no text, letters, numbers, logo, signs, people, characters, snowflakes, snowfall, bright center
```

Файлы: `Source~/raw/bg_<вариант>_<n>.png`. Что проверю я: центр тёмный и размытый, контраст с плиткой слоновой кости ≥ 4:1 (измеряю после выбора), детали только по краям и внизу, без текста. Размер: сделай Upscale (Subtle, потом Creative не нужен) и пришли файл; приведу к 1080×2400 (кадрирование и тёмная виньетка по центру на моей стороне).

---

# Иллюстрация под плитками

Рабочая версия (вопрос 9 не решён): одна на пак, 1024×1280, пропорция 4:5. Формат и размер могут измениться после решения про «на всё поле или по силуэту раскладки».

Параметры: `--ar 4:5 --style raw`. Опционально `--sref <ЭТАЛОН> --sw 100`, чтобы палитра и глянец совпали с иконками. Сцена яркая и контрастная: проступает по мере очистки поля, поэтому интересна в любом обрезанном фрагменте и не требует единственного центра.

`--no`: `text, letters, numbers, logo, people, characters, frame, border`.

**Вариант 1**
```
cozy Christmas living room scene, a big decorated Christmas tree with gold star and red baubles, a warm fireplace with stockings, wrapped gifts on the floor, a window showing a snowy night, soft 3D cartoon style, rich saturated colors, red green and gold palette, warm light, detailed but clean shapes, full frame composition --ar 4:5 --style raw --no text, letters, numbers, logo, people, characters, frame, border
```

**Вариант 2** (праздничный стол)
```
festive New Year table scene, tangerines, gingerbread cookies, cocoa mugs, candles and golden bells on a wooden table, garland with lights behind, snowy window at the back, soft 3D cartoon style, rich saturated colors, red green and gold palette, warm cozy light, full frame composition --ar 4:5 --style raw --no text, letters, numbers, logo, people, characters, frame, border
```

**Вариант 3** (зимний двор)
```
magical snowy winter village square at night, a huge glowing Christmas tree in the center, houses with warm windows, string lights, snowmen and sleds, deep navy sky with golden stars, soft 3D cartoon style, rich saturated colors, red green and gold palette, full frame composition --ar 4:5 --style raw --no text, letters, numbers, logo, people, characters, frame, border
```

Файлы: `Source~/raw/illustration_<вариант>_<n>.png`. Сделай Upscale; нужно не меньше 1024×1280.
