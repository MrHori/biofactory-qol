# Hard Rock Terraform (твёрдый камень)

Материал из репозитория `Biofactory — Hard Rock Terraform`: позволяет копать
**Hard Rock** обычным инструментом терраформирования и подсвечивает его фиолетовым
в кисти.

## Что было в оригинальном моде

Правки в `Biofactory.World.dll` (`Biofactory.Environment`):

1. `Terrain.IsTerrainInBrush` — убрана проверка `!terrainBlockAtPosition.IsIndestructible`,
   чтобы кисть считала твёрдый камень валидной целью.
2. `Terrain.SetTerrainID` — та же проверка убрана при очистке клетки (`value == 0`).
3. `TerrainBrushPreview.Refresh` — добавлено состояние `2` для неразрушимых блоков
   с цветом `new Color(0.65f, 0.25f, 0.95f, 0.45f)`.

## Проверка на 0.0.53

В текущей сборке игры:

- пункты 1–2 **не требуются**: в декомпилированном `Terrain.IsTerrainInBrush` и
  `Terrain.SetTerrainID` проверки `IsIndestructible` нет вообще — клетка удаляется
  через `MarchingSquaresGrid.SetTerrainID`, где тоже нет проверки;
- пункт 3 **уже есть в ваниле**: `TerrainBrushPreview.Refresh` содержит
  `num = terrainBlockAtPosition.IsIndestructible ? 2 : 1` и рисует состояние 2
  ровно тем же фиолетовым `(0.65, 0.25, 0.95, 0.45)`.

Отдельно: `Downloads\Biofactory.World.dll` из того релиза **побайтово совпадает** с
ванильным файлом игры (SHA-256 `C4EAB957…EC318D`, 210 432 байта, различий 0 байт),
то есть этот релиз ничего не меняет.

Единственное, что отличается в коде игры, — флаг `TerrainBlock.canBeMined`
(свойство `CanBeMined`) используется в `GroundClickDirtSystem` и
`ModuleInteractionSystem`, но не в левом клике инструмента.

## Вывод

Для Biofactory Playtest 0.0.53 мод Hard Rock Terraform не нужен: копание твёрдого
камня уже разрешено, а фиолетовая подсветка уже в игре. Если в игре камень всё-таки
не копается — значит, ограничение сидит в другом месте (например, в проверке
`CanBeMined` перед стартом инструмента), и тогда патч нужно делать по месту.
