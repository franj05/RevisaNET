# Verificación de listas locales

**Proyecto: Francisco Reyes (franj05)**

La solución Release supera **66 pruebas**, sin errores ni omisiones. Las pruebas de la antigua API se retiraron y se sustituyeron por pruebas de evaluación local y actualización.

Comprobaciones:

- IP exacta, límites inclusivos de rangos CIDR IPv4 e IPv6, prefijos /0, /32 y /128 y direcciones IPv4 mapeadas.
- La clasificación local tiene prioridad sobre las listas: privadas y loopback no se marcan como peligrosas. La ausencia de coincidencia no implica seguridad.
- Los archivos reales proporcionados se copian a la salida y se cargan correctamente.
- Fuentes ausentes o inválidas generan advertencia y permiten consultar la fuente restante.
- Datos vacíos, HTML, prefijos inválidos y respuestas HTTP fallidas no reemplazan los archivos anteriores.
- La cancelación permite una actualización posterior; los temporales se limpian.
- El renderer real muestra IP PELIGROSA y la fuente de coincidencia sin API ni DNS.

Se probó la opción de actualización en el menú de una terminal real: descargó y validó las dos URL indicadas, con 4.619 entradas FireHOL y 17.816 IPsum/stamparm en esa ejecución. La aplicación volvió al menú y salió correctamente. La actualización se realizó en la carpeta `list` de la salida de compilación, sin modificar los archivos originales de `src/RevisaNET/list`.

La publicación incluye ambos archivos. La captura ETW elevada sigue fuera de esta verificación; los cambios de evaluación se prueban directamente y mediante el inventario real, sin privilegios de Administrador.
