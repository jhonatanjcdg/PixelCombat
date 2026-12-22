# Game Design Document (GDD): Pixel Frontier: Survival Chronicles

> **Propósito de este documento:** Especificación completa de diseño y arquitectura técnica orientada a producción en **Unity 6.6 (URP 2D)** para **Android**, estructurada para ser leída y ejecutada paso a paso por agentes de IA (Gemini en Antigravity con Unity MCP).
> **Estado actual:** Verificado sobre Unity `6000.6.12f1` (v0.10.0 + Fase 1 de Estabilidad e Integridad). Consulta [CHANGELOG.md](../CHANGELOG.md) para los cambios implementados respecto al borrador inicial (ej. combate sin Stamina y resolución Pixel Perfect `320×180` en escenas jugables).

---

## 1. Ficha Técnica y Visión General

| Campo | Especificación |
| :--- | :--- |
| **Título provisional** | *Pixel Frontier: Survival Chronicles* |
| **Referente principal** | *Pixel Survival Game 2* (Cowbeans) — sucesor espiritual con IP, arte, nombres y balance 100% originales |
| **Género** | Action-Survival RPG 2D / Crafting / Monster Taming |
| **Perspectiva** | 2D Side-Scrolling (desplazamiento lateral con profundidad visual por capas Parallax) |
| **Estilo visual** | Pixel Art 16-bit (tiles de 16×16 px, personajes 16×24 px, jefes 48×48–64×64 px) |
| **Plataforma objetivo** | Android 10+ (API 29+), ARM64, IL2CPP |
| **Motor** | Unity 6.6 (`6000.6.x`), Universal Render Pipeline (URP) 2D, New Input System |
| **Jugadores** | 1 jugador (MVP) → Cooperativo online hasta 4 jugadores (Fase 5) |
| **Orientación** | Landscape (Horizontal, soporte automático de Safe Area y pantallas plegables) |
| **Sesión objetivo** | 5 a 15 minutos por partida |

### 1.1 High Concept (Pitch)
Un RPG de supervivencia y acción en pixel art 2D donde exploras biomas hostiles, combates oleadas en arenas, defiendes tu base nocturna con trampas, descubres cientos de combinaciones secretas de crafteo y crías mascotas nacidas de huevos de monstruo, solo o en cooperativo de hasta 4 jugadores.

### 1.2 Pilares de Diseño
1. **Descubrimiento y Crafteo con Riesgo:** Experimentar combinando objetos para desbloquear recetas secretas, gestionando tasas de éxito con pergaminos y libros de combinación.
2. **Progresión Tangible por Capas:** Mejorar herramientas para conseguir mejores minerales, fundir lingotes para forjar equipo superior, y cazar jefes para obtener llaves, cartas y huevos de mascota.
3. **Tres Ritmos de Juego Complementarios:** Exploración pausada con recolección, Arena frenética de 3 minutos + jefe, y Supervivencia táctica con ciclo día/noche y construcción de trampas.
4. **Experiencia Móvil Robusta (Mejoras clave sobre el referente):** Guardado automático local + nube (Google Play Games Services) para evitar pérdida de cuentas, controles táctiles personalizables con auto-ataque opcional y economía justa sin paywalls agresivos.

---

## 2. Core Loop y Flujo de Juego

### 2.1 Loops de Jugabilidad
- **Micro-Loop (30 s – 3 min):** Moverse → Talar/Minar/Combatir → Recoger botín → Gestionar Stamina/HP/Estados alterados.
- **Meso-Loop (5 – 15 min):** Activar portal en el Pueblo → Completar incursión (Exploración, Arena o Noche de Supervivencia) → Regresar al Pueblo → Fundir minerales, combinar objetos, incubar huevos y equipar mejoras.
- **Macro-Loop (Días – Semanas):** Desbloquear biomas más difíciles → Completar cadena de misiones de NPCs → Abrir áreas secretas del Pueblo → Conseguir equipamiento de rareza Maestro y evolucionar mascotas de alto rango → Jugar cooperativo con amigos.

