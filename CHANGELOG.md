# Registro de Cambios (CHANGELOG) — Pixel Frontier: Survival Chronicles

## [Fase 4 — Sistema Avanzado de Objetos, Fabricación y Economía] - 2026-12-19

### Inventario Avanzado, Rarezas y Herramientas
- **`InventoryManager.cs` y `InventoryUI.cs`**:
  - Ordenación automática (`SortBackpack` con fusión de stacks), filtros por categoría, búsqueda y favoritos (`GetFilteredBackpackIndices`, `ToggleItemFavorite`), bloqueo de objetos (`ToggleItemLocked`), indicadores de objeto nuevo (`IsItemMarkedNew` / `ClearNewItemFlag`), división de stacks (`TrySplitStack`), transferencia rápida al baúl (`TryQuickTransferToStorage`), transferencia masiva de materiales (`TransferAllMaterialsToStorage`), confirmación en dos pasos antes de destruir/vender objetos valiosos (`RequiresDestructionConfirmation`) y recuperación gratuita de herramientas básicas (`TryRecoverBasicStarterTools`).
- **`ItemDataSO.cs`, `UIStylePalette.cs` y `PlayerCombat.cs`**:
  - Sistema coherente de 6 rarezas (`Common`, `Uncommon`, `Rare`, `Epic`, `Legendary`, `Mythic`) con colores, nombres en español, multiplicadores de estadística e intensidad de brillo.
  - Indicaciones de procedencia por material (`ResolveMaterialSourceHint`) y nombres claros de progresión de herramientas desde Madera (1) hasta Obsidiana (6).

### Herrería (+1..+10), Encantamientos y Guardado Compatible
- **`BlacksmithSystem.cs`, `EquipmentManager.cs` y `PlayerStats.cs`**:
  - Mejora progresiva de equipamiento de `+1` a `+10` con costes escalados en oro/lingotes y garantía de que una mejora fallida **nunca destruye ni degrada** el equipo.
  - 8 tipos de encantamientos (`LifeSteal`, `CritChance`, `CritDamage`, `AttackSpeed`, `ManaRegen`, `ElementalResist`, `BossDamage`, `GatheringBonus`) integrados junto a las cartas engarzadas.
- **`PlayerSaveData.cs`**: Extensión retrocompatible para guardar favoritos, bloqueos, recetas favoritas, niveles de herrería y encantamientos por ranura de personaje.

### Fabricación, Economía y Validación de Dependencias
- **`CombinationSystem.cs` y `RecipeDependencyValidator.cs`**:
  - Fabricación múltiple / máxima (`GetMaxCraftableQuantity`, `TryDirectCraftBatch`), lista de ingredientes faltantes con origen (`GetMissingIngredients`), recetas favoritas y analizador automático de dependencias (`RecipeDependencyValidator.Analyze`) para detectar ciclos e inaccesibilidad.
- **`EconomySystem.cs` y `ShopUI.cs`**:
  - Precios por rareza/utilidad, validación estricta anti-arbitraje (`ValidateCatalogNoArbitrage`), compra y venta por cantidad (`TryBuyQuantity`, `TrySellFromSlot`), ofertas rotativas (`GetRotatingOffers`) y recuperación de herramientas básicas desde la tienda.

### Validación
- Nueva suite **`Phase4ItemsEconomyTests.cs`** (6 pruebas integrales sobre inventario, rarezas, fabricación múltiple, herrería/encantamientos, economía anti-arbitraje en todos los `MerchantCatalogSO` del proyecto y validación del grafo de `RecipeDatabaseSO`). **116/116 pruebas EditMode aprobadas** y PlayMode en `02_TownHub.unity` sin errores de consola.

## [Fase 3 — Renovación del Combate, Movimiento y Progresión de Personajes] - 2026-12-19

### Progresión de Personaje, Clases y Habilidades
- **`PlayerProgression.cs` y `PlayerSaveData.cs`**:
  - Curva de experiencia configurable hasta nivel 60 (`DefaultMaxLevel = 60`), XP por enemigos, jefes y misiones completadas, recompensas de oro y puntos de habilidad por nivel.
  - Crecimiento diferenciado por clase (`Vanguard` enfocado en HP/DEF/ATK cercano; `Mystic` enfocado en MP/ATK mágico), guardado individual por ranura de personaje y arma inicial acorde (`wood_sword` o `apprentice_staff`) junto a pico y hacha.
