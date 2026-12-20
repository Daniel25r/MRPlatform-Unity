# Guía de instalación: compilar y probar en tu teléfono

Esta guía lleva el proyecto desde la carpeta hasta tu teléfono, dentro del visor.
Todo se hace en tu computadora (Windows, macOS o Linux) con un cable USB.

> ¿No quieres instalar el editor? Usa [GITHUB_APK.md](GITHUB_APK.md): GitHub compila el APK por ti.

## 1. Instalar Unity

1. Instala **Unity Hub**: https://unity.com/download
2. En Unity Hub, ve a *Installs → Install Editor* y elige **Unity 6 (6000.0) LTS, versión 6000.0.58f2 o más nueva**.
   Cardboard XR Plugin 1.36.0 exige como mínimo la 6000.0.58f2. La 6000.1, 6000.2 y 6000.3 también sirven.
3. En los módulos marca **Android Build Support**, junto con sus submódulos
   **OpenJDK** y **Android SDK & NDK Tools**.

## 2. Abrir el proyecto

Este repositorio ya es un proyecto de Unity completo; los paquetes vienen fijados en `Packages/manifest.json`.

1. Descarga el repositorio: botón verde **Code → Download ZIP** en GitHub, o `git clone`.
2. En Unity Hub: **Add → Add project from disk** y elige la carpeta del repositorio.
3. Ábrelo con Unity 6000.0.58f2 o más nueva. La primera vez tarda porque descarga los paquetes.

## 3. Menús de MR Platform (barra superior de Unity)

| Paso | Menú | Qué hace |
|---|---|---|
| 1 | **MR Platform → 2. Configurar proyecto** | Cambia a Android y aplica IL2CPP, ARM64, API 26, OpenGL ES 3 y orientación horizontal. Crea el asset de URP si falta y configura Gradle. Crea los materiales y la escena `MRP_ImmersiveWorldTest`. Registra Cardboard y ARCore **sin arrancarlos solos**. Si Unity pide reiniciar por el Input System, acepta. |
| 2 | **MR Platform → 3. Comprobar configuración** | Muestra cada requisito con ✔ o ✘. Todo debe salir ✔ antes de compilar. |
| 3 | **MR Platform → 5. Compilar, instalar y ejecutar** | Compila el APK, lo instala por USB y lo abre en el teléfono. |

Si solo quieres el archivo APK, usa **4. Compilar APK**. Queda en `Builds/MRPlatform_Fase0_<fecha>.apk`.

El menú **1. Instalar paquetes** solo hace falta si copias `Assets/MRPlatform` a otro proyecto
creado con la plantilla Universal 3D. En ese caso, después de instalar, reinicia Unity antes del paso 2.

## 4. Preparar el teléfono

1. Ve a *Ajustes → Acerca del teléfono* y toca 7 veces **Número de compilación**. Se activan las opciones de desarrollador.
2. En *Opciones de desarrollador*, activa **Depuración USB**.
3. Conecta el cable USB y, en el teléfono, acepta **Permitir depuración USB**.
4. Instala o actualiza **Servicios de Google Play para RA** (ARCore) desde la Play Store.
   Sin ARCore solo funciona el modo A.

## 5. Primer uso

1. Al abrir la app, toca **Informe del teléfono** *antes* de ponerla en el visor.
   Guarda el informe y compártelo.
2. Si tu visor trae un **código QR**, el modo A te deja escanearlo con el engrane ⚙.
   Sin QR se usan los parámetros oficiales de Cardboard v1, y la app indica que no son de tu visor.
3. Prueba los modos en este orden:
   - **A**: solo Cardboard, 3DoF. Es la base.
   - **B**: solo ARCore, con mi estéreo y la corrección de lentes portada de Cardboard. Es 6DoF.
   - **C**: los dos a la vez. Es un experimento; puede fallar, y lo que haga hay que medirlo.
4. Dentro de cada modo, en el panel, entra a **Prueba guiada** y contesta las preguntas.
   Al final toca **Compartir** para enviarme el archivo de resultados.

## 6. Logs y archivos (para mandármelos)

Con el teléfono conectado, ve el log en vivo:

```bash
adb logcat -s Unity
```

Descarga todos los archivos que genera la app (informe, resultados y CSV de rendimiento):

```bash
adb pull /sdcard/Android/data/com.mrplatform.fase0/files/ ./resultados_mrp
```

`adb` viene con Unity, dentro de `<Unity>/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/`.

## 7. Problemas comunes

- **«Unity X es menor que 6000.0.58f2»**: actualiza el editor; Cardboard 1.36.0 no compila en versiones anteriores.
- **Gradle falla con `duplicate class`**: corre otra vez el menú 2. Si sigue fallando, mándame el log completo de la consola.
- **ARCore «no soportado»**: tu modelo no está en la lista de Google. Los modos B y C no estarán disponibles. El modo A sí funciona.
- **Pantalla negra en el modo C**: es justamente el conflicto que se está investigando. Anota qué pasa y vuelve al menú con el botón ✕ de Cardboard.