### 2.2 Flujo de Escenas (Scene Architecture)
```
[00_Boot] (Carga servicios, SaveManager, AudioManager, Localization)
    │
    ▼
[01_MainMenu] (Selección/Creación de Héroe, Opciones, Cloud Sync)
    │
    ▼
[02_TownHub] (Pueblo seguro: NPCs, Horno, Tiendas, Baúl, Incubadora, Selector de Portales)
    ├──► [03_Exploration] (Bioma procedural con recursos, mobs y cofres)
    ├──► [04_Arena]       (Mapa cerrado: 3 min de oleadas + Jefe)
    └──► [05_Survival]    (Corredor horizontal: Día = farmear/construir, Noche = oleadas ambos lados)
```

---

## 3. Controles, Cámara y UX Móvil (Android)

### 3.1 Controles Táctiles (Unity New Input System)
- **Lado izquierdo:** D-Pad direccional o Joystick virtual flotante (configurable en Ajustes) para movimiento Izquierda/Derecha.
- **Lado derecho:**
  - **Botón Ataque / Usar herramienta** (mantener presionado para ataque continuo; interruptor opcional de **Auto-Attack** en HUD).
  - **Botón Salto** (altura variable según duración del toque).
  - **Botón Interacción / Recoger** (contextual: hablar con NPC, abrir cofre, entrar al portal, usar horno).
  - **Botón Habilidad Especial** (consume Mana, con indicador radial de cooldown).
- **Barra inferior (Hotbar):** 5 ranuras de acceso rápido (pociones, trampas, comida, libros de combinación).
- **Barra superior:**
  - Izquierda: Barras de **HP** (rojo), **MP** (azul), **SP/Stamina** (amarillo/verde) y retrato de mascota activa.
  - Centro: Reloj del ciclo Día/Noche (en Supervivencia) o temporizador de 3:00 (en Arena) + iconos de **Estados Alterados** justo debajo del reloj.
  - Derecha: Acceso rápido a Inventario, Ventana de Combinación, Misiones y Menú/Pausa (con botón explícito de **"Guardar y Salir"**).

### 3.2 Cámara y Escalado
- **URP 2D Pixel Perfect Camera:** Resolución de referencia `480 × 270` (relación 16:9 exacta, escalado entero para pixel art nítido en pantallas 1080p/1440p).
- **Cinemachine 2D:** Seguimiento suave con *look-ahead* horizontal, límites por escena (*Confiner2D*) y *screen shake* sutil en golpes críticos y ataques de jefes.
- **Safe Area Fitter:** Script obligatorio en el Canvas raíz para respetar *notches*, cámaras perforadas y barras de gestos de Android.

---

## 4. Personajes, Estadísticas y Combate

### 4.1 Héroes Iniciales
Al crear una partida, el jugador elige entre dos arquetipos (ambos personalizables luego con trajes/armaduras):

| Arquetipo | HP Base | DEF Base | MP Base | SP Base | ATK Base | Enfoque |
| :--- | :---: | :---: | :---: | :---: | :---: | :--- |
| **Vanguardia** | 120 | 5 | 40 | 100 | 10 | Mayor supervivencia física y aguante cuerpo a cuerpo |
| **Mística** | 95 | 8 | 70 | 100 | 9 | Mayor defensa inicial y uso frecuente de habilidades mágicas |

### 4.2 Fórmulas de Combate
Para que Gemini implemente lógica determinista y fácil de balancear:
- **Daño efectivo:**
  `Damage = Max(1, Round((AttackerATK * SkillMultiplier) - (DefenderDEF * 0.75)))`
  *(Con variación aleatoria de ±8% y probabilidad de golpe crítico base de 5% con multiplicador `1.5x`)*
- **Velocidad de ataque:** Cooldown entre golpes = `1.0f / WeaponAttackSpeed` (en segundos).
- **Knockback:** Impulso horizontal `Vector2(direction * KnockbackForce * (1 - TargetKnockbackResist), 1.5f)`.
- **Stamina (SP):** Cada golpe o acción de recolección consume `3–6 SP`. Se regenera naturalmente a `12 SP/s` tras `1.2 s` sin atacar (salvo bajo estado *Fatiga*).
- **Escalado Multijugador (Co-op):** En salas de 2, 3 o 4 jugadores, el HP de los enemigos se multiplica por `2.0x` (tope máximo `2.0x` para no volver el combate tedioso).

### 4.3 Estados Alterados (Status Effects)
Duración base: **10 segundos**. No se acumulan múltiples instancias del mismo estado (se reinicia el temporizador), pero pueden coexistir estados distintos. Curables con pociones específicas o bloqueables con equipo de inmunidad.

