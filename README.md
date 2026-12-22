# Pixel Frontier: Survival Chronicles (`PixelCombat`)

Action-Survival RPG 2D en Pixel Art desarrollado con **Unity 6.6 (URP 2D)** para **Android** (y pruebas en PC), inspirado en *Pixel Survival Game 2* con IP, sistemas y balance originales.

- **Especificación completa:** [docs/GDD.md](docs/GDD.md)
- **Motor:** Unity `6000.6.x` (URP 2D + New Input System)
- **Plataforma objetivo:** Android 10+ (API 29+), `IL2CPP`, `ARM64`, `Vulkan` / `OpenGL ES 3.0`, orientación `Landscape`
- **Resolución Pixel Perfect:** `480 × 270` (`16 PPU`, `PixelSnapping`, `Windowbox`)

---

## Estructura del Proyecto

```text
Assets/
└── _Project/
    ├── Art/ (Sprites, Animations, Materials)
    ├── Audio/ (Music, SFX)
    ├── Data/ (ScriptableObjects: Items, Recipes, Enemies, Pets, Quests, Worlds)
    ├── Prefabs/ (Player, Enemies, Pets, Traps, Pickups, Projectiles, UI)
    ├── Scenes/ (00_Boot, 01_MainMenu, 02_TownHub, 03_Exploration, 04_Arena, 05_Survival)
    ├── Scripts/
    │   ├── Core/ (GameManager, EventBus, ObjectPool, SaveSystem, PlayerSaveData)
    │   ├── Player/
    │   ├── Inventory/
    │   ├── Crafting/
    │   ├── Combat/
    │   ├── World/
    │   ├── Pets/
    │   ├── Quests/
    │   └── UI/
    └── Tests/EditMode/
```

---

## Hoja de Ruta y Estado Actual

- [x] **Fase 0:** Inicialización, estructura de carpetas, URP 2D Pixel Perfect, ajustes Android (`IL2CPP`/`ARM64`/`Landscape`), `GameManager`, `EventBus`, `ObjectPool` y `SaveSystem` atómico con `.bak`.
- [x] **Base Jugable (v0.10.0):** Pueblo Central (`02_TownHub`), 6 biomas en Exploración, Arena, Supervivencia Día/Noche, 58+ recetas, 5 misiones tutoriales, Mascotas, Cloud Save y Co-op online (NGO + UGS).
- [x] **Fase 1 (Estabilidad e Integridad del Progreso):** Transacciones atómicas de inventario, unificación de libros/recetas y scroll dinámico en Mesa de Creación, plantas de Hierba recolectables (`Node_HerbBush`), identidad centralizada en `EnemyDataSO`, regeneración sin apilamiento en Supervivencia, pausa contextual en solitario, aislamiento de Modo Creativo y Cloud Save multi-héroe seguro. Ver [CHANGELOG.md](CHANGELOG.md).
- [x] **Fase 2 (Exploración, Biomas y Generación Procedural):** Distribución ponderada de enemigos sin exclusión temprana, terreno procedural por bioma (colinas, cuevas, puentes, ruinas, habitaciones secretas, zonas de descanso), 8 eventos aleatorios, barra de jefe activada al encuentro, dormancia de enemigos por proximidad y validación de 600 semillas (100×6 biomas). Ver [CHANGELOG.md](CHANGELOG.md).
- [x] **Fase 3 (Combate, Movimiento y Progresión de Personajes):** Progresión hasta nivel 60 por clase (`Vanguard` y `Mystic`) con 6 habilidades por clase y 2 ranuras activas, barra discreta de XP, combos de 3 golpes, ataque cargado, esquiva, bloqueo/parry, 6 elementos con reacciones, IA táctica con alerta grupal, telegrafía visual en jefes, controles táctiles configurables (escala/opacidad/zurdo) y validación autoritativa Co-op (`110/110` pruebas EditMode). Ver [CHANGELOG.md](CHANGELOG.md).
- [x] **Fase 4 (Sistema Avanzado de Objetos, Fabricación y Economía):** Inventario avanzado (ordenar, filtrar, buscar, favoritos, bloqueo, división de stacks, transferencia al baúl y recuperación de herramientas básicas), 6 rarezas completas, herrería segura `+1..+10`, 8 encantamientos integrados con cartas, fabricación múltiple/máxima, economía anti-arbitraje con ofertas rotativas y validador de dependencias de recetas (`116/116` pruebas EditMode). Ver [CHANGELOG.md](CHANGELOG.md).

---

## Flujo de Ramas (Git Flow Ligero)

- `main`: Hitos estables y releases etiquetados (`v0.1.0-phase0`, etc.).
- `develop`: Rama de integración continua entre fases.
- `feat/phase-<N>-<descripcion>`: Desarrollo de cada fase o funcionalidad.
- `fix/<descripcion>`: Correcciones puntuales.

Consulta [CONTRIBUTING.md](CONTRIBUTING.md) para convenciones de commits, reglas de `.meta` y uso de Git LFS.

---

## Pruebas y Verificación

1. Abre `Window > General > Test Runner > EditMode` y ejecuta **Run All** (`CoreArchitectureTests`).
2. Para probar el guardado atómico y recuperación `.bak` manualmente:
   - Abre `Assets/_Project/Scenes/00_Boot.unity` y entra en **Play Mode**.
   - Selecciona `GameManager`, abre el menú `⋮` del componente y usa `Test Save: Increment Gold & Save`, `Test Save: Log Save Paths` y `Test Save: Reload From Disk`.
