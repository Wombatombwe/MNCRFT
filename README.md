# Глубина

Игра о спуске в шахту: копай вниз, береги свет, ставь опоры и достань Сердце на дне.

## Правила
- **Слои:** корни → камень → кристаллы → жар. Сланец требует железной кирки, базальт и Сердце — кристальной.
- **Свет:** масло в лампе кончается, уголь его пополняет. В темноте герой теряет здоровье.
- **Обвалы:** потолок держится только рядом с опорой или стеной. Перед падением он трещит.
- **Сохранение:** само каждые 30 секунд, на паузе и при выходе. Победа или гибель его удаляют.

## Что где лежит
| Папка | Содержимое |
|---|---|
| `unity-packages/com.glubina.core` | Правила игры на чистом C#, без зависимости от Unity, и тесты |
| `tools/CoreTests` | Запуск тех же тестов без Unity |
| `tools/assets` | Генераторы текстур, звуков и моделей |
| `Glubina` | Проект Unity 6.3 LTS (6000.3.31f1), ассеты в `Assets/Game/Resources` |

## Команды
```bash
dotnet test tools/CoreTests
```
Тесты в самом Unity на Linux. `Game` собирает игру, проходит её и сохраняет снимки:
```bash
tools/unity_tests.sh Rules /tmp/out
```
```bash
tools/unity_tests.sh Game /tmp/out
```
Сборка для Windows: меню `Glubina → Build for Windows`, результат в `Glubina/Builds/Windows`.

Генераторам нужны `numpy`, `pillow`, `scipy` и `bpy`:
```bash
python tools/assets/textures.py Glubina/Assets/Game/Resources/Textures
python tools/assets/sounds.py Glubina/Assets/Game/Resources/Sounds
python tools/assets/models.py Glubina/Assets/Game/Resources/Models
```