| Estado | Efecto Mecánico | Cura / Mitigación |
| :--- | :--- | :--- |
| **Veneno (Poison)** | Pierde HP cada 1.5 s. Daño por tick = `1 + Floor(MaxHP / 15)` | Poción Antídoto / Anillo Antiveneno |
| **Fatiga (Fatigue)** | Detiene por completo la regeneración natural de Stamina | Poción Energética / Comida |
| **Congelación (Cold)** | Reduce Velocidad de Movimiento y Ataque en 35% | Poción Térmica / Capa de Invierno |
| **Quemadura (Burn)** | Daño fijo de fuego por segundo (`3% MaxHP/s`) y reduce DEF en 15% | Poción de Agua / Escudo Ignífugo |

### 4.4 Muerte y Reaparición
Al llegar a `0 HP`, el jugador regresa al Pueblo. No pierde equipo equipado ni progreso de misiones; opcionalmente pierde el 15% del oro recogido en esa incursión (nunca objetos clave), o puede usar una **Poción de Revivir** / ver 1 anuncio bonificado opcional para reaparecer en el sitio con 50% HP (máximo 1 vez por incursión).

---

## 5. Modos de Juego y Mundos

El jugador accede a todos los mundos desde el **Altar de Portales** en el Pueblo: selecciona el mundo y pulsa **"Activar"** para abrir el portal correspondiente.

### 5.1 Pueblo Central (Town Hub)
Zona segura horizontal con 6 estaciones clave:
1. **Altar de Portales:** Selector de mundos (Exploración, Arena, Supervivencia).
2. **NPC Guía / Misiones:** Entrega recompensas y enseña mecánicas progresivamente.
3. **Mercader General y Mercader de Tokens:** Compra/venta con Oro y Tokens de Supervivencia.
4. **Horno de Fundición (Smelter):** Se desbloquea mediante misión; transforma menas + carbón en lingotes.
5. **Incubadora de Mascotas y Baúl de Almacenamiento:** Eclosión de huevos y depósito ampliable de ítems.
6. **Zona Secreta del Muro:** Un muro agrietado al extremo derecho del pueblo que solo se destruye con el *Martillo Rompemuros* (botín del jefe de Supervivencia), desbloqueando cofres especiales y mercader raro.

### 5.2 Modo Exploración
Mapas extensos generados proceduralmente por segmentos (tilesets + spawners aleatorios de árboles, rocas, vetas minerales, hierbas, enemigos y cofres).

| Bioma | Nivel Rec. | Recursos Clave | Enemigos Comunes | Botín Destacado |
| :--- | :---: | :--- | :--- | :--- |
| **1. Praderas Verdes** | 1–5 | Madera, Piedra, Carbón, Hierba | Slime, Escarabajo, Avispa | Gelatina, Huevo Slime |
| **2. Tierras Oscuras** | 6–12 | Mena de Cobre, Hueso, Seta Oscura | Esqueleto, Murciélago, Momia | Pergaminos, Llave Plata |
| **3. Valle de Hongos** | 13–20 | Mena de Hierro, Esporas, Madera Mágica | Hongo Gigante, Babosa Tóxica | Libro Comb. II, Antídotos |
| **4. Valle Nevado** | 21–30 | Cristal de Hielo, Mena de Plata | Lobo Ártico, Gólem de Hielo | Equipo Térmico, Llave Oro |
| **5. Ruinas Antiguas** | 31–42 | Mena de Oro, Reliquia, Polvo Arcano | Guardián de Piedra, Espectro | Cartas de Mejora, Huevos Raros |
| **6. Profundidades Ígneas** | 43+ | Obsidiana, Rubí, Núcleo de Fuego | Demonio Menor, Elemental Lava | Llave Maestro, Armas Épicas |

### 5.3 Modo Arena
- **Diseño:** Escenario cerrado y compacto, **sin nodos de recolección**.
- **Reglas:** Oleadas continuas de enemigos durante **3 minutos** (`180 s`). Al llegar a `0:00`, aparece el **Jefe de la Arena**.
- **Recompensas:** Al derrotar al Jefe caen cofres de botín, gemas, llaves de cofre (Plata/Oro/Maestro), libros de combinación y huevos de monstruo con mayor probabilidad que en Exploración.
- **Arenas iniciales:** Arena de Praderas, Arena Oscura, Arena de Hongos, Arena Helada, Arena Ígnea y Arena de Huevos (especializada en *drops* de mascotas).

