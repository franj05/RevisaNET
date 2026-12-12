# Interfaz en español e inglés

**Proyecto: Francisco Reyes (franj05)**

Implementación coordinada con UX Architect. La autoría visible se concentra en **Acerca de / About**, con el nombre del autor, usuario GitHub `franj05` y enlace `https://github.com/franj05`. Los títulos de menú, monitor, inventario, ajustes, listas y ayuda muestran únicamente información funcional. Se conservan licencia y metadatos del proyecto.

Los catálogos editables son `src/RevisaNET/locales/es.json` y `src/RevisaNET/locales/en.json`. Se incluyen en la compilación y publicación. La aplicación comienza en español; **Idioma / Language** cambia el idioma para la ejecución actual sin reiniciar ni guardar una preferencia permanente. Una clave inglesa ausente utiliza el texto español.

La localización cubre menús, ayuda, estados, estadísticas, demostración, evaluación local de riesgos, actualización de listas y mensajes propios de los servicios. Los nombres de procesos, las IPs, las rutas y los mensajes originales del sistema mantienen su contenido original.

## Comprobación interactiva

Resultado final: **73 pruebas correctas, ninguna fallida ni omitida en Release**. Los dos catálogos tienen las mismas **161 claves**. La publicación Windows x64 incluye ambos JSON; demostración y ayuda publicadas verificadas sin el autor fuera de Acerca de.

En una terminal real de 80×24 se comprobó:

1. Arranque en español sin el nombre del autor en el menú.
2. Selección de English y actualización inmediata del menú.
3. About en inglés con Francisco Reyes (franj05) y el perfil GitHub indicado.
4. Demostración en inglés: nombres ficticios, columnas, estados, alerta, estadísticas y controles traducidos; sin nombre del autor en el monitor.
5. Pausa con `P`, indicador VIEW FROZEN y retorno al menú con `M`.
6. Regreso a Español mediante Idioma / Language y salida correcta.

Esta verificación comprueba la interfaz. La captura ETW real continúa requiriendo validación elevada en Windows.
