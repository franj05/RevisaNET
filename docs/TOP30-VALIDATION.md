# TOP 30 y barras de consumo — v1.1.1

**Proyecto: Francisco Reyes (franj05)**

Implementación y revisión de presentación coordinadas con UX Architect. El acumulado mantiene el orden por bajada y desempate por subida, muestra hasta 30 aplicaciones y conserva el resto para la sección completa del TXT.

- La paginación utiliza la altura y el ancho reales; N/B navega independientemente en el listado instantáneo o acumulado, los rangos continúan entre páginas y una nueva acumulación vuelve a la primera página.
- Monitoreo Denso y acumulado muestran barra visual cyan/gris y porcentaje numérico en la misma fila. El perfil Legible conserva su barra anterior.
- La exportación incluye TOP 30 y todas las aplicaciones sin ANSI, abreviaciones ni dependencia de la página visible.
- Se actualizaron ambos idiomas y el README bilingüe.

Verificación Release: **142 pruebas correctas, 0 fallidas y 1 omitida**, correspondiente a captura ETW que requiere Administrador. Las pruebas de presentación y exportación cubren español e inglés, tamaños 80×24, 120×40, 160×45 y 200×60, recorrido completo de posiciones 1–30, porcentajes 100 %, avisos y conservación de totales.

En una pseudoterminal real 80×24 se abrió la publicación v1.1.1, se eligió demostración y se observó la barra junto a porcentajes como 63,1 % en Denso. A inició la acumulación con encabezado TOP 30 y barras acumuladas; P congeló la vista y M volvió al menú. La ejecución terminó con código 0. La demostración contiene solo tres aplicaciones con tráfico; el recorrido de 30 posiciones se verifica mediante datos controlados en las pruebas.

La versión publicada está en `artifacts/win-x64-v1.1.1`. Esta revisión de presentación no constituye una validación elevada de captura ETW.
