# Revisión de interfaz y navegación

**Proyecto: Francisco Reyes (franj05)**

Fecha: 12 de diciembre de 2026. Diseño e implementación coordinados con UI Designer y UX Architect.

## Cambios

- El arranque sin argumentos abre un menú interno con monitoreo, demostración, inventario, explorador de procesos, ajustes y ayuda.
- Los ajustes de DNS y duración están disponibles dentro de la aplicación. Todos los procesos están accesibles por páginas. La antigua configuración de API fue sustituida por actualización manual de listas locales.
- La presentación se adapta al ancho y alto de la terminal. Las listas largas se recorren por páginas sin perder el resumen al pie.
- Las estadísticas globales siguen al listado: velocidades actuales, bytes acumulados, tiempo observado, procesos, TCP/UDP, conexiones establecidas y puertos en escucha.
- Cada muestra conserva su intervalo real. Los acumulados suman velocidad por ese intervalo una sola vez, independientemente de los refrescos o filtros de pantalla.
- La pausa congela la vista, con indicador explícito; la captura y los acumulados continúan. Volver al menú cierra la sesión de captura y otra sesión comienza con acumulados nuevos.

## Verificación

Resultado final: **52 pruebas correctas, ninguna fallida ni omitida en Release**. Publicación Windows x64 completada; demostración publicada con estadísticas y consulta real del inventario verificadas.

Las pruebas automatizadas cubren intervalos variables y reinicio de acumulados, opciones válidas e inválidas, datos del resumen y su posición después del listado, texto literal, alertas de demostración y terminales de 80, 120 y 160 columnas con 24 líneas.

Se probó además una terminal interactiva real de 80×24: arranque sin argumentos, selección con flechas y Enter, demostración, pausa visible, regreso directo al menú, cambio de duración desde Ajustes y salida limpia. La primera prueba detectó recorte del mayor consumidor; se corrigió reduciendo el resumen y limitando filas según altura, y se repitió la comprobación.

Con entrada/salida redirigida y sin argumentos, la app termina con instrucciones sin bloquearse en un prompt. Los argumentos anteriores se mantienen para automatización.

Comandos de comprobación y publicación:

```powershell
dotnet test RevisaNET.sln -c Release
.\scripts\Compilar.ps1
```

La captura ETW real sigue pendiente de validación con permisos de Administrador; esta revisión usa demostración, pruebas de lógica y el inventario real de puertos. No sustituye esa comprobación elevada.