### 5.4 Modo Supervivencia
- **Diseño:** Corredor horizontal extenso con una zona central despejada para construir defensas.
- **Ciclo Día/Noche:**
  - **Día (2 min):** Aparecen árboles, rocas, minerales y recursos básicos. El jugador recolecta, repara muros y coloca trampas.
  - **Noche (2 min):** Iluminación tenue (luces 2D en antorchas/trampas). Los enemigos aparecen continuamente desde **ambos extremos (izquierda y derecha)** y avanzan hacia el jugador y sus estructuras.
- **Progresión:** Sobrevivir cada noche otorga **Tokens de Supervivencia** y escala la dificultad. Cada **6 días** aparece un **Jefe Nocturno** con botín exclusivo (como el *Martillo Rompemuros*).

---

## 6. Sistemas de Progresión y Crafteo

### 6.1 Crafteo por Combinación (Sistema Firma)
- **Interfaz:** 2 a 3 ranuras de ingredientes + 1 ranura opcional de **Modificador** (Pergamino de Combinación).
- **Reglas:**
  - El orden de los ingredientes puede importar en recetas secretas avanzadas (o ser independiente en recetas básicas, configurable por booleano `isOrderSensitive` en `CombinationRecipeSO`).
  - Si existe receta, se muestra el ícono del resultado y su **% de éxito base** (ej. 50% a 85% según rareza). Si no existe, muestra **"Desconocido"**.
  - **Modificadores de probabilidad:**
    - **Pergamino de Combinación:** `+35%` de probabilidad de éxito (se consume al intentar).
    - **Libro de Combinación:** Al usarse desde la Hotbar, permite combinar recetas contenidas en ese libro con **`+50%`** de probabilidad (y se pueden combinar ambos efectos hasta un tope de `100%`).
  - **Fallo:** Si la combinación falla, se consumen los ingredientes (o se devuelve 1 ingrediente menor en recetas de nivel 1 para no frustrar al jugador nuevo).

#### Recetas Semilla (Ejemplo para MVP)
| Ingrediente 1 | Ingrediente 2 | Ingrediente 3 | Resultado | Éxito Base |
| :--- | :--- | :--- | :--- | :---: |
| Madera | Piedra | — | Muro de Madera | 85% |
| Madera | Gelatina | — | Antorcha / Trampa Pegajosa | 80% |
| Hierba | Gelatina | — | Poción de Salud Menor | 75% |
| Piedra | Carbón | Hierba | Pretzel de Supervivencia (Misión) | 70% |
| Lingote de Cobre | Madera | — | Espada de Cobre | 75% |
| Lingote de Hierro | Piedra | Carbón | Trampa de Pinchos | 65% |

### 6.2 Fundición (Smelting)
- **Receta estándar:** `5 Menas + 1 Carbón → 1 Lingote`.
- **Tiempos:** Cobre (`10 s`), Hierro (`20 s`), Plata (`35 s`), Oro (`50 s`), Obsidiana (`75 s`).
- Permite colas de fundición que continúan corriendo mientras el jugador explora otros mundos.

### 6.3 Trampas y Estructuras Defensivas (Modo Supervivencia)
- **Muros (Madera / Piedra / Acero):** Bloquean el avance enemigo con HP propio; reparables con martillo.
- **Pinchos de Suelo:** Infligen daño continuo a enemigos que caminan encima.
- **Trampa Pegajosa / Hielo:** Ralentiza enemigos un 50% en su zona.
- **Torreta Automática:** Dispara proyectiles a enemigos en rango usando munición o energía temporal.
- **Bomba de Proximidad:** Explosión en área al activarse (un solo uso).

### 6.4 Huevos de Monstruo y Mascotas (Pets)
- Los enemigos y jefes tienen probabilidad de soltar **Huevos de Monstruo** (Común, Raro, Épico, Legendario).
- Se incuban en el Pueblo (tiempo de incubación o pasos/enemigos derrotados).
- **Comportamiento en juego:** La mascota activa sigue al jugador, ataca automáticamente a enemigos cercanos y otorga un **bono pasivo** (ej. +10% recolección, +5 DEF, regeneración de MP).
- **Progresión:** Ganan XP al combatir junto al jugador y evolucionan al nivel 10 y nivel 25 cambiando de sprite y mejorando estadísticas.

