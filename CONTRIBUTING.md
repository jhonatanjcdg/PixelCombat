# Guía de Contribución — PixelCombat

## 1. Estrategia de Ramas

- **`main`**: Código estable por hitos/fases. No hacer push directo con trabajo en progreso; integrar desde `develop` mediante Pull Request.
- **`develop`**: Rama principal de integración. Todas las ramas de trabajo nacen y se integran aquí primero.
- **Ramas de trabajo**:
  - `feat/phase-<N>-<nombre-corto>` (ej. `feat/phase-1-player-combat`)
  - `fix/<descripcion-corta>` (ej. `fix/save-checksum-edgecase`)
  - `chore/<descripcion-corta>` (ej. `chore/ci-hygiene`)

---

## 2. Convención de Commits (Conventional Commits)

Usa el formato `<tipo>(<alcance>): <resumen>`:

- `feat(phase-1): add PlayerController and touch input`
- `fix(save): handle empty backup file during load`
- `test(core): add EditMode tests for ObjectPool`
- `chore(repo): update CI workflow`
- `docs(gdd): clarify arena wave timing`
- `refactor(combat): extract DamageCalculator helper`

---

## 3. Reglas Obligatorias de Unity en Git

1. **Archivos `.meta`:** Todo archivo o carpeta dentro de `Assets/` **debe** incluir su `.meta` correspondiente (excepto archivos ocultos como `.gitkeep`). Nunca borres o muevas assets fuera de Unity sin actualizar su `.meta`.
2. **Carpetas ignoradas:** Nunca commitees `Library/`, `Temp/`, `Obj/`, `Build/`, `Builds/`, `Logs/` ni `.utmp/`.
3. **Git LFS:** Texturas (`.png`, `.psd`), audio (`.wav`, `.ogg`, `.mp3`), fuentes (`.ttf`, `.otf`) y paquetes (`.unitypackage`) están gestionados por Git LFS en `.gitattributes`. Asegúrate de tener `git lfs install` activo.
4. **Merge de escenas y prefabs (`UnityYAMLMerge`):** Ejecuta una vez en tu entorno local:
   ```bash
   unity vcs merge-setup
   unity vcs hooks install
   ```
5. **Estándares de código (GDD §9.4):**
   - Prohibido usar `FindObjectOfType` en código nuevo.
   - Evitar asignaciones (`new`) dentro de `Update()`.
   - Usar `ObjectPool` para proyectiles, enemigos, partículas y números de daño.
   - Ejecutar `EditMode` tests y verificar **0 errores y 0 warnings** en Consola antes de abrir un PR.
