# FASE 0: auditoría y probador de viabilidad

**Estado global: PENDING DEVICE TEST.** No se ha ejecutado en ningún teléfono ni visor.
Ningún dato de este documento es una medición física. Las mediciones las hará la app
en tu teléfono y quedarán en los archivos que me envíes.

## 1. Punto de partida

- Proyecto nuevo, desde cero en Unity 6. No reutilicé código de la versión Godot (v1.4–v1.6).
- Objetivo de la fase: demostrar, **en el dispositivo físico**, que existe una base VR utilizable:
  - estéreo correcto y lentes corregidas;
  - head tracking estable;
  - 6DoF real si ARCore funciona;
  - FPS y latencia medidos;
  - capacidades del teléfono documentadas.
- Regla de bloqueo: no se avanza a la Fase 1 sin los resultados físicos de esta fase.

## 2. Conflicto Cardboard ↔ ARCore (investigación)

### Qué es cada uno en Unity

| | Cardboard XR Plugin 1.36.0 | ARCore XR Plugin 6.7.1 |
|---|---|---|
| Tipo | Loader de XR Management (`Google.XR.Cardboard.XRLoader`) | Loader de XR Management (`UnityEngine.XR.ARCore.ARCoreLoader`) |
| Subsistemas | Display (render estéreo y distorsión) e Input (HMD 3DoF del head tracker propio de Cardboard, basado en giroscopio) | Session, Camera e Input (pose 6DoF de ARCore), entre otros |
| Qué espera | Ser el loader activo para mostrar en pantalla dividida | AR Foundation busca sus subsistemas en `XRGeneralSettings.Manager.activeLoader` |

### Por qué no se pueden «encender los dos» sin más

1. **XR Management activa un solo loader.** `InitializeLoader` recorre la lista y se queda con el
   primero que inicializa. El otro no arranca, aunque esté marcado.
2. **AR Foundation solo mira el loader activo.** Si el activo es Cardboard, componentes como
   `ARSession` o `ARCameraManager` no encuentran los subsistemas de ARCore.
3. **Dos head trackers distintos.** Cardboard estima la orientación con el giroscopio. ARCore estima
   la pose con cámara e IMU. Cada uno tiene su propio origen, convención de ejes y retraso.
   Mezclarlos sin calibrar hace que el mundo «nade».
4. **`ARSession.matchFrameRate`** limita el render a la frecuencia de la cámara (a menudo 30 Hz).
   En VR eso es inaceptable.

### Decisión: tres modos aislados, ninguno simultáneo por defecto

`XRManagerSettings.InitManagerOnStart = false`: ningún proveedor arranca solo.
La app arranca exactamente lo que pide cada modo y lo apaga al volver al menú (`XRProviders`).

| Modo | Proveedores | Pose de cabeza | Render y lentes | Qué demuestra |
|---|---|---|---|---|
| **A** | Solo Cardboard | 3DoF del SDK de Cardboard | Oficial del SDK (QR del visor o Cardboard v1) | Base VR de referencia |
| **B** | Solo ARCore | 6DoF de ARCore + giroscopio para baja latencia (fusión medida, ver §3) | Estéreo propio con el modelo de lentes **portado línea a línea** del SDK de Cardboard y los mismos parámetros del QR | 6DoF real sin conflicto de proveedores |
| **C** | Cardboard (gestor) + ARCore (arranque manual de sus subsistemas) | Igual que B | Oficial de Cardboard, con la pose sustituida | **Experimento**: ¿coexisten en tu teléfono? |

Sin AR Foundation en tiempo de ejecución: `ArcoreSession` controla directamente los subsistemas
del loader de ARCore. Así se evitan el punto 2 y el límite de 30 Hz del punto 4.

**El modo C no está probado en ningún teléfono.** Puede dar pantalla negra, pose congelada o
cierre de la app. Por eso existe: para medirlo en vez de suponerlo.
El registro de qué arrancó y qué falló queda en el archivo de resultados (sección «XR log»).

## 3. Medido vs. estimado vs. supuesto