### 6.5 Equipamiento, Cofres y Cartas
- **Slots de equipo:** Arma, Escudo, Armadura/Traje, Casco, Anillo 1, Anillo 2, Herramienta (Pico/Hacha).
- **Sistema de Cofres (en el Pueblo):**
  - **Cofre de Plata:** Materiales, consumibles y equipo común/poco común (probabilidad ponderada por rareza).
  - **Cofre de Oro:** Equipamiento raro/épico y Cartas de Mejora (ponderado por rareza).
  - **Cofre Maestro:** Equipamiento de élite y Cartas de Mejora con **probabilidad equitativa** entre los ítems de su tabla.
- **Cartas de Mejora:** Se insertan en armas/armaduras para añadir atributos (+ATK, +DEF, +Robo de Vida, Inmunidad a Veneno).

### 6.6 Cadena de Misiones Iniciales (Tutorial Orgánico)
1. **Misión 1 — "Primer Refugio":** Tala un árbol y pica una roca en Praderas → Combina Madera + Piedra para crear un *Muro de Madera* → Recompensa: *Libro de Supervivencia* + 100 Oro.
2. **Misión 2 — "Caza de Gelatinas":** Derrota 10 Slimes y entrega 10 Gelatinas a la NPC → Recompensa: *Libro de Combinación I*.
3. **Misión 3 — "El Arte del Horno":** Combina un *Pretzel de Supervivencia* usando el Libro I → Desbloquea el **Horno de Fundición** en el Pueblo.
4. **Misión 4 — "Bautismo en la Arena":** Completa la Arena de Praderas y derrota al primer Jefe → Recompensa: *Llave de Plata* + *Huevo de Slime*.
5. **Misión 5 — "Sobrevive a la Noche":** Sobrevive 1 noche completa en Supervivencia Praderas usando al menos 2 trampas → Recompensa: 25 Tokens de Supervivencia + *Anillo de Defensa I*.

---

## 7. Economía y Monetización Ética (Android)

- **Monedas:**
  - **Oro:** Obtenido de enemigos, misiones y venta de ítems. Uso: tiendas del pueblo, reparaciones, expansión de inventario.
  - **Tokens de Supervivencia:** Obtenidos al sobrevivir noches y jefes de Supervivencia. Uso: anillos, trampas avanzadas y equipo exclusivo.
  - **Gemas:** Obtenidas en logros, jefes de Arena, recompensas diarias y compras opcionales. Uso: llaves maestras, trajes cosméticos, ranuras extra de baúl.
- **Monetización no intrusiva:**
  - **Anuncios Bonificados (Rewarded Ads) 100% opcionales:** Cofre diario gratuito, 1 revivir por incursión, o reducir tiempo de incubación. Cero anuncios intersticiales forzados en medio del combate.
  - **IAP opcionales:** Paquetes cosméticos, expansión de inventario/baúl y paquetes de gemas. Todo el contenido jugable es obtenible jugando.

---

## 8. Dirección de Arte y Audio

- **Arte 2D (Pixel Art):**
  - `Pixels Per Unit (PPU) = 16`, `Filter Mode = Point (no filter)`, `Compression = None` en texturas de sprites.
  - **Sprite Atlases** separados por categoría (`UI_Atlas`, `Town_Atlas`, `Biome_Grasslands_Atlas`, `Characters_Atlas`) para mantener *draw calls* bajo 40.
  - **URP 2D Lighting:** Luz global con gradiente por hora del día en Supervivencia + `Light2D` puntuales en antorchas, portales, proyectiles mágicos y jefes.
- **Audio:**
  - Música chiptune/retro de 16-bit con bucle limpio: 1 tema relajado para el Pueblo, 1 aventurero para Exploración, 1 enérgico para Arena/Jefes y 1 tenso para la Noche en Supervivencia.
  - SFX cortos en `.wav`/`.ogg` con variación aleatoria de *pitch* (`0.92–1.08`) para golpes, minería, tala, combinación exitosa, combinación fallida, eclosión de huevo y subida de nivel.

---

## 9. Arquitectura Técnica para Unity 6.6 + Android (AI-Ready)

Esta sección define los contratos técnicos exactos para que Gemini en Antigravity genere código limpio, modular y sin deuda técnica.

