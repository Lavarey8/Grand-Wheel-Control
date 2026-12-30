# Grand Wheel Control (GWC)

**GWC** es un mod para **GTA V** que te permite conducir en el juego con un volante **Thrustmaster T150**: dirección, acelerador y freno analógicos, fuerza en el volante y un menú propio dentro del juego para ajustarlo todo.

No necesita x360ce ni Manual Transmission: es un único script con su imagen de inicio.

> [!WARNING]
> **Solo para el modo historia.** No uses mods en GTA Online: te pueden sancionar. **NO LO PONGAS PARA LA ENHANCED EDITION**, está programado para la Legacy edition.

## Índice

- [Qué hace](#qué-hace)
- [Requisitos](#requisitos)
- [Instalación](#instalación)
- [Primer arranque](#primer-arranque)
- [Controles](#controles)
- [Menú de configuración](#menú-de-configuración)
- [Cómo funciona](#cómo-funciona)
- [Solución de problemas](#solución-de-problemas)
- [Limitaciones](#limitaciones)
- [Desinstalar](#desinstalar)
- [Créditos](#créditos)

## Qué hace

- **Volante, acelerador y freno analógicos** en coches y motos.
- **Force feedback**: el volante tira hacia el centro, pesa más en parado y da una sacudida al chocar.
- **Menú en el juego** (botón PS o F10) para cambiar sensibilidad, curvas, zonas muertas, fuerza y botones.
- **Tres estilos de conducción**: Arcade, Equilibrado y Simulador.
- **Asistente de calibración** que detecta solo los ejes y los pedales.
- **Botones asignables**: freno de mano, claxon, cámara, subir/bajar del vehículo, intermitentes y más.
- **Pantalla de inicio** que avisa si algo no ha cargado bien.
- **Guardado automático** de tus ajustes.

## Requisitos

| Qué | Detalles |
| --- | --- |
| Juego | GTA V **Legacy** para PC, versión 1.0.3889.0. No está pensado para GTA V Enhanced. |
| Volante | Thrustmaster T150 con el interruptor en **PS3** |
| Driver del volante | [T150](https://support.thrustmaster.com/es/product/t150ffb-es/) o [T150 Ferrari](https://support.thrustmaster.com/es/product/t150ferrariffb-es/) |
| Script Hook V | [Descarga oficial](https://www.dev-c.com/gtav/scripthookv), versión para 1.0.3889.0 |
| Script Hook V .NET | [Versión **nightly**](https://github.com/scripthookvdotnet/scripthookvdotnet-nightly/releases) (3.7.0-nightly.211 o posterior). La 3.6.0 estable no sirve para esta versión del juego. |
| Windows | [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48) y [Visual C++ Redistributable x64](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist?view=msvc-170#visual-c-v14-redistributable) |

## Instalación

### 1. Localiza la carpeta del juego

Es la carpeta donde está `GTA5.exe`. Suele ser `Steam\steamapps\common\Grand Theft Auto V`.

Si no la encuentras: en tu biblioteca de Steam entra en GTA V → engranaje → **Administrar** → **Ver archivos locales**.

### 2. Instala los cargadores de mods

Sin estos dos programas, GWC **no se carga**.

1. **Script Hook V:** copia `ScriptHookV.dll` y `dinput8.dll` a la carpeta del juego.
2. **Script Hook V .NET (nightly):** copia a la carpeta del juego los archivos sueltos del zip (`ScriptHookVDotNet-Loader.asi`, los `.dll` y `ScriptHookVDotNet.ini`). No hace falta copiar `README.txt` ni las carpetas.

### 3. Prepara el volante

1. Pon el interruptor del volante en **PS3** y conéctalo.
2. Instala el [driver de Thrustmaster](https://support.thrustmaster.com/es/product/t150ffb-es/). Si te pide reiniciar, **hazlo**.
3. Pulsa `Windows + R`, escribe `joy.cpl` y pulsa Enter.
4. Selecciona tu volante y entra en **Propiedades**. Gira el volante y pisa los pedales: los indicadores tienen que moverse. Si no, reinstala el driver.
5. En la pestaña **Gain settings** pon:
   - **Rotación:** 900°
   - **Auto-Center:** *by the game* (por el juego)

### 4. Instala GWC

1. Descarga el mod desde **Releases** (o desde **Code → Download ZIP**).
2. Extráelo con el Explorador de archivos, WinRAR o lo que prefieras.
3. Entra en la carpeta extraída hasta encontrar la carpeta `scripts`.
4. Copia esa carpeta `scripts` a la carpeta del juego. Si ya tienes una, acepta combinarlas.

Tiene que quedar así:

```text
Grand Theft Auto V/
├── GTA5.exe
├── dinput8.dll
├── ScriptHookV.dll
├── ScriptHookVDotNet-Loader.asi
├── ScriptHookVDotNet.dll
├── ScriptHookVDotNet2.dll
├── ScriptHookVDotNet3.dll
├── ScriptHookVDotNet.ini
└── scripts/
    ├── GWC.3.cs
    └── GWC/
        └── splash.png
```

> [!IMPORTANT]
> Comprueba que no te ha quedado `scripts\scripts\GWC.3.cs`. No cambies el nombre de `GWC.3.cs`: el `.3` indica qué versión de Script Hook V .NET usa.

### 5. Desactiva BattlEye

El sistema antitrampas impide cargar mods. En Steam, ve a la página de GTA V → engranaje → **Propiedades**, y en **Parámetros de lanzamiento** escribe:

```text
-nobattleye
```

También se puede desactivar BattlEye desde los ajustes del juego en el Rockstar Games Launcher.

## Primer arranque

1. Abre el juego y entra en **modo historia**.
2. Cuando se carguen los mods verás la **pantalla negra de GWC** unos 6 segundos (más si hay avisos). Puedes saltarla con un botón o la cruceta del volante, o con `Enter`, `Esc`, `Espacio` o `Retroceso`.
3. Pulsa **PS** (o `F10`) y elige **Asistente de calibración**:
   1. Con el coche parado, suelta los pedales, pon el volante recto y pulsa la cruceta a la derecha.
   2. Gira un cuarto de vuelta a la derecha, aguanta, y vuelve a ponerlo recto.
   3. Pisa el acelerador a fondo, aguanta y suéltalo.
   4. Pisa el freno a fondo, aguanta y suéltalo.
4. Súbete a un vehículo y conduce.

## Controles

| Acción | Volante | Teclado |
| --- | --- | --- |
| Abrir el menú | PS (botón 13) | `F10` |
| Moverse por el menú | Cruceta arriba / abajo | `↑` `↓` |
| Entrar o cambiar un valor | Cruceta derecha / izquierda | `←` `→` `Enter` |
| Volver atrás | PS | `Retroceso` `Esc` |
| Cerrar el menú | PS desde el menú principal | `F10` |

De fábrica solo están asignados el volante, el acelerador, el freno y el botón PS. El resto los eliges tú en **Menú → Botones**:

- Freno de mano
- Claxon
- Cambiar cámara
- Subir / bajar del vehículo
- Mirar atrás
- Emisora siguiente y anterior
- Faros
- Intermitente izquierdo y derecho

Para asignar uno: selecciona la acción, pulsa la cruceta a la derecha y después el botón que quieras. Con la cruceta a la izquierda lo quitas. Cada botón tiene una sola función.

## Menú de configuración

| Apartado | Qué puedes ajustar |
| --- | --- |
| **Estilo de conducción** | Arcade, Equilibrado o Simulador. Pasa a *Personalizado* si tocas ciertos valores a mano. |
| **Dirección** | Giro para girar a tope, rotación del panel, curva, zonas muertas, menos giro a alta velocidad, suavizado, giro en motos, invertir y fijar el centro. |
| **Pedales** | Zona muerta, punto de "a fondo", curva e inversión de cada pedal. |
| **Fuerza del volante** | Activar o desactivar, intensidad, centrado en marcha y en parado, amortiguación, dureza, golpes, probar y reiniciar. |
| **Botones** | Qué hace cada botón, incluido el que abre el menú. |
| **Pantalla y avisos** | Pantalla de inicio y su duración, datos en pantalla (volante, pedales y FPS) y avisos. |
| **Asistente de calibración** | Detecta los ejes y recorridos. |
| **Avanzado** | Elegir ejes a mano, ver los valores en bruto, conducir solo como conductor y restaurar de fábrica. |
| **Diagnóstico** | Estado del volante y la fuerza, resolución, FPS y errores. |

### Estilos de conducción

| Ajuste | Arcade | Equilibrado (de fábrica) | Simulador |
| --- | --- | --- | --- |
| Giro a cada lado para llegar al tope | 90° | 120° | 270° |
| Curva de dirección | 1,25 | 1,10 | 1,00 |
| Menos giro a alta velocidad | 35 % | 20 % | 0 % |
| Centrado en marcha | 60 % | 70 % | 80 % |
| Dureza en parado | 25 % | 40 % | 55 % |

## Cómo funciona

### Dirección

GWC lee el volante a través de Windows y le envía al juego un valor analógico en cada fotograma.

- **Giro para girar a tope:** los grados que hay que girar para llevar las ruedas al máximo. Cuanto menor, más sensible.
- **Curva:** con más de 1, el centro es más suave y los extremos más rápidos.
- **Zona muerta de GTA:** el juego ignora los movimientos pequeños, así que GWC los compensa.
- **Alta velocidad:** a partir de 50 km/h reduce poco a poco el giro, hasta el máximo de reducción a 150 km/h.

El teclado y el mando siguen funcionando cuando el volante está centrado y los pedales sueltos.

### Pedales

El acelerador y el freno son progresivos: cuanto más pisas, más aceleras o frenas. Con el coche parado, mantén el freno para ir **marcha atrás**.

Al arrancar, cada pedal no se activa hasta que el mod lo ve suelto. Así se evita que el coche acelere solo.

### Fuerza en el volante

| Situación | Qué notas |
| --- | --- |
| Coche parado | Volante pesado y poco centrado |
| En marcha | Tira más hacia el centro cuanto más rápido vas, hasta 90 km/h (ajustable) |
| En el aire | La fuerza se afloja |
| Choque | Sacudida corta |

### Pantalla de inicio

Sale una vez cada vez que abres el juego, cuando el juego empieza a ejecutar los mods: no puede aparecer sobre los vídeos de arranque. Los errores se muestran en el centro, debajo del logo. Puedes desactivarla en el menú, pero volverá a salir si hay algún problema.

### Archivos que crea

| Archivo | Para qué sirve |
| --- | --- |
| `scripts\GWC\GWC.ini` | Tus ajustes |
| `scripts\GWC\GWC.log` | Registro de lo que ha pasado, útil si algo falla |

## Solución de problemas

### Mensajes del mod

Aparecen en la pantalla de inicio y en **Menú → Diagnóstico**.

| Mensaje | Qué hacer |
| --- | --- |
| *No se detecta el volante* | Revisa el cable USB, el interruptor en PS3 y el driver. Comprueba que aparece en `joy.cpl`. |
| *Sin fuerza en el volante* | Lee el motivo que indica. Cierra x360ce y programas similares, revisa el driver y usa **Fuerza → Reiniciar la fuerza**. |
| *La fuerza del volante ha fallado* | Reiníciala desde el menú. Si se repite, envía el registro. |
| *x360ce sigue en la carpeta del juego* | Quítalo de la carpeta: puede duplicar los controles. |
| *Sigue instalado Manual Transmission* | Saca `Gears.asi` y `GTAV_Peripherals.asi` de la carpeta del juego. |
| *El mod antiguo VolanteT150.3.cs sigue en la carpeta* | Borra ese archivo de `scripts`. |
| *GWC.ini tiene valores que no entiendo* o *No he podido leer GWC.ini* | Corrige el archivo o bórralo: se crea otro nuevo. |
| *Falta la imagen splash.png* | Copia `splash.png` en `scripts\GWC`. |
| *No puedo crear la carpeta GWC* | Revisa que tienes permiso para escribir en la carpeta del juego. |
| *Error interno de GWC* | Envía `GWC.log` abriendo un *issue*. |

### Otros problemas

| Problema | Solución |
| --- | --- |
| No sale ni la pantalla ni el menú | Revisa la instalación de Script Hook V y Script Hook V .NET, la ruta de los archivos y `-nobattleye`. Pulsa `F4` para ver la consola de Script Hook V .NET. |
| El juego se cierra o los mods fallan tras una actualización | Script Hook V aún no es compatible con la versión nueva. Espera a que se actualice. Para jugar mientras tanto, quita `dinput8.dll`. |
| Gira poco o demasiado | Cambia el estilo o **Giro para girar a tope**. Comprueba que la rotación del menú coincide con la del panel de Thrustmaster. |
| El coche gira al revés | **Dirección → Invertir volante**, o calibra de nuevo. |
| El coche se va hacia un lado | **Dirección → Fijar el centro**. |
| El coche hace eses | Sube la **Zona muerta central** o el **Suavizado**. |
| Acelera o frena sin pisar | Invierte ese pedal o calibra de nuevo. |
| Un pedal no responde | Suéltalo del todo una vez y calibra. |
| La fuerza es muy floja o muy fuerte | Cambia **Intensidad general**. |
| El botón PS no abre el menú | Usa `F10` y reasígnalo en **Botones → Abrir este menú**. |

Si nada funciona, abre un *issue* y adjunta:

- `scripts\GWC\GWC.log`
- `ScriptHookVDotNet.log` y `ScriptHookV.log` (en la carpeta del juego)
- Tu versión de GTA V y una descripción de lo que pasa

## Limitaciones

- Pensado para coches y motos, no para aviones ni helicópteros.
- No hay cambio de marchas manual ni embrague.
- Hecho para el T150; otros volantes no están soportados.
- Cada actualización de GTA V puede dejar los mods sin funcionar unos días.

## Desinstalar

1. Borra `scripts\GWC.3.cs` y la carpeta `scripts\GWC`.
2. Antes de jugar a GTA Online, quita también `-nobattleye` y los mods de la carpeta del juego (como mínimo `dinput8.dll`).

## Créditos

**Grand Wheel Control** hecho por **Lavarey**.

Funciona gracias a [Script Hook V](https://www.dev-c.com/gtav/scripthookv), de Alexander Blade, y a [Script Hook V .NET](https://github.com/scripthookvdotnet/scripthookvdotnet).

*Proyecto no oficial, sin relación con Thrustmaster, Rockstar Games ni Take-Two. Las marcas pertenecen a sus dueños.*