| Dato | Clase | De dónde sale |
|---|---|---|
| FPS y tiempos de fotograma (p50/p95/p99, fotogramas > 1,5× objetivo) | **Medido** | `Time.unscaledDeltaTime`, ventana de 600 fotogramas |
| Tiempo de CPU, hilo principal, hilo de render y GPU | **Medido** (si el driver lo da; si no, «no disponible») | `FrameTimingManager` |
| Frecuencias de pantalla soportadas | **Medido** | `Display.getSupportedModes()` |
| Temperatura de batería, estado térmico y margen térmico | **Medido** (según la versión de Android) | `BatteryManager`, `PowerManager` |
| Frecuencia y edad de los fotogramas de la cámara de ARCore | **Medido** | Marcas de tiempo de `XRCameraFrame` frente a `elapsedRealtimeNanos` |
| Calidad de la fusión giroscopio↔ARCore (residuo en grados) | **Medido** | Búsqueda de las 48 convenciones de ejes × retraso de 0–200 ms |
| Latencia movimiento→fotón | **Estimada**, rotulada como tal | Edad del sensor + max(CPU render, GPU) + 1 periodo de pantalla. **No se mide la luz real:** haría falta una cámara de alta velocidad o un fotodiodo |
| Tamaño físico de la pantalla | **Del sistema** (`xdpi`/`ydpi`), puede ser inexacto en algunos modelos | Se corrige con «escala de pantalla» en Calibrar |
| Parámetros ópticos | **Del QR de tu visor**. Sin QR: valores oficiales de Cardboard v1, y la app lo dice | Archivo `current_device_params` del SDK |
| Altura de los ojos (1,60 m) | **Supuesto ajustable** | El teléfono no mide la altura al suelo en esta fase |
| Separación cámara trasera→ojos | **Supuesto ajustable** (z = −7 cm) | Se ajusta con la prueba «el objeto no se desliza al girar» |

## 4. Limitaciones conocidas (por hardware, no por pereza)

- **Una sola cámara trasera:** no hay profundidad estéreo medida del mundo real.
  La profundidad por ToF o Depth API solo existe en algunos modelos; el informe lo detecta.
- **3DoF frente a 6DoF:** sin ARCore, solo hay rotación. La app **no** simula traslación a partir de la rotación.
- **Lentes de visores genéricos:** la distorsión de lentes baratas puede no coincidir con su QR.
  Para eso está la herramienta Calibrar.
- **Panel del teléfono:** la resolución por ojo es la mitad del ancho de la pantalla.
  El informe calcula los píxeles por grado. Meta Quest 3 ronda los 25 ppd y la mayoría de teléfonos
  en Cardboard quedan muy por debajo. **No se pueden reproducir las capacidades de Quest 3**
  (pantallas por ojo, lentes pancake, seguimiento con varias cámaras, manos nativas).
- **Audio:** fuentes 3D de Unity (panorámica + atenuación), **sin HRTF**.
- **Calor:** las sesiones largas pueden bajar la frecuencia de reloj. El CSV de rendimiento lo registra cada 5 s.

## 5. Estado de cada función

Estados: NOT IMPLEMENTED / PROTOTYPE / SIMULATED / IMPLEMENTED / DEVICE TESTED / HEADSET TESTED / VERIFIED.
«IMPLEMENTED» significa que el código existe y compila contra las APIs de Unity 6. **No** significa que funcione en tu teléfono.

| Función | Estado | Nota |
|---|---|---|
| Matemática de lentes (portada del SDK Cardboard) | IMPLEMENTED, 14/14 pruebas unitarias | Pruebas de escritorio, no en el teléfono |
| Lectura de parámetros del visor (QR / archivo del SDK) | IMPLEMENTED, con pruebas | Analiza la URI de ejemplo oficial de Google |
| Modo A (Cardboard 3DoF) | IMPLEMENTED · PENDING DEVICE TEST | |
| Modo B (ARCore 6DoF + estéreo propio) | IMPLEMENTED · PENDING DEVICE TEST | |
| Modo C (coexistencia) | PROTOTYPE · PENDING DEVICE TEST | Experimento declarado |
| Fusión giroscopio↔ARCore con calibración medida | IMPLEMENTED (probada con datos sintéticos) · PENDING DEVICE TEST | Si no converge, cae a solo ARCore y lo indica |
| Escena «IMMERSIVE WORLD TEST» (habitación, pasillo, exterior, luces, sombras, audio) | IMPLEMENTED · PENDING DEVICE TEST | Geometría y texturas procedurales; 1 unidad = 1 m |
| Calibración manual de lentes | IMPLEMENTED · PENDING DEVICE TEST | En vivo en B; en A/C se escribe al SDK |
| Monitor de rendimiento + CSV | IMPLEMENTED · PENDING DEVICE TEST | |
| Informe del teléfono | IMPLEMENTED · PENDING DEVICE TEST | |
| Prueba guiada (15 preguntas) + resultados | IMPLEMENTED · PENDING DEVICE TEST | |
| Selección de frecuencia de pantalla | IMPLEMENTED · PENDING DEVICE TEST | Solo ofrece los modos que el panel reporta |
| Manos | NOT IMPLEMENTED | Fase posterior |
| Física e interacción con objetos | NOT IMPLEMENTED | Fase posterior |
| Passthrough (ver el mundo real) | NOT IMPLEMENTED | Fase posterior |
| MediaPipe | NOT IMPLEMENTED | No instalado |

