# Revisión independiente de acumulación y exportación

> Informe histórico de v1.1.0 con TOP 10. Desde v1.1.1 se utiliza TOP 30; consulta [TOP30-VALIDATION.md](TOP30-VALIDATION.md).

**Proyecto: Francisco Reyes (franj05)**

**Revisor:** Evidence Collector. Fecha: 13 de diciembre de 2026.

## Alcance

Se revisan agrupación por ruta de ejecutable, un Top 10 por bajada acumulada con desempate por subida, inicio y cierre de acumulación con `A`/`S`, cambio de vista con `V`, pausa de presentación con `P`, exportación UTF-8 y aprovechamiento del espacio real de terminal en el modo denso.

La captura ETW y la acumulación son estados distintos: detener o exportar un intervalo acumulado no debe detener la captura. Un reporte cerrado debe conservar sus datos aunque lleguen muestras posteriores.

## Entorno y límites

- Aplicación de consola Windows, SDK .NET `10.0.401`.
- La comprobación de permisos de esta sesión devuelve `Administrator=False`.
- No se ejecuta elevación/UAC desde esta revisión. La demostración permite comprobar controles e interfaz; las pruebas deterministas permiten verificar contabilidad y snapshots. Ninguna sustituye transferencias ETW reales elevadas.
- La evidencia visual de error original es la captura aportada por el usuario. No se atribuyen capturas de navegador o Playwright a este producto de consola.

## Pruebas ejecutadas

```powershell
dotnet test RevisaNET.sln -c Release --nologo
dotnet test tests/RevisaNET.Tests/RevisaNET.Tests.csproj -c Release --nologo --filter 'FullyQualifiedName~DenseRendererTests|FullyQualifiedName~TextReportExporterTests'
```

Resultado independiente final de la solución: **132 pruebas correctas, 0 fallidas y 1 omitida**, 133 en total. La omitida exige Windows con Administrador para iniciar y detener sesiones ETW reales. El subconjunto de exportación y presentación tiene **26 pruebas correctas**: 9 de exportación y 17 de distribución.

Cobertura comprobada por pruebas, sin inferir resultados de tráfico real:

- Bytes enteros exactos por muestra, incluido `9007199254740993`, sin convertir esos valores a `double` en el acumulado ni en las columnas exportadas.
- Agrupación por ruta completa de ejecutable con varios PID, distinción de instancias por fecha de inicio y tratamiento conservador de procesos protegidos sin ruta disponible.
- Una tabla Top 10 ordenada por bajada y desempate por subida; el TXT contiene ese Top 10 y una segunda sección con **todas** las aplicaciones, incluidas las que no aparecen en pantalla.
- Exportación de 35 aplicaciones con nombres Unicode largos, filtro por PID para el reporte actual, ausencia de ANSI, UTF-8 con BOM y negativa a sobrescribir un archivo existente.
- Exportación cancelada sin archivos finales parciales ni temporales restantes, para reportes actuales y acumulados.
- Resúmenes inmutables: lecturas simultáneas con 2.000 adiciones y 2.000 snapshots conservan las sumas; un informe detenido permanece intacto al iniciar otro intervalo.
- Contrato del muestreador: START excluye el intervalo anterior, STOP incluye el intervalo final una sola vez, las muestras continúan mientras se lee el reporte, el cierre libera el trabajador y los fallos de captura llegan al llamador.
- Presentación en español e inglés a **80×24, 120×40, 160×45 y 200×60**: primera fila y estadísticas dentro de la altura, líneas dentro del ancho, más de 10 procesos visibles en ventanas altas y exactamente 10 filas en el Top 10. La última página declara el número real de filas mostradas.

## Interacción de terminal observada

Se usaron copias aisladas del resultado Release dentro de `artifacts/qa-runtime-*` para no bloquear la compilación compartida. Son ejecuciones en pseudoterminal de 80×24; no se presentan como capturas de pantalla físicas ni como medición ETW elevada.