### 9.1 Estructura de Carpetas del Proyecto
```text
Assets/
└── _Project/
    ├── Art/
    │   ├── Sprites/ (Characters, Enemies, Pets, Tilesets, Items, Traps, UI)
    │   ├── Animations/
    │   └── Materials/ (URP 2D Lit / Unlit)
    ├── Audio/ (Music, SFX)
    ├── Data/ (ScriptableObjects: Items, Recipes, Enemies, Pets, Quests, Worlds)
    ├── Prefabs/ (Player, Enemies, Pets, Traps, Pickups, Projectiles, UI)
    ├── Scenes/ (00_Boot, 01_MainMenu, 02_TownHub, 03_Exploration, 04_Arena, 05_Survival)
    └── Scripts/
        ├── Core/ (GameManager, SaveSystem, SceneLoader, ObjectPool, EventBus)
        ├── Player/ (PlayerController, PlayerStats, PlayerCombat, StatusEffectHandler)
        ├── Inventory/ (InventoryManager, EquipmentManager, ItemDataSO)
        ├── Crafting/ (CombinationSystem, SmeltingSystem, RecipeDatabaseSO)
        ├── Combat/ (DamageCalculator, IDamageable, EnemyAI, BossAI, Projectile)
        ├── World/ (WorldGenerator, DayNightCycle, ArenaWaveManager, SurvivalWaveManager, TrapBase)
        ├── Pets/ (PetController, PetHatchery, PetDataSO)
        ├── Quests/ (QuestManager, QuestDataSO, NPCInteractable)
        └── UI/ (HUDController, TouchControls, InventoryUI, CombinationUI, SafeAreaFitter)
```

### 9.2 Contratos de Datos (`ScriptableObject` y Guardado)

```csharp
// Ejemplo de contrato para Items
public enum ItemCategory { Material, Weapon, Shield, Armor, Helmet, Ring, Tool, Consumable, Trap, Egg, Book, Scroll, Key, Card }
public enum ItemRarity { Common, Uncommon, Rare, Epic, Master }

[CreateAssetMenu(menuName = "PixelFrontier/ItemData")]
public class ItemDataSO : ScriptableObject {
    public string itemId;
    public string displayName;
    [TextArea] public string description;
    public Sprite icon;
    public ItemCategory category;
    public ItemRarity rarity;
    public int maxStack = 99;
    public int sellPrice;
    // Bonificadores si es equipo
    public int bonusHP, bonusDEF, bonusATK, bonusMP;
    public float attackSpeed = 1.0f;
    public float knockback = 3.0f;
}

// Ejemplo de contrato para Recetas de Combinación
[CreateAssetMenu(menuName = "PixelFrontier/CombinationRecipe")]
public class CombinationRecipeSO : ScriptableObject {
    public string recipeId;
    public ItemDataSO[] ingredients; // 2 o 3 elementos
    public bool isOrderSensitive = false;
    public ItemDataSO resultItem;
    public int resultQuantity = 1;
    [Range(5, 100)] public int baseSuccessRate = 75;
    public string requiredBookId; // Opcional
}
```

### 9.3 Sistema de Guardado Robusto (Cero Pérdida de Datos)
- **Guardado Local:** Serialización JSON (`PlayerSaveData`) con escritura atómica (escribe a `.tmp`, valida checksum y reemplaza el archivo principal) + copia de respaldo (`.bak`) en `Application.persistentDataPath`.
- **Autoguardado:** Al volver al Pueblo, al completar una misión, al abrir un cofre, al terminar una combinación y al pausar la app (`OnApplicationPause`).
- **Guardado en la Nube (Fase 5):** Integración con **Google Play Games Services (GPGS) Saved Games** con resolución de conflictos por timestamp + progreso total.

### 9.4 Configuración Obligatoria de Android en Unity 6.6
- **Scripting Backend:** `IL2CPP` con arquitectura `ARM64` (requisito Google Play).
- **Graphics API:** `Vulkan` con fallback a `OpenGL ES 3.0`.
- **Target Frame Rate:** `Application.targetFrameRate = 60;` y `QualitySettings.vSyncCount = 0;`.
- **Rendimiento:** Object Pooling obligatorio para proyectiles, enemigos, partículas y números flotantes de daño; sin llamadas a `FindObjectOfType` ni asignaciones de memoria (`new`) dentro de `Update()`.
- **Diagnóstico Unity 6.6:** Habilitar *Profileable Shell* en perfiles de compilación Android para perfilar CPU/GPU en dispositivo real.

