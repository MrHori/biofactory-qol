# Технические детали

Игра — Unity 6000.1.10f1 на Mono, данные и логика лежат в сборках
`Biofactory_Data/Managed/*.dll`. Официального mod API нет, поэтому мод работает так:

## 1. Загрузчик в Biofactory.Data.dll

`Patcher` (Mono.Cecil) добавляет в начало `DataRegistryManager.Awake` такой код:

```csharp
try
{
    Assembly.LoadFrom(AppDomain.CurrentDomain.BaseDirectory +
        "\\Biofactory_Data\\Managed\\TerraformToolTiers.dll")
        .GetType("TerraformToolTiers.Bootstrap")
        .GetMethod("Init")
        .Invoke(null, null);
}
catch (Exception ex) { Debug.Log("[TerraformTiers] loader failed: " + ex); }
```

Важная деталь: ссылки в IL строятся через `mod.TypeSystem.CoreLibrary`, то есть
`netstandard`, а не через рантайм патчера. Иначе в DLL попадают ссылки на
`System.Private.CoreLib` версии .NET-патчера, и Unity не может загрузить файл.

`Bootstrap.Init()` создаёт `DontDestroyOnLoad`-объект с компонентом `Host`,
который и делает всю работу в `Update`.

## 2. Инъекция предметов и рецептов

`Host` ждёт `Services.TryGet<DataRegistryManager>(out var mgr)`, затем:

- клонирует самый большой Terraforming-инструмент (`Item.brushSize` — 3);
- ставит свои `IdAsset.id` (детерминированный хеш от GUID, через `IdAsset.FromGuid`),
  `brushSize` 6/12/25, имена и описания (RU/EN) в существующих таблицах локализации;
- клонирует рецепт, пересчитывая вход по площади: `round(base * size² / 9)`;
- добавляет рецепт в `dataRegistry.recipes` сразу после базового.

Затем пересобирает ECS-реестр: `DataRegistryBlob` через `BlobBuilder`, иначе крафт и
инвентарь не увидят новые ID (это Burst-код, он читает блоб напрямую).

## 3. Камера

`CameraController` держит кламп позиции в `ClampCameraPosition()` и выходит из него,
если `_terrain == null`. Мод обнуляет это приватное поле через рефлексию (поле больше
нигде не используется), и камера перестаёт упираться в границы карты.

Зум: `minZoom/maxZoom` = 0.5/500. Так как скорость панорамирования считается как
`orthographicSize / minZoom * moveSpeed`, вместе с `minZoom` уменьшается `moveSpeed`
(10 → 1), чтобы скорость WASD осталась ванильной.

## 4. Инвентарь

Кнопки добавляются в `Root` окна `InventoryUIController` как абсолютный слой,
позиция пересчитывается от `slot-container.worldBound` (поэтому вёрстка не едет).

- «Сортировать»: суммирует одинаковые `itemID`, режет на стопки по
  `Inventory.GLOBAL_MAX_STACK_SIZE`, пишет через `Inventory.ApplySlots`.
- «Очистить»: `ApplySlots(new ItemSlot[len])`.

## 5. Подсказки HUD

- `GameObject.Find("ControlsHints")` → `SetActive(false)`;
- в каждом `UIDocument` скрываются `controls-side`, `controls-bar-panel`,
  `selection-tools` и все элементы с классом `input-glyph`.

## 6. Курсор

`SoftwareCursorConfig` — ScriptableObject, который `SoftwareCursorSpike` читает через
`Resources.Load("SoftwareCursorConfig")` и рисует `GUI.DrawTexture` в натуральную
величину (с учётом DPI). Мод подменяет поле `defaultCursor` на текстуру из
`%LOCALAPPDATA%Low\Bioreactor Studios\Biofactory\cursor.png`.

## 7. Лимит выделения

`CopyToolSystem.UpdateSelecting`: `int num = 31` ограничивает полуразмер рамки.
`PatchTools` меняет `ldc.i4.s 31` на `ldc.i4 255` (через Cecil, т.к. меняется длина
инструкции). Альтернатива без сборки — `tools/patch_selection_limit.ps1`, который
меняет один байт (значение 127, максимум 255×255).

## Диагностика

Мод пишет лог в
`%USERPROFILE%\AppData\LocalLow\Bioreactor Studios\Biofactory\TerraformTiers.log`:
`bootstrap ok`, `added item …`, `blob rebuilt …`, `camera: zoom …`, `cursor: custom applied …`.
Если мод не загрузился — в `Player.log` будет строка `[TerraformTiers] loader failed: …`.
