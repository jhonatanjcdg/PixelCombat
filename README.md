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

## Hoja de Ruta por Fases

- [x] **Fase 0:** Inicialización, estructura de carpetas, URP 2D Pixel Perfect (`480×270`), ajustes Android (`IL2CPP`/`ARM64`/`Landscape`), `GameManager`, `EventBus`, `ObjectPool` y `SaveSystem` atómico con `.bak`.
- [ ] **Fase 1:** Vertical Slice jugable (movimiento, combate, recolección, Slime, Árbol/Roca, HUD con `SafeAreaFitter`).
- [ ] **Fase 2:** Pueblo Central (`02_TownHub`), Inventario, Crafteo por Combinación y Fundición.
- [ ] **Fase 3:** Modos de juego completos (Exploración, Arena y Supervivencia Día/Noche).
- [ ] **Fase 4:** Mascotas, Misiones tutoriales, Estados Alterados, Cofres, Cartas y 6 biomas.
- [ ] **Fase 5:** Arte final + Sprite Atlases, Audio, Cloud Save (GPGS), compilación APK/AAB 60 FPS y Co-op online (NGO + UGS).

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