1. **A / V / S:** se abrió Demostración desde el menú, `A` comenzó el acumulado, `V` alternó con la vista actual y `S` detuvo el intervalo y ofreció exportar sin cerrar el monitoreo.
2. **Reporte cerrado y captura independiente:** el reporte fijó duración `00:00:20.0653638`, bajada `62,37 MB` y subida `20,87 MB`. Tras dejar abierto el diálogo de guardado y regresar, la sesión actual mostraba **54 segundos**, `170,07 MB` de bajada y `57,08 MB` de subida. Al volver con `V`, el reporte detenido conservaba exactamente los 20,065 segundos y sus totales originales.
3. **TXT acumulado real:** se guardó `artifacts/qa-runtime-7b4f34cb1594457b9b8d58454e12eb7b/accumulated-evidence.txt`. Contiene periodo, aviso de demostración, Top 10, sección completa de aplicaciones y columnas de bytes exactos. Este archivo es evidencia local de la sesión de QA y no está versionado.
4. **P antes de la primera muestra:** después de la corrección, pulsar `P` inmediatamente al entrar ya muestra la primera muestra con VISTA CONGELADA; no queda la pantalla vacía. Los PID aparecen en la misma fila del modo denso y las estadísticas permanecen visibles.
5. **Cancelación interactiva:** se pulsó Ctrl+C durante el prompt de ruta del TXT; el menú reapareció en menos de un segundo sin necesidad de responder al prompt. No se afirmó salida 0 de esa ejecución: el contenedor PowerShell de la pseudoterminal devolvió 1 al salir después del Ctrl+C, sin mensaje de error de la aplicación. El flujo normal sin Ctrl+C terminó con código 0.
6. **Exportación desde menú en inglés:** después de cambiar a English, Export process list to text ofreció el acumulado cerrado o la última muestra. La segunda opción guardó `current-evidence-en.txt` en el directorio aislado con cabeceras inglesas, 4 procesos y 4 conexiones. Los nombres capturados previamente conservan el idioma de esa muestra, como datos históricos.

## Hallazgos corregidos durante esta revisión

| Hallazgo | Evidencia anterior | Corrección y revalidación |
| --- | --- | --- |
| El TXT cancelado dejaba un archivo parcial. | Las dos pruebas de cancelación fallaban con `File.Exists(path) == true`. | Escritura en temporal y publicación sin sobrescritura; ambas pruebas pasan y no quedan residuos. |
| La vista densa excedía la terminal de 80×24. | Prueba con 100 listeners produjo **30 líneas**; las etiquetas y los PID se envolvían. | Columnas sin wrapping y padding ajustado; pruebas de tamaños e idiomas pasan y la terminal real muestra una fila por proceso. |
| La última página decía mostrar más filas de las reales. | El contador usaba el tamaño de página incluso en la página parcial. | El contador resta el desplazamiento; la prueba de la última página pasa. |
| Pausar antes de la primera muestra dejaba la pantalla vacía. | Pseudoterminal sin salida durante más de 10 segundos; `frozen` permanecía nulo. | Se conserva la primera muestra aunque la vista esté pausada; el reintento muestra VISTA CONGELADA y el listado. |

También se sustituyeron los prompts y la espera posteriores a exportar por operaciones cancelables; Ctrl+C en el prompt de ruta se comprobó en la nueva ejecución.

## Límites y evaluación

La lógica y los flujos aquí descritos están verificados por las pruebas y transcripciones anteriores. **La captura ETW real no está certificada por esta revisión:** sigue pendiente ejecutar la prueba elevada y comparar transferencias controladas por proceso.

La fuente de consola clásica es una opción voluntaria y se restaura al salir; se revisó su implementación, pero no se probó el cambio físico de fuente en todos los hosts ni en varios monitores. No se generalizan los resultados de 80×24 a monitores físicos distintos.

La memoria almacena resúmenes por aplicación e identificadores de instancias, no cada paquete ni un historial de todas las muestras. Puede crecer con el número de aplicaciones e instancias distintas observadas. Si no se puede obtener ruta ni fecha de inicio, la reutilización del mismo PID con el mismo nombre no puede distinguirse con certeza; el fallback evita unir PID diferentes únicamente por nombre. No se afirma una prueba de carga de duración ilimitada.
