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

También puedes abrir `artifacts\win-x64-v1.1.1\RevisaNET.exe` directamente. **No necesitas argumentos: las funciones se eligen en el menú.** El ejecutable solicita permisos de Administrador para la captura ETW.

Para incluir el runtime, compila con `.\scripts\Compilar.ps1 -Autocontenido`.

Para usar el menú sin elevación (demostración e inventario de procesos accesibles), desde una terminal:

```powershell
dotnet .\artifacts\win-x64-v1.1.1\RevisaNET.dll
```

El menú requiere terminal interactiva. Con entrada o salida redirigida, la app muestra instrucciones y termina sin esperar respuestas.

## Menú y controles

- **Monitorear consumo:** captura TCP/UDP por proceso; si faltan permisos, permite volver al menú.
- **Demostración:** procesos, destinos y alertas ficticios, sin consultar internet.
- **Puertos y conexiones:** inventario TCP/UDP IPv4/IPv6, incluidos puertos abiertos y estados.
- **Explorar proceso:** conexiones de un PID, módulos accesibles y servicios alojados.
- **Ajustes:** DNS, duración, perfil Denso/Legible y fuente en consola clásica. Todos los procesos están accesibles por páginas.
- **Exportar listado a texto:** última muestra o último acumulado detenido, sin recortes por pantalla.
- **Actualizar listas de IP peligrosas:** muestra carpeta, entradas y fecha de cada archivo y permite descargar las cinco fuentes.
- **Ayuda:** interpretación de datos y controles.
- **Idioma / Language:** permite elegir Español o English para toda la interfaz.
- **Acerca de / About:** versión de la aplicación, información del autor Francisco Reyes (franj05), usuario de GitHub `franj05`, enlaces al perfil y repositorio y licencia MIT con enlace al texto completo. Los vínculos se pueden abrir en terminales que admitan hipervínculos; las URL también se muestran completas.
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

Por defecto se ocultan `TIME_WAIT` y `UDP_ABIERTO` sin tr?fico durante la muestra actual. **Ajustes** o `--show-idle` permiten mostrarlos. El inventario conserva el listado completo internamente y aplica el mismo filtro visual; `--show-idle` permite consultar todos los sockets. Este filtro no modifica los totales de la sesi?n. El TXT conserva los PID de las conexiones y utiliza las opciones de la vista exportada. Para revisar tambi?n las alertas de conexiones inactivas, activa `--show-idle`.

Las IPs sospechosas se destacan en rojo. Cuando un proceso tiene varias conexiones, una sospechosa tiene prioridad para que su alerta sea visible. El explorador permite consultar las demás conexiones.

## Listas locales y actualización

La evaluación de destinos es completamente local: no necesita claves ni consulta APIs de reputación. Carga `list/firehol.txt`, `list/stamparm.txt`, `list/emergingthreats.txt`, `list/blocklistde.txt` y `list/bogons-ipv6.txt` al comenzar la sesión. Los archivos de `src/RevisaNET/list` se copian al compilar y publicar; la aplicación usa la carpeta `list` junto a su ejecutable, cuya ruta muestra el menú.

- **IP PELIGROSA** en rojo: destino no local que coincide con una IP o rango CIDR de las listas. El detalle muestra la fuente.
- **Red local:** loopback, direcciones privadas, enlace local, tráfico multicast local y direcciones asignadas al equipo. No se resaltan como peligrosas aunque FireHOL las incluya.
- **No incluida en listas / No listada:** no se encontró coincidencia; no garantiza seguridad.
- **Listas incompletas: sin verificar:** falta un archivo o no es válido. Las coincidencias de la otra lista siguen marcándose, y se muestra una advertencia.

En el menú elige **Actualizar listas de IP peligrosas → Descargar y actualizar**. Descarga únicamente estas fuentes completas:

- [FireHOL level 1](https://raw.githubusercontent.com/firehol/blocklist-ipsets/master/firehol_level1.netset).
- [IPsum completo, stamparm](https://raw.githubusercontent.com/stamparm/ipsum/master/ipsum.txt).
- [Emerging Threats](https://rules.emergingthreats.net/blockrules/compromised-ips.txt).
- [Blocklist.de](https://lists.blocklist.de/lists/all.txt).
- [Team Cymru IPv6 Fullbogons](https://www.team-cymru.org/Services/Bogons/fullbogons-ipv6.txt).

Cada descarga tiene un límite de 10 MB y tiempo de espera de 30 segundos. Se validan las IPs y prefijos, ignorando comentarios y líneas vacías; se rechaza una descarga vacía o con entradas inválidas. El archivo anterior se reemplaza solo después de validar y guardar el nuevo en un temporal. Si una fuente falla se conserva su archivo anterior; la otra puede actualizarse. Ctrl+C cancela. Los nuevos datos se aplican al siguiente monitoreo o inventario sin recompilar. No hay descargas automáticas al abrir o consultar destinos.

Las listas pueden editarse manualmente: una IP o red CIDR IPv4/IPv6 por línea. La búsqueda usa un índice en memoria sin recorrer los archivos en cada refresco. La clasificación local tiene prioridad sobre FireHOL. `198.162.1.4` no es una dirección privada RFC1918: solo se considera local si está asignada al equipo; no se excluye todo su rango público.

La fuente completa de IPsum contiene una direcci?n y una puntuaci?n por l?nea: se aceptan todas sus puntuaciones positivas, por lo que la cobertura y sensibilidad aumentan frente al anterior nivel 3. El formato admite listas mixtas IPv4/IPv6, rangos CIDR y comentarios `#` o `;` (incluido el formato de DROPv6, sin descargar Spamhaus autom?ticamente). Una fuente puede contener solo IPv4; el soporte IPv6 depende de los datos que publique.

Bogons identifica espacio reservado o no asignado, no confirma malware. Una coincidencia se presenta con su fuente. Los destinos `::1`, `fe80::/10` y `fc00::/7` se clasifican como **Red local** antes de evaluar listas. Al analizar un endpoint textual se retiran corchetes, puerto y Scope ID para la comparaci?n; las direcciones nativas conservan el Scope ID necesario para identificar interfaces en la captura.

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
dotnet .\artifacts\win-x64-v1.1.1\RevisaNET.dll --demo --once
```

## Acumulación por aplicación y TOP N

Dentro de **Monitorear consumo** pulsa **A** para iniciar una acumulación nueva. **V** alterna entre la lista instantánea y el acumulado. Todos los procesos con la misma ruta de ejecutable se suman; aplicaciones de rutas diferentes se mantienen separadas. Si no puede identificarse el ejecutable, el proceso se conserva por separado. Las aplicaciones cerradas siguen figurando con los bytes que consumieron.

En **Ajustes > Procesos en acumulación** puedes elegir cualquier cantidad entera mayor que cero. Se aplica a las siguientes sesiones y al TOP del TXT exportado; el informe completo conserva todas las aplicaciones.

El TOP N se ordena por **bajada acumulada**, después por **subida**. Muestra descargado, subido, total, porcentaje de todos los bytes observados y cantidad de instancias de proceso vistas. Se conservan todas las aplicaciones aunque solo se presenten las primeras N elegidas en Ajustes (30 por defecto). El conteo usa bytes exactos por intervalo, sin redondear velocidades.

La columna de consumo combina una barra visual y su porcentaje numérico tanto en monitoreo instantáneo como acumulado. Si el TOP N no cabe en la ventana, usa **N/B** para recorrer sus páginas sin perder los totales al pie; la posición del ranking continúa entre páginas.

**S (STOP)** congela el informe y ofrece exportarlo a TXT; el muestreo en segundo plano continúa. Después se vuelve a la vista instantánea. El archivo contiene el TOP N y la lista completa, bytes exactos, período y advertencias, sin abreviaciones ni sobrescritura. También está disponible desde **Exportar listado a texto**. Los archivos se proponen en `Documentos/RevisaNET/exports` y puedes cambiar la ruta.

**P** congela solo la pantalla; la acumulación activa sigue contando. Volver al menú o terminar el monitoreo detiene la acumulación y conserva el último informe durante esa ejecución. Una nueva acumulación empieza en cero; no hay historial automático entre arranques. La demostración permite probar los controles y etiqueta sus datos como ficticios.

## Pantallas 1080p/1440p y perfiles visuales

El perfil predeterminado **Denso** utiliza las filas y columnas reales de la ventana: ya no limita el listado instantáneo a seis o diez procesos. Maximiza la consola para mostrar más información. El TOP N acumulado usa la cantidad elegida en Ajustes. Si faltan filas en otras vistas se utiliza paginación.

En **Ajustes** puedes elegir **Legible** o ajustar la fuente clásica a 16, 20 o 24. Legible intenta aplicar tamaño 20 en la consola clásica; Denso conserva/restaura la fuente original. Los cambios de fuente se restauran al salir normalmente. Windows Terminal controla su propia fuente: usa Ctrl+rueda del ratón o Ajustes → Perfil → Apariencia → Tamaño de fuente. La aplicación no modifica configuraciones globales de Terminal.

## Alcance de la medición

ETW proporciona bytes y PID, sin guardar PCAP ni inspeccionar contenido. HTTP/HTTPS/QUIC se infieren por puerto. Las DLL se enumeran como contexto sin atribuirles bytes propios. La vista instant?nea agrupa los nombres de ejecutable por defecto; la vista por PID conserva subprocesos e instancias de svchost individuales.

Los totales incluyen red local y bucle local y no equivalen necesariamente al tráfico facturado o a los contadores físicos. VPN, proxies, retransmisiones y offloading pueden cambiar la atribución. El inventario puede ir por detrás de conexiones breves. Las pérdidas ETW generan advertencias. La captura real requiere validación elevada; el entorno usado para las pruebas no dispone de esa elevación.

Referencias: [TraceEvent](https://github.com/microsoft/perfview/blob/main/documentation/TraceEvent/TraceEventProgrammersGuide.md), [tablas TCP](https://learn.microsoft.com/en-us/windows/win32/api/iphlpapi/nf-iphlpapi-getextendedtcptable) y [tablas UDP](https://learn.microsoft.com/en-us/windows/win32/api/iphlpapi/nf-iphlpapi-getextendedudptable).

---

# RevisaNET — English

**Author and maintainer: Francisco Reyes (franj05)**

Copyright (c) 2026 Francisco Reyes (franj05) · [MIT License](LICENSE)

A Windows console application that shows which programs download and upload the most data, with updates every second, an internal menu, and session statistics.

## Opening the application

You need Windows 10/11 and the .NET 8 SDK or later to build the application. The standard published version requires the .NET 8 runtime. No additional drivers are installed.

```powershell
.\scripts\Compilar.ps1
.\scripts\Iniciar.ps1
```

You can also open `artifacts\win-x64-v1.1.1\RevisaNET.exe` directly. **No command-line arguments are required: choose the functions from the menu.** The executable requests Administrator privileges for ETW capture.

To include the runtime, build with `.\scripts\Compilar.ps1 -Autocontenido`.

To use the menu without elevation for demonstration mode and the inventory of accessible processes, run this command in a terminal:

```powershell
dotnet .\artifacts\win-x64-v1.1.1\RevisaNET.dll
```

The menu requires an interactive terminal. When input or output is redirected, the application displays instructions and exits without waiting for a response.

## Menu and controls

- **Monitor real-time usage:** captures TCP/UDP traffic per process; if permissions are missing, you can return to the menu.
- **Try demonstration data:** uses fictional processes, destinations, and alerts without accessing the internet.
- **View connections and ports:** lists TCP/UDP IPv4/IPv6 sockets, including open ports and connection states.
- **Explore a process:** shows connections for a PID, accessible modules, and hosted services.
- **Settings:** controls DNS, monitoring duration, Dense/Readable layout and classic-console font. All processes are accessible through pagination.
- **Export process list to text:** saves the latest sample or stopped accumulation without screen clipping.
- **Update dangerous IP lists:** displays each file's directory, entry count, and date, and lets you download all five sources.
- **Help:** explains the displayed information and controls.
- **Idioma / Language:** lets you choose Español or English for the entire interface.
- **About:** displays the application version, author Francisco Reyes (franj05), GitHub username `franj05`, profile and repository links, and the MIT license with a link to its full text. Links can be opened in terminals that support hyperlinks; the full URLs are also displayed.
- **Exit:** closes the application.

Author information appears in **About**, keeping monitoring, inventory, and settings headers focused on their functions. Attribution notices in source code, the license, and metadata are retained.

## Spanish and English

The application starts in Spanish. Under **Idioma / Language**, choose **Español** or **English**: menus and subsequent screens switch immediately without restarting. The selection lasts until the application closes; the next launch starts in Spanish again.

Translation files are located at:

- `src/RevisaNET/locales/es.json`: Spanish interface.
- `src/RevisaNET/locales/en.json`: English interface.

They are copied to the `locales` directory next to the executable when building and publishing. To adjust a translation, preserve the keys and parameters such as `{0}` and `{1}` in both files. Spanish is used as a fallback when an English translation is missing. Spectre tags such as `[bold]` and `[/]` control formatting and must remain balanced.

Actual process names, IP addresses, ports, paths, protocols, and original system messages retain their values; RevisaNET's own interface text is translated. Demonstration names and alerts are also available in both languages.

During monitoring, **M** or **Q** returns to the menu and stops the session; **P** freezes or resumes the display. Capture and accumulated totals continue while the display is frozen. A new session resets the totals. **Ctrl+C** cancels the operation and releases its ETW session.

The layout adapts to the terminal's width and height; narrow windows use a compact layout. Browse long lists with **N** for the next page and **B** for the previous page, while keeping statistics at the bottom.

## Process list and statistics

Executables are grouped by name (case-insensitive), adding traffic from their PIDs. Rows are sorted first by **Download**, then by **Upload**. Use **Settings** or `--by-pid` for individual PIDs, and `--details <PID>` for connection details. The usage bar represents the process's share of all observed computer traffic during the sample, including local network traffic: `(process download + process upload) / (total download + total upload)`. It does not represent a percentage of your internet plan's capacity.

Below the list, the application shows current total transfer rates, accumulated downloaded and uploaded data, observed duration, processes, and connections, with TCP/UDP and connection-state breakdowns. Totals use the actual duration of each sample. Statistics cover the entire observed computer, even when the list shows only some processes or a single PID.

Connections include inventory sockets and observed flows: not all are established connections. UDP does not have an ESTABLISHED state; its destination becomes known when a datagram is observed. A connection that closes between samples may appear as observed traffic.

Idle `TIME_WAIT` and `UDP_ABIERTO` connections are hidden by default when they have no traffic in the current sample. Use **Settings** or `--show-idle` to display them. Port inventory retains all sockets internally and applies the same display filter; `--show-idle` shows every socket. Session totals are unaffected. Text reports retain connection PIDs and use the exported view options. Enable `--show-idle` to review alerts on idle connections too.

Suspicious IPs are highlighted in red. When a process has multiple connections, a suspicious connection takes priority so its alert remains visible. Use the process explorer to inspect its other connections.

## Local lists and updates

Destination assessment is entirely local: no keys or reputation API requests are required. The application loads `list/firehol.txt`, `list/stamparm.txt`, `list/emergingthreats.txt`, `list/blocklistde.txt` and `list/bogons-ipv6.txt` when a session starts. Files from `src/RevisaNET/list` are copied when building and publishing; the application uses the `list` directory next to its executable, whose path is shown in the menu.

- **DANGEROUS IP** in red: a non-local destination matching an IP or CIDR range in either file. The detailed view identifies the source.
- **Local network:** loopback, private, link-local, local multicast and addresses assigned to this computer are not flagged even when FireHOL contains them.
- **Not included in lists / Not listed:** no match was found; this does not guarantee safety.
- **Incomplete lists: unverified:** a file is missing or invalid. Matches from the other list are still flagged, and a warning is displayed.

From the menu, choose **Update dangerous IP lists → Download and update**. Only these complete sources are downloaded:

- [FireHOL level 1](https://raw.githubusercontent.com/firehol/blocklist-ipsets/master/firehol_level1.netset).
- [Full IPsum feed, stamparm](https://raw.githubusercontent.com/stamparm/ipsum/master/ipsum.txt).
- [Emerging Threats](https://rules.emergingthreats.net/blockrules/compromised-ips.txt).
- [Blocklist.de](https://lists.blocklist.de/lists/all.txt).
- [Team Cymru IPv6 Fullbogons](https://www.team-cymru.org/Services/Bogons/fullbogons-ipv6.txt).

Each download is limited to 10 MB with a 30-second timeout. IPs and prefixes are validated, ignoring comments and blank lines; empty downloads or those containing invalid entries are rejected. The previous file is replaced only after the new one has been validated and saved to a temporary file. If one source fails, its previous file is retained; the other source may still be updated. Ctrl+C cancels the operation. Updated data is used by the next monitoring or inventory session without rebuilding. No automatic downloads occur when opening the application or checking destinations.

Lists can be edited manually: one IP address or IPv4/IPv6 CIDR network per line. Lookups use an in-memory index rather than scanning the files on every refresh. Local classification takes precedence over FireHOL. `198.162.1.4` is not an RFC1918 private address: it is considered local only when assigned to this computer; its entire public range is not excluded.

The full IPsum feed includes an address and positive score per row; all scores are accepted, increasing coverage and sensitivity compared with the previous level 3 feed. Mixed IPv4/IPv6, CIDR, and `#` or `;` comments are supported, including DROPv6 syntax without automatically downloading Spamhaus. IPv6 coverage depends on what each source publishes. Bogons denotes reserved or unallocated space and does not confirm malware. Local IPv6 destinations (`::1`, `fe80::/10`, `fc00::/7`) take precedence over matches. Text endpoint normalization removes brackets, port and scope for matching while native capture addresses retain interface scope.

Reverse DNS remains optional and asynchronous and is used only to display names; it does not determine whether an IP is dangerous. It can be disabled in Settings. No destination IPs are sent to reputation services. Demonstration mode retains fictional alerts clearly labeled as simulated.

## Development and project structure

See [CONTRIBUTING.MD](CONTRIBUTING.MD) to prepare and submit improvements through a pull request. Contributions are incorporated under the project's MIT license.

Preserve attribution to **Francisco Reyes (franj05)** and license notices when redistributing the code. Contributors may add their own credit without removing the original attribution.

RevisaNET's original code is distributed under the [MIT license](LICENSE). Dependencies and external lists retain their own authors and terms; see [THIRD_PARTY_NOTICES.MD](THIRD_PARTY_NOTICES.MD).

`src/RevisaNET/` contains the menu, rendering, models, and services. `tests/RevisaNET.Tests/` contains tests, `scripts/` handles publishing and launching, and `docs/` contains architecture decisions. `QA.md` documents the original independent review.

Project creation commands and packages with pinned versions:

```powershell
dotnet new sln -n RevisaNET --format sln
dotnet new console -n RevisaNET -o src/RevisaNET --framework net8.0
dotnet sln RevisaNET.sln add src/RevisaNET/RevisaNET.csproj
dotnet add src/RevisaNET/RevisaNET.csproj package Spectre.Console --version 0.57.2
dotnet add src/RevisaNET/RevisaNET.csproj package Microsoft.Diagnostics.Tracing.TraceEvent --version 4.0.2
```

With SDK 8, omit `--format sln`. The final project uses `net8.0-windows` and `ApplicationManifest`.

```powershell
dotnet build -c Release
dotnet test -c Release
```

The previous command-line arguments remain available for automation and testing (`--help`); normal operation uses the menu. To test without interaction or elevation:

```powershell
dotnet .\artifacts\win-x64-v1.1.1\RevisaNET.dll --demo --once
```

## Application accumulation and TOP N

Inside **Monitor real-time usage**, press **A** to start a new accumulation. **V** switches between current traffic and accumulated totals. Processes sharing the same executable path are grouped together; different paths remain separate. Processes whose executable cannot be identified remain separate. Applications that exit retain their observed byte totals.

In **Settings > Processes in accumulation**, choose any positive integer. It applies to subsequent sessions and the exported TXT ranking; the full report retains every application.

The TOP N is sorted by **accumulated download**, then **upload**. It shows downloaded, uploaded and total data, the share of all observed bytes, and the number of process instances observed. All applications are retained even though only the first N selected in Settings are displayed (30 by default). Counting uses exact interval bytes, not rounded transfer rates.

The usage column combines a visual bar and its numeric percentage in both current and accumulated monitoring. If the TOP N does not fit in the window, use **N/B** to browse its pages while keeping totals at the bottom; ranking positions continue across pages.

**S (STOP)** freezes the report and offers TXT export while background sampling continues. The interface then returns to current traffic. The file contains the TOP N and the complete application list, exact bytes, period and warnings without truncation or overwriting existing files. It is also available from **Export process list to text**. The suggested directory is `Documents/RevisaNET/exports`; you may choose another path.

**P** freezes only the display; active accumulation continues. Returning to the menu or ending monitoring stops accumulation and keeps the latest report for the current run. Each new accumulation starts from zero; no history is automatically persisted between launches. Demonstration mode supports these controls and clearly marks its data as fictional.

## 1080p/1440p displays and layout profiles

The default **Dense** profile uses the window's actual rows and columns instead of limiting the current process list to six or ten entries. Maximize the console to show more information. The accumulated TOP N uses the number selected in Settings. Other views use pagination when needed.

In **Settings**, select **Readable** or adjust the classic-console font to 16, 20 or 24. Readable attempts size 20 in the classic console; Dense retains/restores the original font. Font changes are restored on normal exit. Windows Terminal controls its own font: use Ctrl+mouse wheel or Settings → Profile → Appearance → Font size. The application does not change global Terminal settings.

## Measurement scope

ETW provides byte counts and PIDs without storing PCAP files or inspecting content. HTTP/HTTPS/QUIC are inferred from ports. DLLs are listed as context without attributing individual byte counts to them. The live view groups executable names by default; the PID view retains individual child processes and svchost instances.

Totals include local network and loopback traffic and do not necessarily match billed traffic or physical interface counters. VPNs, proxies, retransmissions, and offloading can affect attribution. The inventory may lag behind short-lived connections. Lost ETW events generate warnings. Actual capture requires validation with elevated privileges; the environment used for testing did not have that elevation.

References: [TraceEvent](https://github.com/microsoft/perfview/blob/main/documentation/TraceEvent/TraceEventProgrammersGuide.md), [TCP tables](https://learn.microsoft.com/en-us/windows/win32/api/iphlpapi/nf-iphlpapi-getextendedtcptable), and [UDP tables](https://learn.microsoft.com/en-us/windows/win32/api/iphlpapi/nf-iphlpapi-getextendedudptable).