### 9.5 Preparación para Multijugador Co-op (Fase 5)
- Separar siempre la entrada (`PlayerInput`) de la simulación (`PlayerController`) y el estado (`PlayerStats`).
- Usar **Unity Netcode for GameObjects (NGO)** + **Unity Gaming Services (Lobby + Relay)** para salas de hasta 4 jugadores sin necesidad de mantener servidores dedicados propios.

---

## 10. Hoja de Ruta por Fases (Prompts de Ejecución para Gemini en Antigravity)

> **Regla de oro:** No le pidas a Gemini que construya todo el juego en un solo prompt. Dale una fase a la vez, prueba en el Editor de Unity 6.6, haz commit en Git y pasa a la siguiente fase.

### Fase 0: Inicialización y Arquitectura Base
- **Objetivo:** Crear la estructura de carpetas, configurar URP 2D + Pixel Perfect Camera + New Input System + perfiles de Android, e implementar `GameManager`, `EventBus`, `ObjectPool` y `SaveSystem` con pruebas en consola.
- **Criterio de aceptación:** El proyecto compila sin errores ni warnings y guarda/carga un JSON de prueba correctamente.

### Fase 1: Vertical Slice Jugable (Movimiento, Combate y Recolección)
- **Objetivo:** Crear escena de prueba con `PlayerController` (controles táctiles + teclado para pruebas en PC), `PlayerStats` (HP/MP/SP), `PlayerCombat` (ataque, auto-ataque, knockback), 1 enemigo (Slime con IA de patrulla/persecución), 2 nodos recolectables (Árbol y Roca) y HUD básico con `SafeAreaFitter`.
- **Criterio de aceptación:** Puedes moverte, saltar, talar, picar, matar Slimes, ver números de daño y recoger ítems con sprites placeholder limpios.

### Fase 2: Pueblo Central, Inventario, Crafteo y Fundición
- **Objetivo:** Implementar `02_TownHub`, `InventoryManager` (mochila + hotbar + equipo), `CombinationSystem` (2–3 slots, estado "Desconocido", % de éxito, Pergamino +35% y Libro +50%), `SmeltingSystem` (Horno), baúl de almacenamiento y las primeras 15 recetas y 20 ítems en `ScriptableObjects`.
- **Criterio de aceptación:** Puedes recolectar Madera y Piedra, volver al Pueblo, combinarlas en un Muro de Madera, usar un Pergamino y fundir menas de cobre en el horno.

### Fase 3: Los 3 Modos de Juego (Exploración, Arena y Supervivencia)
- **Objetivo:** Implementar el Altar de Portales, `WorldGenerator` (Praderas y Tierras Oscuras), `ArenaWaveManager` (3 minutos + Jefe de Praderas) y `SurvivalWaveManager` (ciclo Día/Noche con iluminación 2D, oleadas desde ambos lados, colocación de muros y trampas de pinchos).
- **Criterio de aceptación:** Los 3 modos son completamente jugables de principio a fin, con retorno seguro al Pueblo y entrega de recompensas/Tokens.

### Fase 4: Mascotas, Misiones, Estados Alterados y Contenido Completo
- **Objetivo:** Implementar `StatusEffectHandler` (Veneno, Fatiga, Congelación, Quemadura), `PetHatchery` + `PetController`, `QuestManager` con la cadena de 5 misiones tutoriales, Cofres (Plata/Oro/Maestro), Cartas de Mejora, los 6 biomas completos y la zona secreta del Muro en el Pueblo.
- **Criterio de aceptación:** Un jugador nuevo puede completar toda la cadena de misiones sin instrucciones externas, eclosionar una mascota y vencer a los jefes de los biomas iniciales.

### Fase 5: Pulido Android, Arte Final, Audio, Cloud Save y Co-op
- **Objetivo:** Sustituir placeholders por sprites pixel art definitivos con Sprite Atlases, integrar música/SFX, añadir Google Play Games Services Cloud Save, anuncios bonificados opcionales, compilar APK/AAB en Unity 6.6 y validar 60 FPS en un teléfono Android real. Como hito final, activar cooperativo online de hasta 4 jugadores con Netcode for GameObjects + UGS Lobby/Relay.
- **Criterio de aceptación:** APK/AAB firmado funcionando a 60 FPS estables en Android, con guardado en la nube verificado y sin fugas de memoria.