- **`ClassSkillSystem.cs` y `PlayerSkillExecutor.cs`**:
  - Árbol de 6 habilidades activas para **Vanguardia** (`vg_heavy_strike`, `vg_charge`, `vg_shield_wall`, `vg_perfect_counter`, `vg_whirlwind`, `vg_warcry`) y 6 para **Mística** (`my_magic_bolt`, `my_fireball`, `my_ice_nova`, `my_heal`, `my_blink`, `my_arcane_storm`) con prerequisitos, costo de maná, enfriamiento y 2 ranuras equipables.
- **`HUDController.cs`**: Barra de experiencia discreta bajo MP e insignia de nivel (`PlayerXpChangedEvent` / `PlayerLevelUpEvent`).

### Combate, Esquiva, Bloqueo y Sistema Elemental
- **`PlayerController.cs` y `PlayerCombat.cs`**:
  - Esquiva (`TryDodge`) con enfriamiento e invulnerabilidad temporal manteniendo doble salto, coyote time, jump buffer y corte de salto.
  - Combos básicos de 3 golpes (`1.0x`/`1.12x`/`1.35x`), ataque cargado (`ChargedAttackHoldThreshold`), ataques aéreos/descendentes, bloqueo (`SetBlocking`) y ventana de parry/contraataque perfecto en `PlayerStats`.
- **`ElementalSystem.cs`, `IDamageable.cs`, `DamageCalculator.cs` y `CombatEntityBase.cs`**:
  - 6 elementos (`Physical`, `Fire`, `Ice`, `Poison`, `Lightning`, `Dark`), tabla de resistencias/debilidades y 3 reacciones elementales (`ThermalShock`, `ToxicCombustion`, `Superconduct`).

### Inteligencia Artificial, Jefes, Controles Móviles y Co-op
- **`EnemyAI.cs` y `BossAI.cs`**: Arquetipos de comportamiento (`Balanced`, `Rusher`, `RangedKiter`, `Tank`), retroceso táctico a distancia, alerta coordinada a aliados cercanos al recibir daño, elementos por jefe de bioma e indicador visual de telegrafía.
- **`TouchControls.cs`**: Botones para 2 habilidades equipadas + esquiva, junto a preferencias configurables de escala (`PF_TouchScale`), opacidad (`PF_TouchOpacity`) y modo zurdo (`PF_TouchLeftHanded`).
- **`CoopCombatRegistry.cs` y `NetworkCombatSync.cs`**: Validación autoritativa en el Anfitrión (`ValidateHostAttackRequest`) de alcance, enfriamiento anti-spam, objetivo vivo y acotación de ATK/multiplicadores.

### Validación
- Nueva suite **`Phase3CombatProgressionTests.cs`** (7 pruebas integrales). **110/110 pruebas EditMode aprobadas** y PlayMode en `03_Exploration.unity` sin errores de consola.

## [Fase 2 — Rediseño Profundo de Exploración, Biomas y Generación Procedural] - 2026-12-19

### Distribución Ponderada de Enemigos y Configuración de Biomas
- **`WorldConfigSO.cs`**: Se añadieron `BiomeIdentityType` (6 biomas), `EnemyRarityTier` (`Common`, `Uncommon`, `Elite`, `MiniBoss`), `WorldRandomEventType` (8 eventos), tablas ponderadas `enemySpawnTable` y `randomEventTable`, área inicial segura (`safeStartHalfWidth`), zonas de descanso (`restZoneInterval`), límites anti-repetición (`maxConsecutiveSameEnemy`), espaciado (`minEnemyGroupSpacing`), y gestión de semillas (`WorldSelectionState.ResolveExpeditionSeed`).
- **6 Biomas configurados (`world_*_exp.asset`)**: Se actualizaron `world_grasslands_exp`, `world_darklands_exp`, `world_mushroom_exp`, `world_snow_exp`, `world_ruins_exp` y `world_inferno_exp` con tablas balanceadas (≥12 enemigos primarios garantizados, sin exclusión del índice 0 después de zona 2) y semilla bloqueada de tutorial solo en Praderas.