## 6. Cómo verifiqué el código sin Unity

- `tools/mathtests`: las mismas 14 pruebas NUnit de `Assets/MRPlatform/Tests`, ejecutadas con
  `dotnet test`. Resultado: **14/14 superadas**.
- `MRP.Runtime` compilado con Roslyn contra:
  - el código fuente real de Input System 1.14.2, XR Management 4.5.4, XR Core Utils 2.6.0,
    ARSubsystems (AR Foundation 6.7.1) y Cardboard XR Plugin 1.36.0;
  - una superficie mínima de URP con firmas copiadas de la rama 6000.0 de Unity-Technologies/Graphics.
  - Resultado: **0 errores**, después de corregir dos errores reales que encontró la compilación
    (sobrecargas en `Settings` y la ambigüedad de `XRSettings` en `CardboardRig`).
- Límite de esa verificación: las DLL del motor disponibles fuera de Unity son de 2021.3.
  Tres miembros exclusivos de Unity 6 (`Resolution.refreshRateRatio`,
  `FrameTiming.cpuMainThreadFrameTime` y `cpuRenderThreadFrameTime`) los comprobé contra el
  código fuente de Unity 6000.0 (UnityCsReference), no compilando.
- `MRPInstaller.cs` (Editor): sin errores de sintaxis. Comprobé sus APIs del Editor contra el código fuente
  de Unity 6000.0, pero no lo compilé: `UnityEditor.dll` solo existe dentro del editor.
- **Compilar no es funcionar.** La validación real es la de la §7.

## 7. Prueba física (lo que falta y lo que necesito de ti)

1. Compila e instala siguiendo [GUIA_INSTALACION.md](GUIA_INSTALACION.md).
2. Genera el **Informe del teléfono**.
3. Prueba los modos **A**, **B** y **C** con el visor. En cada uno, haz la **Prueba guiada** completa y deja pasar al menos 5 minutos.
4. Envíame:
   - `informe_telefono_*.txt`
   - `resultados_*.txt` (uno por modo)
   - `rendimiento_*.csv`
   - si algo se cierra o se pone negro: la salida de `adb logcat -s Unity`
5. Con esos archivos lleno el informe de abajo con datos reales. No se avanza hasta tenerlos.

### Plantilla de informe de prueba

```
Nombre:         Fase 0 — Modo _
Archivos:       Assets/MRPlatform/...
Implementación: (resumen)
Dispositivo:    NO MEDIDO
Android:        NO MEDIDO
Unity:          NO MEDIDO (≥ 6000.0.58f2)
APK:            NO GENERADO AÚN (lo compila el usuario)
Prueba:         Prueba guiada + 5 min de sesión
Resultado:      PENDING DEVICE TEST
FPS:            NO MEDIDO
Latencia:       NO MEDIDA (solo habrá estimación, rotulada)
Errores:        —
Pendientes:     Ejecución física
Estado:         PENDING DEVICE TEST
```

## Resultados del teléfono real (20/12/2026, v0.1)

Observado por el usuario en su teléfono con el visor VR Shinecon (captura del menú):

- `ArCoreApk.checkAvailability` = **UNSUPPORTED_DEVICE_NOT_CAPABLE**. Google no certifica este teléfono para ARCore. Por eso **6DoF con ARCore (Modos B y C) NO es posible en este teléfono**. Estado: NOT IMPLEMENTABLE ON THIS DEVICE.
- Algunos botones cerraban la app y otros dejaban la pantalla en negro. Todavía no se sabe la causa exacta, porque la v0.1 no guardaba registro.

Cambios en la v0.2 por estos resultados:
- Los Modos B y C se bloquean si ARCore no es compatible. Antes se intentaban igual.
- Se guarda un registro de sesión (`registro_actual.txt` / `registro_anterior.txt`) y el motivo del último cierre según Android (ApplicationExitInfo). Ambos se comparten desde el menú.
- Nuevo «Modo A + cámara»: passthrough 3DoF con WebCamTexture, con el FOV leído de Camera2. Estado: PROTOTYPE, PENDING DEVICE TEST.
