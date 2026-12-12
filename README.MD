# RevisaNET

**Autor y mantenedor: Francisco Reyes (franj05)**

Copyright (c) 2026 Francisco Reyes (franj05) · [Licencia MIT](LICENSE)

Consola para Windows que muestra qué programas descargan y suben más datos, con actualización cada segundo, menú interno y estadísticas de sesión.

## Abrir la aplicación

Necesitas Windows 10/11 y el SDK de .NET 8 o posterior para compilar. La publicación habitual necesita el runtime .NET 8. No instala controladores adicionales.

```powershell
.\scripts\Compilar.ps1
.\scripts\Iniciar.ps1
```

También puedes abrir `artifacts\win-x64\RevisaNET.exe` directamente. **No necesitas argumentos: las funciones se eligen en el menú.** El ejecutable solicita permisos de Administrador para la captura ETW.

Para incluir el runtime, compila con `.\scripts\Compilar.ps1 -Autocontenido`.

Para usar el menú sin elevación (demostración e inventario de procesos accesibles), desde una terminal:

```powershell
dotnet .\artifacts\win-x64\RevisaNET.dll
```

El menú requiere terminal interactiva. Con entrada o salida redirigida, la app muestra instrucciones y termina sin esperar respuestas.

## Menú y controles

- **Monitorear consumo:** captura TCP/UDP por proceso; si faltan permisos, permite volver al menú.
- **Demostración:** procesos, destinos y alertas ficticios, sin consultar internet.
- **Puertos y conexiones:** inventario TCP/UDP IPv4/IPv6, incluidos puertos abiertos y estados.
- **Explorar proceso:** conexiones de un PID, módulos accesibles y servicios alojados.
- **Ajustes:** DNS y duración del monitoreo. Todos los procesos están accesibles por páginas.
- **Actualizar listas de IP peligrosas:** muestra carpeta, entradas y fecha de cada archivo y permite descargar las dos fuentes.
- **Ayuda:** interpretación de datos y controles.
- **Idioma / Language:** permite elegir Español o English para toda la interfaz.
- **Acerca de / About:** información del autor, Francisco Reyes (franj05), usuario de GitHub `franj05` y enlace a su perfil.
- **Salir:** cierra la aplicación.

La autoría aparece dentro de **Acerca de**, sin ocupar los encabezados de monitoreo, inventario o ajustes. Los avisos de autoría del código, la licencia y los metadatos se conservan.

## Español e inglés

La aplicación inicia en español. En **Idioma / Language**, elige **Español** o **English**: los menús y las siguientes pantallas cambian al idioma elegido sin reiniciar. La selección dura hasta cerrar la aplicación; en el siguiente arranque vuelve a español.

Los archivos de traducción están en:

- `src/RevisaNET/locales/es.json`: interfaz en español.
- `src/RevisaNET/locales/en.json`: interfaz en inglés.

Se copian a la carpeta `locales` junto al ejecutable al compilar y publicar. Para ajustar una traducción, conserva las claves y los parámetros como `{0}` y `{1}` en ambos archivos. La aplicación usa el español como respaldo si falta una traducción en inglés. Las claves de Spectre, como `[bold]` y `[/]`, definen el formato y deben mantenerse balanceadas.

Los nombres reales de procesos, IPs, puertos, rutas, protocolos y mensajes originales del sistema conservan sus valores; los textos propios de RevisaNET se traducen. La demostración también tiene nombres y alertas en ambos idiomas.

Durante el monitoreo, **M** o **Q** vuelve al menú y detiene la sesión; **P** pausa/reanuda la pantalla. La captura y los acumulados continúan mientras la pantalla está pausada. Una nueva sesión reinicia los acumulados. **Ctrl+C** cancela la operación y libera su sesión ETW.

La presentación se adapta al ancho y alto de la terminal; las ventanas estrechas usan una distribución compacta. Las listas largas se recorren con **N** (página siguiente) y **B** (anterior), manteniendo las estadísticas al pie.

## Listado y estadísticas al pie

Los procesos se ordenan primero por **Bajada**, después por **Subida** y finalmente por PID. La barra representa la proporción del tráfico observado del equipo durante la muestra, incluida la red local: `(bajada del proceso + subida del proceso) / (bajada total + subida total)`. No es el porcentaje del plan contratado.

Después del listado aparecen velocidades totales actuales, datos acumulados bajados y enviados, tiempo observado, procesos y conexiones, con desglose TCP/UDP y estados. Los acumulados usan el intervalo real de cada muestra. Las estadísticas corresponden a todo el equipo observado aunque el listado muestre solo parte de los procesos o un PID.

Las conexiones incluyen sockets del inventario y flujos observados: no todas están establecidas. UDP no tiene estado ESTABLISHED; su destino se conoce al observar un datagrama. Una conexión cerrada entre muestras puede figurar como tráfico observado.

Las IPs sospechosas se destacan en rojo. Cuando un proceso tiene varias conexiones, una sospechosa tiene prioridad para que su alerta sea visible. El explorador permite consultar las demás conexiones.

## Listas locales y actualización

