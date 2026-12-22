# Guía de Dirección Artística — Pixel Frontier: Survival Chronicles

## 1. Estándar Pixel Art y Cámara
- **Resolución lógica de juego:** `320 × 180` a `24 PPU` (`CanonicalRefWidth = 320`, `CanonicalRefHeight = 180`, `CanonicalGameplayPPU = 24`).
- **Pixel Snapping:** Activado (`m_PixelSnapping: 1`) en todas las escenas jugables (`02_TownHub`, `03_Exploration`, `04_Arena`, `05_Survival`) junto con `PixelPerfectCamera.RoundToPixel` en `CameraFollow2D`.
- **Compatibilidad de pantalla:** `m_CropFrame: 0` en todas las escenas para soportar proporciones móviles `16:9`, `18:9`, `19.5:9` y `20:9` sin franjas negras ni recortes bruscos.
- **Integridad de sprites:** Ningún sprite de personaje se deforma más allá del rango `[0.96, 1.04]` en escala procedural.

## 2. Paletas por Bioma e Iluminación URP 2D
- **Pueblo Central (`TownHub`):** Luz cálida dorada de día, azul noche legible (`>= 0.54`) con antorchas y hogueras dinámicas (`Light2DFlicker`).
- **Praderas:** Cielo azul luminoso, vegetación verde saturada, luciérnagas nocturnas.
- **Tierras Oscuras:** Violáceos profundos, cristales luminosos (`#A870FF`) y visibilidad nocturna garantizada (`>= 0.44`).
- **Valle de Hongos:** Turquesas y esporas bioluminiscentes (`#66F5A3`).
- **Valle Nevado:** Blancos fríos, hielo cian (`#85E0FF`) y hogueras cálidas de contraste.
- **Ruinas Antiguas:** Ocres de templo y luz ámbar en sellos/antorchas (`#FFCC57`).
- **Profundidades Ígneas:** Rojos volcánicos, cenizas en suspensión y brillo de lava (`#FF6B24`).
- **Regla de visibilidad nocturna:** Ninguna transición día/noche baja la luz global por debajo de `0.42f`.

## 3. Presupuesto de Rendimiento Android (60 FPS)
- Todos los efectos de partículas (`VFXManager`) usan `ObjectPool` precalentado (`48` partículas + `8` anillos) sin asignaciones GC en `Update`.
- Máximo recomendado de `Light2D` dinámicas simultáneas en pantalla: 6–8 fuentes (hogueras, antorchas, proyectiles y hechizos).
