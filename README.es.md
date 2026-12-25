<p align="center">
  <img src=".github/logo.svg" width="176" alt="asoyon">
</p>

<h1 align="center">asoyon</h1>

<p align="center">Un reproductor de vídeo sincronizado para mundos de VRChat que se recupera solo.<br>YouTube, Twitch, directos, listas de reproducción, cola compartida y subtítulos, en PC, Quest y móviles.</p>

<p align="center">
  <a href="README.md">English</a> | <a href="README.ja.md">日本語</a> | <a href="README.ko.md">한국어</a> | <a href="README.zh-CN.md">简体中文</a> | Español
</p>

<p align="center">
  <a href="#instalación">Instalación</a> · <a href="docs/getting-started.md">Primeros pasos</a> · <a href="https://y0f.github.io/asoyon/">Sitio web</a>
</p>

<p align="center">
  <img src=".github/demo.jpg" width="800" alt="La escena de demostración de asoyon: una sala con luces de neón sobre una ciudad lluviosa, con una pantalla y los controles del reproductor">
</p>

## Qué hace

- Reproduce vídeos y directos, y mantiene a todos en el mismo punto.
- Listas de reproducción creadas en el editor, cola compartida, historial, repetición, modo aleatorio, bucle A-B y velocidad de reproducción.
- Varias pantallas, vídeo 3D y 360, y una textura de vídeo compartida para otros shaders.
- Controles propios para escritorio, VR y móviles, en 19 idiomas. Solo el inglés está revisado. Los demás son borradores que cada espectador puede elegir en los ajustes.
- Una revisión de la escena antes de cada compilación. Un error detiene la compilación. Cada mensaje tiene un código, y la [lista de códigos](docs/codes.md) lo explica.
- Una sala de demostración para importar y usar como base.

## ¿Por qué asoyon?

- **No se detiene.** Cuando se va la persona que lleva el tiempo, otra toma el relevo. Un vídeo que falla para un espectador se vuelve a cargar solo mientras los demás siguen viendo.
- **Todos pueden verlo.** Un segundo enlace por vídeo para Quest y móviles, controles propios para escritorio, VR y móviles, y subtítulos en el idioma que elige cada espectador. [Subtítulos](docs/subtitles.md)
- **Encuentras los errores antes que tus visitantes.** La escena se revisa antes de cada compilación, a menudo con un botón que corrige el problema. [Mensajes](docs/codes.md)
- **Sirve para mundos grandes.** Quien está fuera de una sala no carga nada, las listas de miles de pistas tienen búsqueda y cada una de las 24 acciones tiene su propio nivel de permiso. [Permisos](docs/permissions.md)
- **Está probado.** Más de 3.900 pruebas automáticas, muchas en una sala simulada con retardo, gente que llega tarde y gente que se va.

## Temas

Elige uno de los cuatro temas en el inspector o define tres colores propios. Cada espectador puede cambiar a oscuro o claro en los ajustes.

<p align="center">
  <img src=".github/controls.png" width="800" alt="Los controles en los cuatro temas y en un móvil">
</p>

## Requisitos

- Unity 2022.3
- VRChat SDK - Worlds 3.10.7 o una versión 3.10 posterior

## Instalación

**Con VRChat Creator Companion**

Lo más rápido: pulsa **Add to Creator Companion** en el [sitio web](https://y0f.github.io/asoyon/#install). O a mano:

1. Abre **Settings > Packages > Add Repository** e introduce `https://y0f.github.io/asoyon/index.json`.
2. Abre el proyecto de tu mundo en **Manage Project** y añade **asoyon**.

**A mano**

1. Descarga `io.github.y0f.asoyon-<version>.zip` desde las [versiones publicadas](https://github.com/y0f/asoyon/releases).
2. Descomprímelo en `Packages/io.github.y0f.asoyon`, dentro de tu proyecto, de modo que `package.json` quede directamente en esa carpeta.

## Tu primer vídeo

1. Elige **GameObject > asoyon > Video Player**. El reproductor aparece delante de la vista de escena.
2. En el inspector, en la pestaña **Playback**, pon **Start with** en **Default Url** y pega en **Video link** el enlace a un archivo `.mp4`.
3. Pulsa Play.

Los directos no se reproducen en el editor de Unity. Los enlaces de YouTube se reproducen ahí con el `yt-dlp` que instala el cliente de VRChat, así que abre el cliente una vez en ese ordenador.

El menú también incluye variantes ya preparadas: con lista de reproducción, para directos, con tres pantallas, para mundos móviles y con una pantalla que se puede llevar en la mano. Sigue en [Primeros pasos](docs/getting-started.md).

## Integraciones

**Tools > asoyon > Set Up Integrations** conecta el reproductor con:

[AudioLink](https://github.com/llealloo/audiolink) · [LTCGI](https://github.com/PiMaker/ltcgi) · [VRC Light Volumes](https://github.com/REDSIM/VRCLightVolumes) · [VRSL](https://github.com/AcChosen/VR-Stage-Lighting)

Tus propios scripts de UdonSharp y tus Udon Graphs pueden controlar el reproductor y reaccionar a él. Consulta [Scripting](docs/scripting.md).

## Quest y móviles

- Los enlaces tienen que empezar por `https://`. Android e iOS rechazan `http://`.
- VRChat carga para todo el mundo los vídeos de una lista fija de sitios, entre ellos YouTube, Twitch, Vimeo y VRCDN. Para cualquier otro sitio, cada espectador tiene que activar **Allow Untrusted URLs** (permitir URL no confiables) en los ajustes de VRChat del dispositivo que use. En las instancias Public y Group Public, el sitio también tiene que estar en la lista de dominios permitidos de tu mundo, que se edita en vrchat.com.
- La resolución máxima en Quest y móviles es de 720p por defecto. Puedes cambiarla en la pestaña **Playback**, y cada espectador también puede cambiar la suya.
- Si quieres que Quest y los móviles reproduzcan un archivo más ligero, ponle un **Mobile link** al vídeo de la lista.

## Documentación (en inglés)

[Primeros pasos](docs/getting-started.md) · [Listas de reproducción](docs/playlists.md) · [Permisos](docs/permissions.md) · [Pantallas y altavoces](docs/screens-and-speakers.md) · [Subtítulos](docs/subtitles.md) · [Integraciones](docs/integrations.md) · [Scripting](docs/scripting.md) · [Solución de problemas](docs/troubleshooting.md)

## Ayuda y contribuciones

Lee primero [Solución de problemas](docs/troubleshooting.md). Si no te sirve, abre un [issue](https://github.com/y0f/asoyon/issues) con la versión de asoyon y del VRChat SDK, el dispositivo, el enlace que falla y las líneas del registro que contienen `[asoyon]`.

Las pull requests son bienvenidas. Si el cambio es grande, abre antes un issue. Corregir una traducción es una buena forma de empezar: los textos están en `Packages/io.github.y0f.asoyon/Runtime/Localization`, con una carpeta por idioma.

## Licencia

[MPL-2.0](LICENSE). Usa asoyon en cualquier mundo, también en uno cerrado o de pago. Los cambios en los archivos de asoyon siguen siendo abiertos, y los avisos con el nombre del autor se quedan donde están.

<p align="center">Hecho por <a href="https://github.com/y0f">y0f</a> (jonathan)</p>