La evaluación de destinos es completamente local: no necesita claves ni consulta APIs de reputación. Carga `list/firehol.txt` y `list/stamparm.txt` al comenzar la sesión. Los archivos de `src/RevisaNET/list` se copian al compilar y publicar; la aplicación usa la carpeta `list` junto a su ejecutable, cuya ruta muestra el menú.

- **IP PELIGROSA** en rojo: coincidencia exacta o dentro de un rango CIDR de cualquiera de los archivos. El detalle muestra la fuente. Esta regla también se aplica a direcciones privadas o reservadas incluidas en las listas.
- **No incluida en listas / No listada:** no se encontró coincidencia; no garantiza seguridad.
- **Listas incompletas: sin verificar:** falta un archivo o no es válido. Las coincidencias de la otra lista siguen marcándose, y se muestra una advertencia.

En el menú elige **Actualizar listas de IP peligrosas → Descargar y actualizar**. Descarga únicamente estas fuentes completas:

- [FireHOL level 1](https://raw.githubusercontent.com/firehol/blocklist-ipsets/master/firehol_level1.netset).
- [IPsum nivel 3, stamparm](https://raw.githubusercontent.com/stamparm/ipsum/master/levels/3.txt).

Cada descarga tiene un límite de 10 MB y tiempo de espera de 30 segundos. Se validan las IPs y prefijos, ignorando comentarios y líneas vacías; se rechaza una descarga vacía o con entradas inválidas. El archivo anterior se reemplaza solo después de validar y guardar el nuevo en un temporal. Si una fuente falla se conserva su archivo anterior; la otra puede actualizarse. Ctrl+C cancela. Los nuevos datos se aplican al siguiente monitoreo o inventario sin recompilar. No hay descargas automáticas al abrir o consultar destinos.

Las listas pueden editarse manualmente: una IP o red CIDR IPv4/IPv6 por línea. La búsqueda usa un índice en memoria sin recorrer los archivos en cada refresco. FireHOL incluye rangos privados y reservados; por la regla de pertenencia solicitada, sus coincidencias también se señalan como peligrosas.

DNS inverso sigue siendo opcional, asíncrono y solo sirve para mostrar nombres; no decide si una IP es peligrosa. Se desactiva en Ajustes. Ninguna IP destino se envía a servicios de reputación. La demostración mantiene alertas ficticias identificadas como simuladas.

## Desarrollo y estructura

Consulta [CONTRIBUTING.MD](CONTRIBUTING.MD) para preparar y enviar mejoras mediante un pull request. Las contribuciones se incorporan bajo la licencia MIT del proyecto.

Conserva la atribución a **Francisco Reyes (franj05)** y los avisos de licencia al redistribuir el código. Los colaboradores pueden añadir su crédito sin eliminar la autoría original.

El código original de RevisaNET se distribuye bajo la [licencia MIT](LICENSE). Las dependencias y listas externas conservan sus autores y condiciones; consulta [THIRD_PARTY_NOTICES.MD](THIRD_PARTY_NOTICES.MD).

`src/RevisaNET/` contiene menú, presentación, modelos y servicios. `tests/RevisaNET.Tests/` contiene las pruebas, `scripts/` la publicación y apertura y `docs/` las decisiones de arquitectura. `QA.md` documenta la revisión independiente original.

Comandos de creación y paquetes con versiones fijadas:

```powershell
dotnet new sln -n RevisaNET --format sln
dotnet new console -n RevisaNET -o src/RevisaNET --framework net8.0
dotnet sln RevisaNET.sln add src/RevisaNET/RevisaNET.csproj
dotnet add src/RevisaNET/RevisaNET.csproj package Spectre.Console --version 0.57.2
dotnet add src/RevisaNET/RevisaNET.csproj package Microsoft.Diagnostics.Tracing.TraceEvent --version 4.0.2
```

Con SDK 8, omite `--format sln`. El proyecto final usa `net8.0-windows` y `ApplicationManifest`.

```powershell
dotnet build -c Release
dotnet test -c Release
```

Los argumentos anteriores se conservan para automatización y pruebas (`--help`); la experiencia habitual usa el menú. Prueba sin interacción ni elevación:

```powershell
dotnet .\artifacts\win-x64\RevisaNET.dll --demo --once
```

## Alcance de la medición

ETW proporciona bytes y PID, sin guardar PCAP ni inspeccionar contenido. HTTP/HTTPS/QUIC se infieren por puerto. Las DLL se enumeran como contexto sin atribuirles bytes propios. Los PID aparecen individualmente, incluidos subprocesos y svchost.

Los totales incluyen red local y bucle local y no equivalen necesariamente al tráfico facturado o a los contadores físicos. VPN, proxies, retransmisiones y offloading pueden cambiar la atribución. El inventario puede ir por detrás de conexiones breves. Las pérdidas ETW generan advertencias. La captura real requiere validación elevada; el entorno usado para las pruebas no dispone de esa elevación.

Referencias: [TraceEvent](https://github.com/microsoft/perfview/blob/main/documentation/TraceEvent/TraceEventProgrammersGuide.md), [tablas TCP](https://learn.microsoft.com/en-us/windows/win32/api/iphlpapi/nf-iphlpapi-getextendedtcptable) y [tablas UDP](https://learn.microsoft.com/en-us/windows/win32/api/iphlpapi/nf-iphlpapi-getextendedudptable).
