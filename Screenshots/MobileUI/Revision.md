# Revisión de UI móvil de Pixel Combat

Unity 6000.6.12f1 con uGUI, TMP e Input System. Las cinco escenas se guardaron desde el Editor mediante Unity CLI. El historial de la consola se conservó. El cursor inicial fue 46 y el final fue 127. Se corrigió un error de compilación intermedio CS0246. Desde el cursor 104 no aparecieron errores ni advertencias.

## Capturas del Editor

La vista de juego se fijó temporalmente en 1280 × 720 horizontal. Se activó la simulación de indicaciones táctiles. Las capturas de los ajustes muestran dos posiciones de ejemplo de los deslizadores sin cambiar el volumen guardado. El reloj de Supervivencia al máximo usa una noche de tres dígitos simulada. No hubo prueba en un dispositivo Android físico.

| Vista | Pueblo | Exploración |
|---|---|---|
| HUD | [Normal](02-HUD.png) | [Normal](03-HUD.png) |
| Inventario | [Vender](02-Inventario.png) | [Vender](03-Inventario.png) |
| Mesa | [Arco de Hierro](02-Mesa.png) | [Arco de Hierro](03-Mesa.png) |
| Pausa | [Ajustes](02-Pausa.png) | [Ajustes](03-Pausa.png) |
| Zurdo | [Controles](02-Zurdo.png) | [Controles](03-Zurdo.png) |

En la primera revisión se detectaron el marco del reloj vacío y las etiquetas de volumen pequeñas. Tras ajustarlos se revisaron los tamaños máximos, se añadió margen al texto de ATAQUE y SFX y se limitó el título principal a una línea. Las imágenes finales muestran la receta completa en dos líneas y los controles separados de la barra rápida. Se revisaron además los HUD de Arena y Supervivencia y los ajustes del menú principal.

## Validación

- Las 14 pruebas de Phase6MobileUiValidationTests pasaron, incluidas las de pivotes, referencias y límites de los rectángulos de HUD en las cuatro escenas. La prueba de ajuste de modales simula áreas seguras de 16∶9 a 20∶9.
- Pasaron las 4 pruebas de Phase5PauseAuditTests y 2 pruebas de Phase5BCloudCoopTests sobre pausa en cooperativo y exclusividad de modales.
- En ejecución se comprobaron los destinos de los toques y el cambio de lado. El grupo táctil pasó de opacidad 0,9 a 0 y dejó de recibir toques durante los modales. Al reanudar se recuperaron la opacidad y la entrada.
- En Exploración se activó la esquiva y se abrió la mesa desde Libro I. La pantalla de muerte resistió Atrás, el fondo y otro panel. La cuenta atrás devolvió al jugador al Pueblo con tiempo normal.
- Se restauraron el archivo de guardado y su copia .bak. Ambos SHA-256 coinciden con el respaldo. Se restauraron las preferencias y el formato original de la vista de juego.

## Referencias técnicas consultadas

Guías de Unity CLI y Pipeline — integration-advanced.md, common-workflows.md, playmode-verification-loop.md, scripts.md, scenes.md, runtime.md, capture.md, build-and-compilation.md, editor-lifecycle-and-observability.md y gameobjects-and-components.md.

Guías de UI — ugui-skill.md, ui-visual-design.md, UICanvas.md, script-CanvasScaler.md, UIBasicLayout.md, class-RectTransform.md, UIAutoLayout.md, script-Slider.md, script-Button.md, EventSystem.md, InputModules.md, script-GraphicRaycaster.md y TextMeshPro/index.md.

## Archivos modificados respecto al respaldo inicial

- `Assets/_Project/Scripts/Combat/GameFeelManager.cs`
- `Assets/_Project/Scripts/Player/PlayerStats.cs`
- `Assets/_Project/Scripts/Player/StatusEffectHandler.cs`
- `Assets/_Project/Scripts/Quests/NPCInteractable.cs`
- `Assets/_Project/Scripts/UI/CloudSyncStatusUI.cs`
- `Assets/_Project/Scripts/UI/CombinationUI.cs`
- `Assets/_Project/Scripts/UI/DeathPanelUI.cs`
- `Assets/_Project/Scripts/UI/HotbarUI.cs`
- `Assets/_Project/Scripts/UI/HUDController.cs`
- `Assets/_Project/Scripts/UI/InteractWorldIndicator.cs`
- `Assets/_Project/Scripts/UI/InventoryUI.cs`
- `Assets/_Project/Scripts/UI/MainMenuUI.cs`
- `Assets/_Project/Scripts/UI/MinimapHUD.cs`
- `Assets/_Project/Scripts/UI/PauseMenuUI.cs`
- `Assets/_Project/Scripts/UI/PetQuickSwitcherUI.cs`
- `Assets/_Project/Scripts/UI/QuestTrackerHUD.cs`
- `Assets/_Project/Scripts/UI/SmeltingUI.cs`
- `Assets/_Project/Scripts/UI/StorageUI.cs`
- `Assets/_Project/Scripts/UI/SurvivalResultsUI.cs`
- `Assets/_Project/Scripts/UI/TouchControls.cs`
- `Assets/_Project/Scripts/UI/UIAccessibilitySettings.cs`
- `Assets/_Project/Scripts/UI/UIModalManager.cs`
- `Assets/_Project/Scripts/UI/UIStyleToolkit.cs`
- `Assets/_Project/Scripts/World/InteractableStation.cs`
- `Assets/_Project/Tests/EditMode/Phase6MobileUiValidationTests.cs`
- `Assets/_Project/Scenes/01_MainMenu.unity`
- `Assets/_Project/Scenes/02_TownHub.unity`
- `Assets/_Project/Scenes/03_Exploration.unity`
- `Assets/_Project/Scenes/04_Arena.unity`
- `Assets/_Project/Scenes/05_Survival.unity`