### Generación del Terreno, Identidad de Bioma y Eventos Aleatorios
- **`BiomeFeatures.cs`**: Nuevos componentes jugables conectados al mundo generado:
  - `RestCampfireStation` (curación y limpieza de frío/veneno), `BouncyMushroomPad` (plataformas elásticas), `BiomeHazardZone` (esporas venenosas, ventiscas, erupciones volcánicas anunciadas), `SlipperyIceSurface` (hielo deslizante), `RuinSealMechanism` (sellos y puertas secretas), `SecretRoomPortalStation`, `TempBuffShrineStation`, `VillagerRescueStation`, `EnemyInvasionTrigger` y `LostMerchantStation`.
- **`WorldGenerator.cs`**:
  - Terreno multizona procedural con colinas, plataformas alcanzables (`Y <= 3.2 u`), puentes, techos de cueva, alcobas subterráneas, ruinas, habitaciones secretas, hogueras de descanso y rasgos propios de cada bioma.
  - Separación estricta de recursos (`>= 1.5 u`) con cobertura garantizada del `resourcePool`.
  - Zona de jefe diferenciada al final del mapa con entrada, arena, presentación y portal de retorno.

### Jefes, Rendimiento Android y Semillas Co-op
- **`BossAI.cs`**: La barra de vida del jefe permanece oculta al iniciar Exploración y se activa únicamente al comenzar el encuentro (`BeginEncounter` por proximidad/entrada a zona o daño; en Arena se mantiene activa desde el inicio).
- **`CombatEntityBase.cs` y `EnemyAI.cs`**: Modificadores de Élite/Minijefe (`ApplyEliteModifiers`) y activación/desactivación por proximidad (`EvaluateProximityDormancy`, radio `28 u`) para reducir carga de CPU/física en Android.
- **`PortalSelectorUI.cs`**: Resuelve la semilla de expedición (fija en tutorial, variable en expediciones posteriores) y la sincroniza en cooperativo vía `OnHostOpenTownPortal`.

### Validación
- Nueva suite **`Phase2ExplorationBiomesTests.cs`**: análisis automatizado de **600 mapas (100 semillas × 6 biomas)** + pruebas de encuentro de jefe, latencia de enemigos por proximidad, `BiomeFeatures` y semillas. **103/103 pruebas EditMode aprobadas**.

## [Fase 1 — Estabilidad, Corrección de Errores e Integridad del Progreso] - 2026-12-19

### Inventario y Transacciones Seguras
- **`InventoryManager.cs`**: Se añadió `InventoryItemDelta`, `CanFitItem`, `CanFitItems`, `CanFitTransaction` y `TryExecuteTransaction` para simular exactamente el inventario resultante (stacks existentes, `maxStack` y ranuras liberadas al consumir la última unidad de un ingrediente) antes de confirmar cualquier operación.
- **`CombinationSystem.cs`**: `TryDirectCraft` y `TryCombineDeterministic` validan espacio mediante `TryExecuteTransaction` / `CanFitTransaction`; si la mochila está llena no se consumen materiales ni pergaminos.
- **`SmeltingSystem.cs` y `PlayerSaveData.cs`**: Se añadió `pendingSmeltRewards` (compatible con guardados v2 existentes). Si la mochila está llena al terminar la fundición, los lingotes se resguardan en espera y se entregan automáticamente (`TryClaimPendingRewards`) al liberar espacio.
- **`ShopUI.cs`**: `BuyOffer` verifica `CanFitItem` antes de cobrar Oro o Tokens de Supervivencia.
- **`QuestManager.cs`**: `TryCompleteCurrentQuest` valida `TryExecuteTransaction` con todas las recompensas antes de consumir objetos de entrega, otorgar monedas o marcar la misión como completada.
- **`TownChestSystem.cs`**: `TryOpenChestDeterministic` valida la entrega del botín antes de consumir la llave del jugador.
- **`LootChest.cs` y `SecretTreasureChest.cs`**: Verifican capacidad antes de abrirse en solitario; en cooperativo `LootChest` suelta en el suelo cualquier excedente con `PickupItem.SpawnDynamicDrop`.
- **`PickupItem.cs`**: No se destruye ni reclama en red cuando no cabe en mochila; soporta recogida parcial dejando el remanente en el suelo.
- **`EquipmentManager.cs`**: Valida capacidad para devolver tanto la pieza reemplazada/desequipada como todas sus cartas engarzadas antes de ejecutar la acción.

