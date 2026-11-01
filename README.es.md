<div align="center">

# Planificador de composición de tropas

**Troop Composition Planner**

[简体中文](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

**Español** · [Français](README.fr.md) · [Deutsch](README.de.md) · [Русский](README.ru.md)

Planifica la composición de tu ejército en Mount & Blade II: Bannerlord y compara las cantidades objetivo con los efectivos actuales contabilizados.

![Versión del juego](https://img.shields.io/badge/Bannerlord-v1.4.8-6b813a)
![Versión del mod](https://img.shields.io/badge/Version-v0.9.6-blue)
![Estado de publicación](https://img.shields.io/badge/Status-Pre--release-orange)

[**Descargar**](https://github.com/jareb1278515513/Bannerlord-Troop-Composition-Planner/releases) · [Uso](#uso) · [Historial de cambios (en chino)](CHANGELOG.md) · [Informar de un problema](https://github.com/jareb1278515513/Bannerlord-Troop-Composition-Planner/issues)

</div>

## Funciones

- **Ocho idiomas**: chino simplificado, inglés, japonés, coreano, español, francés, alemán y ruso. Elige un idioma propio en MCM o sigue el del juego. Los idiomas no disponibles y las traducciones ausentes usan inglés.
- **Preferencias globales de visualización**: activa o desactiva etiquetas de soldados, de prisioneros, avisos amarillos de excedente y detalles al pasar el cursor en MCM. Todo está activado por defecto.
- **Composición por porcentajes**: selecciona los tipos de tropa objetivo y sus porcentajes para calcular las cantidades deseadas. La capacidad puede ajustarse al límite de tamaño de tu grupo o fijarse manualmente.
- **Cómputo automático de tropas en entrenamiento**: las tropas de nivel inferior cuentan para los objetivos a los que pueden ascender. Si pueden llegar a varios objetivos, se reparten entre ellos en proporción a los porcentajes configurados, sin contar a ningún soldado más de una vez.
- **Varios planes**: crea, duplica, renombra y selecciona directamente tus planes de composición. Los planes se guardan con los datos de cada campaña.
- **Búsqueda de tropas**: busca por nombre o ID y selecciona los resultados en una lista desplegable de la página de configuración.
- **Etiquetas de estado**: distingue tropas objetivo, en entrenamiento, ajenas al plan y excedentes. Los prisioneros tienen etiquetas independientes de objetivo y entrenable.

El mod solo ofrece planificación y estadísticas. No recluta, asciende, despide ni transfiere tropas automáticamente.

## Instalación

**Juego compatible: Bannerlord v1.4.8**

**Mods necesarios: Harmony, ButterLib, UIExtenderEx y MCM v5**, en versiones compatibles con tu juego.

Este README describe la versión actual del código fuente. Las versiones descargables son las publicadas en Releases.

1. Descarga **`TroopCompositionPlanner-v*-test.zip`** desde [Releases](https://github.com/jareb1278515513/Bannerlord-Troop-Composition-Planner/releases), no un archivo de `Source code`.
2. Cierra el juego y el lanzador. Extrae la carpeta completa `TroopCompositionPlanner` del ZIP en el directorio `Modules` del juego:

   ```text
   Modules/
   └── TroopCompositionPlanner/
       ├── SubModule.xml
       ├── bin/
       ├── GUI/
       └── ModuleData/
   ```

3. Activa **Troop Composition Planner (Test)** en el lanzador y colócalo después de Harmony, ButterLib, UIExtenderEx, MCM v5 y los módulos de campaña del juego base. En el modo historia, también debe ir después de StoryMode.

Al actualizar, sustituye la carpeta completa del mod, incluidos los archivos GUI y ModuleData. Antes de usarlo por primera vez, haz una copia de seguridad de tu partida y realiza las pruebas con una copia. Consulta la [guía de instalación y desinstalación (en chino)](Module/INSTALL-README.txt) para más detalles.

## Uso

Se incluyen los nombres de los botones en chino para ayudarte a localizar los controles correspondientes.

1. En una campaña, abre la pantalla de tu grupo y selecciona **Configurar composición (编制设置)**.
2. Busca un tipo de tropa, abre **Elegir tropa (选择兵种)**, elige un resultado e introduce su porcentaje. La suma no puede superar el **100%**; el resto queda como capacidad libre, sin asignar.
3. Crea, renombra o cambia de plan según necesites y pulsa **Guardar y usar (保存并使用)**. Cancelar o Esc descarta las modificaciones; si la lista de planes está abierta, Esc la cierra primero. Guarda también la campaña de la forma habitual para conservar la configuración al volver a cargarla.
4. Abre **Detalles del plan (方案详情)** para ver los porcentajes, las cantidades objetivo y los efectivos actuales contabilizados. Pasa el cursor sobre las etiquetas para obtener más información.

Abre **MCM → Troop Composition Planner** para las preferencias globales. Se aplican al guardar en MCM y se conservan entre campañas. Solo afectan a este mod; los nombres de tropas y el menú MCM mantienen el idioma del juego. Los planes de composición siguen configurándose en la pantalla del grupo.

**Los efectivos actuales contabilizados incluyen las tropas que ya son del tipo objetivo y las de nivel inferior asignadas a ese objetivo a efectos de planificación.** Por ejemplo, si 20 soldados de tipo A pueden ascender a B o C, con B al 30% y C al 20%, A se reparte en proporción 3:2: se cuentan 12 para B y 8 para C. Solo cambia la atribución estadística; no se asciende realmente a ningún soldado.

Las tropas con varios destinos posibles se reparten únicamente entre objetivos alcanzables con porcentajes mayores que cero. Si todos esos porcentajes son cero, no se cuentan para ningún objetivo.

Las etiquetas aparecen a ambos lados de la pantalla de interacción del grupo. El lado ajeno al grupo solo muestra la clasificación, no suma efectivos a la composición ni muestra el aviso amarillo de exceso; sus estadísticas al pasar el cursor corresponden a tu grupo. Los traslados actualizan la vista previa y cancelar los revierte. Los prisioneros nunca cuentan como soldados actuales.

<details>
<summary><strong>Guía de etiquetas</strong></summary>

| Se aplica a | Significado de la etiqueta | Explicación |
| :--- | :--- | :--- |
| Soldados | 🟢 Objetivo (目标) | Tipo de tropa seleccionado como objetivo del plan |
| Soldados | 🔵 En entrenamiento (培养) / Entrenamiento automático (自动培养) | Tropas de nivel inferior que pueden ascender a un objetivo |
| Soldados | 🔴 Fuera del plan (非目标) | Tropas que no pertenecen a los tipos objetivo ni a sus rutas de ascenso |
| Soldados | 🟡 Excedente (超额) | Los efectivos contabilizados de un objetivo al que contribuyen superan la cantidad prevista; aparece junto a la etiqueta de categoría original |
| Prisioneros | 🟢 Objetivo (目标) / 🔵 Entrenable (可培养) | Posibles refuerzos, excluidos del cómputo actual de soldados |
| Datos inciertos o ausentes | ⚪ Aviso gris | Datos que no se pueden verificar, o destinos compartidos alcanzables sin ningún porcentaje mayor que cero |

Una tropa con varios destinos puede contribuir a un excedente solo en algunos de ellos; pasa el cursor para ver los detalles. La etiqueta «Entrenable» de un prisionero no significa que se pueda reclutar o ascender en ese momento. Los prisioneros ajenos al plan y los héroes no reciben etiquetas de composición.

</details>

## Estado

**v0.9.6 es una versión preliminar de prueba.** En versiones anteriores se ha recibido confirmación de funcionamiento básico dentro del juego, y se han superado 326 pruebas independientes del núcleo, la compilación, las comprobaciones estáticas y las del paquete. El guardado y la carga, la desactivación del mod, el rendimiento en sesiones largas y la compatibilidad con otros mods aún requieren validaciones específicas. El registro en el menú MCM, guardar o cancelar y la persistencia tras reiniciar aún requieren validación manual.

Limitaciones conocidas: no se proporciona el número exacto de prisioneros que se pueden reclutar en ese momento; el filtrado de tropas depende de sus indicadores de ocupación; las configuraciones dañadas conservan sus datos originales y pasan a modo de solo lectura, sin una herramienta interactiva de recuperación por ahora.

## Código fuente

`Source/` contiene los algoritmos del núcleo y la integración con el juego. `Module/` contiene el manifiesto del módulo, los recursos de interfaz y la guía de instalación. Los documentos de desarrollo local, las pruebas, las herramientas auxiliares y los resultados de compilación no se incluyen en el repositorio. El código fuente no se puede instalar directamente como mod.

Para compilar, necesitas Visual Studio / Build Tools, .NET Framework 4.7.2 Developer Pack y una instalación local del juego, de UIExtenderEx y de MCM v5. Ejecuta lo siguiente en Developer PowerShell, sustituyendo la ruta por el directorio de instalación de tu juego:

```powershell
msbuild TroopCompositionPlanner.sln /t:Rebuild /p:Configuration=Release /p:GameRoot="<directorio de instalación del juego>"
```

Coloca las dos DLL del mod generadas en `Source/TroopCompositionPlanner.Game/bin/Release/` en el directorio `bin/Win64_Shipping_Client/` del módulo y conserva el manifiesto, los recursos GUI y los archivos de idioma de ModuleData de `Module/`. No incluyas DLL del juego ni de los mods necesarios en el paquete.

## Licencia

El código fuente original y los recursos propios del proyecto se ofrecen bajo la [licencia MIT](LICENSE). Copyright (c) 2026 jareb1278515513. Se permite el uso, la modificación, la redistribución y el uso comercial, siempre que se conserven los avisos de copyright y licencia.

Bannerlord y las dependencias de terceros mantienen sus propias licencias y no están cubiertos por esta autorización MIT. Al preparar un paquete de distribución manualmente, incluye el archivo LICENSE de la raíz en la carpeta del mod.
