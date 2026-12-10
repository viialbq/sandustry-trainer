**Español** · [Русский](README.md) · [English](README.en.md)

# Sandustry Trainer

Un trainer externo para el modo **un jugador** de Sandustry 0.6.1 (Windows).  
No modifica los archivos del juego: lo inicia con el puerto de depuración de Chromium y se comunica mediante el DevTools Protocol.

Windows 10/11 · .NET Framework 4.x · MIT

![Captura del trainer](docs/screenshot.png)

> ### Este es un proyecto sencillo hecho con vibe coding
>
> Lo hice para mí, rápido y sin procesos de producción: sin tests, CI ni revisión de código. El código es directo y en algunos puntos improvisado. Funciona, pero no es un ejemplo a seguir. Haz fork, cámbialo, rómpelo y vuelve a compilarlo: la licencia MIT lo permite.

## Funciones

- **Oro ×1000** — oro físico en la posición del cursor.
- **Fluxita ×25** — una veta de fluxita en la posición del cursor.
- **Generar cualquier recurso** — todos los elementos del juego (minerales, líquidos, gases, polvos) con cantidad configurable de 1 a 20 000.
- **Estamina infinita**.
- **Noclip** — atravesar terreno y estructuras.
- **Atajos de teclado** — la ventana se abre con `Insert` o `~`.
- **Acciones reasignables** — cualquier botón se puede asignar a una tecla, incluso con `Ctrl` / `Alt` / `Shift`.
- Interfaz oscura, registro de acciones y ajustes que se guardan entre sesiones.

## Atajos de teclado

| Tecla | Acción |
|---|---|
| `Insert` | mostrar / ocultar el trainer (en el juego y en el propio trainer) |
| `~` (tecla de acento) | mostrar / ocultar el trainer cuando la ventana del juego está activa |
| botón «Клавиша» | asignar una tecla a una acción |

En el diálogo de asignación: `Delete` elimina la asignación, `Esc` cancela.

Los atajos **no bloquean la escritura**: una letra asignada se sigue escribiendo con normalidad. La acción solo se ejecuta cuando la ventana del juego está activa y no hay un campo de texto enfocado dentro del juego. Para letras que escribes en el chat, usa una combinación con `Ctrl` / `Alt` para evitar activaciones accidentales.

## Requisitos

- Windows 10/11 (x64).
- .NET Framework 4.x — incluido en Windows por defecto.
- Sandustry 0.6.1.
- Solo un jugador.

## Uso

1. Coloca `SandustryTrainer.exe` junto a `Sandustry.exe` (si está en otra carpeta, el trainer pedirá la ruta del juego).
2. Ejecuta el trainer.
3. Si el juego ya está abierto sin el puerto de depuración, el trainer ofrecerá reiniciarlo — el juego se guarda normalmente.
4. El entrenador se conecta y activa el modo de depuración. No carga el mundo por sí solo: pulsa «Continuar» en el juego y el entrenador detectará la partida cargada automáticamente.
5. `Insert` / `~` muestra u oculta la ventana del trainer.

Los ajustes y las teclas asignadas se guardan en `SandustryTrainer.json` junto al EXE.

## Compilar desde el código fuente

Solo se necesita .NET Framework 4.x (viene con Windows):

```bat
build.cmd
```

El script usa `csc.exe` de `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319` e incrusta los archivos JS de `src\resources` como recursos.

Estructura:

```
src/Trainer.cs                 — interfaz, cliente CDP, atajos
src/resources/bootstrap.js     — envoltorio sobre las APIs internas del juego
src/resources/gold.js          — generación de oro
src/resources/fluxite.js       — generación de fluxita
src/resources/spawn.js         — generación del elemento seleccionado
src/resources/tick.js          — estamina / noclip
src/resources/list_elements.js — lista de elementos del juego
src/resources/elements.json    — copia incrustada de la lista de elementos
```

## Cómo funciona

1. El juego se inicia con `--remote-debugging-port=9222`.
2. Se activa `debug.active` en `localStorage` y la página se recarga.
3. El trainer se conecta a Chromium por WebSocket (CDP) y ejecuta JS en el contexto del juego.
4. Los scripts localizan los módulos internos del juego y llaman a sus APIs para generar elementos y modificar al jugador.

El juego, sus archivos y `app.asar` no se modifican. No se parchea la memoria. No se instala nada en el sistema.

## Antivirus y SmartScreen

El EXE no está firmado digitalmente, así que SmartScreen puede mostrar una advertencia. El trainer también usa un hook global de teclado y una conexión localhost, lo que puede provocar falsos positivos en algunos antivirus. Si no confías en el EXE ya compilado, compílalo desde el código fuente con `build.cmd`.

## Limitaciones

- Solo un jugador. No lo uses en multijugador ni en modos competitivos.
- Está pensado para Sandustry 0.6.1. Las APIs internas pueden cambiar en otras versiones.
- Los elementos técnicos (ids 2, 34, 38, 39, 40, 42) están ocultos en la lista de generación.
- La posición de generación se toma de la última posición del ratón en el juego.
- No hay autoactualización: una versión nueva es un EXE nuevo en Releases.

## Aviso legal

Proyecto no oficial, no afiliado a los desarrolladores de Sandustry. Úsalo bajo tu responsabilidad. Todos los derechos del juego y sus recursos pertenecen a sus respectivos propietarios; este repositorio no contiene archivos del juego. El proyecto no está destinado a eludir DRM, protecciones ni el juego en línea.

## Licencia

MIT — consulta [LICENSE](LICENSE).