### Fabricación, Libros y Recetas Visibles
- **`CombinationSystem.cs` y recetas `.asset`**: Se implementó `NormalizeBookId` (`combo_book_1` → `book_1`, `combo_book_2` → `book_2`) manteniendo compatibilidad con guardados previos; se normalizaron las 5 recetas `recipe_bow_*` y `recipe_staff_*`. Se unificó `CanCraftRecipe` para listar, previsualizar y fabricar.
- **`CombinationUI.cs`**:
  - Se reemplazó la grilla fija de 20 botones por un `ScrollRect` dinámico capaz de mostrar todas las 25 recetas de Armas y Herramientas y las 58+ recetas totales.
  - Se añadió barra de búsqueda por nombre/ingrediente, filtro `"Todas"` / `"Listas"` y contador `X/Y`.
  - Se cachearon los ingredientes agrupados para evitar asignaciones GC al ordenar.
  - Corregido `GetCraftableRecipes` para respetar `activeBookId` (100% aprobado en `Phase5UxPolishTests` línea 160).

### Recursos Faltantes (`herb`)
- Se crearon **`Pickup_Herb.prefab`** y **`Node_HerbBush.prefab`** a partir de `Item_herb.asset`.
- Se conectó `Node_HerbBush.prefab` a `world_grasslands_exp`, `world_mushroom_exp`, `world_darklands_exp` y `05_Survival.unity` (`SurvivalWaveManager`), además de añadir `Item_herb` como respaldo en `Catalog_GeneralGold.asset`.

### Identidad de Enemigos, Biomas y Misiones
- **`CombatEntityBase.cs`, `EnemyAI.cs`, `BossAI.cs`**: Identidad centralizada mediante `EnemyDataSO` y la propiedad `EnemyId`. Corregidos los prefabs `Enemy_Beetle.prefab` (`beetle`), `Enemy_Skeleton.prefab` (`skeleton`), el resto de enemigos y los 7 prefabs de jefes (`Boss_*.prefab`).
- **`WorldGenerator.cs`**: Corregido `GenerateMultizoneLayout` para conservar enemigos básicos (`Slime`) en todas las zonas con pesos progresivos (≥10 Slimes alcanzables en Praderas) y separación mínima entre nodos de recursos.
- **`QuestManager.cs`, `GameplayEvents.cs`, `ArenaWaveManager.cs`**: `ArenaBaptism` (Misión 4) ahora valida modo `Arena` y mundo/jefe de Praderas, rechazando jefes de Exploración u otros biomas.

### Supervivencia, Interfaz, Pausa y Modo Creativo
- **`SurvivalWaveManager.cs`**: `SpawnDayResources` repone únicamente los puntos de recursos vacíos o recolectados (sin acumulación tras múltiples amaneceres).
- **`TrapPlacer.cs`**: `IsPositionOccupiedByTrap` impide apilar múltiples muros o trampas en la misma posición.
- **`MainMenuUI.cs`**: Texto de capacidad del Baúl actualizado dinámicamente desde `InventoryManager` (`pestañas/6` y `ranuras/150`).
- **`UIModalManager.cs` y `SceneLoader.cs`**: Pausa contextual automática (`Time.timeScale = 0f`) al abrir paneles modales en solitario, simulación activa con aviso en cooperativo y restauración garantizada de `Time.timeScale = 1f` al cerrar, morir o cambiar de escena.
- **`CreativeItemsUI.cs` y `PauseMenuUI.cs`**: Catálogo creativo bloqueado en compilaciones de publicación (`!Application.isEditor && !Debug.isDebugBuild`).

### Guardado y Cloud Save Multi-Héroe
- **`SaveSystem.cs`**: Añadido `CreatePreCloudBackup` (`.precloud.bak`) antes de sobrescribir desde la nube.
- **`CloudSaveManager.cs`**: `CaptureLocalSaveSnapshot` clona en memoria sin llamar a `SaveGame()` ni alterar `lastSavedUtcUnixMs` antes de comparar; sincroniza `cloudRevision`.
- **`CloudSaveConflictResolver.cs`**: Puntúa las 3 ranuras de héroe (`characterSlots`, incluidos héroes inactivos) y detecta divergencia entre ranuras para disparar `ManualConflict` en lugar de borrar héroes en silencio.

### Pruebas
- Nueva suite **`Phase1StabilityIntegrityTests.cs`** (8 pruebas integrales) + 92 pruebas existentes = **100/100 pruebas EditMode aprobadas**.
