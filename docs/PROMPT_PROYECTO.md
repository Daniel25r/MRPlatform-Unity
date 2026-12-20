# MR PLATFORM: prompt del proyecto (estado al 20/12/2026, v0.4)

Copia este texto para retomar el proyecto en otro chat o con otra persona.

---

**Proyecto:** MR Platform. Es una app de realidad virtual y mixta para un **teléfono Android dentro de un visor VR Shinecon** (tipo Cardboard), con la cámara trasera destapada. La meta es acercarse lo más posible a la experiencia de unas Meta Quest 3, sin prometer lo que el hardware no puede hacer.

**Repositorio:** https://github.com/Daniel25r/MRPlatform-Unity (rama `main`).

## Cómo está hecho

- **Motor:** Unity 6 LTS (6000.0.58f2), con Universal Render Pipeline (URP 17.0.4).
- **Destino:** Android ARM64, API 26 o superior, OpenGL ES 3, punto de entrada «Activity».
- **Paquetes y versiones fijas:**
  - Google Cardboard XR Plugin 1.36.0
  - AR Foundation / ARCore 6.7.1
  - Input System 1.14.2
  - XR Management 4.5.4
  - uGUI 2.0.0
- **Compilación:** el usuario no puede instalar nada en su ordenador. El APK se genera en **GitHub Actions** con GameCI (`game-ci/unity-builder@v6`, imagen `unityci/editor:ubuntu-6000.0.58f2-android-3`).
  - La licencia Personal de Unity se activa con los secretos `UNITY_EMAIL` y `UNITY_PASSWORD`, de una cuenta creada con correo y contraseña, sin Google.
  - Cada push a `main` compila y deja el APK como artefacto `MRPlatform_Fase0_APK`, que se guarda 30 días.
- **Todo se crea por código:** la escena, los materiales, el mundo y la UI. Los scripts de editor (`MRP.EditorTools.MRPCI.Configure` y `.Build`) configuran el proyecto y compilan en modo headless.
- **Estructura:** `Assets/MRPlatform/`
  - `Math`: modelo de lente de Cardboard y fusión de pose, con 14 pruebas unitarias.
  - `Runtime/Core`: arranque, ajustes y puente a Android.
  - `Runtime/Rendering`: rigs de Cardboard y estéreo, passthrough y viñeta de confort.
  - `Runtime/Tracking`: sensores del teléfono, caminar en el sitio y ARCore.
  - `Runtime/UI`: menú 2D, panel 3D y puntero por mirada.
  - `Runtime/World`: cuarto virtual procedural.
  - `Runtime/Games`: juego Globos.
  - `Runtime/Diagnostics`: informe del teléfono, prueba guiada, rendimiento y registro de fallos.
  - `Editor`: instalador, CI y dependencias Gradle.

## Lo que tiene la app (v0.4)

| Función | Estado |
|---|---|
| Menú 2D con todos los modos y avisos | DEVICE TESTED (se ve en el teléfono) |
| Modo A: VR con Cardboard (mundo virtual, lentes del visor) | DEVICE TESTED (el mundo se ve) |
| Giro de cabeza 3DoF con el sensor de Android (Game Rotation Vector) | IMPLEMENTED, PENDING DEVICE TEST |
| Modo A + cámara: passthrough 3DoF con la cámara trasera (FOV real de Camera2, imagen plana) | PROTOTYPE, PENDING DEVICE TEST |
| Juego Globos (mirar o tocar para reventar, 60 s, récord), en VR y sobre la cámara | IMPLEMENTED, PENDING DEVICE TEST |
| Caminar en el sitio (pasos con el acelerómetro, apagado por defecto) | PROTOTYPE, PENDING DEVICE TEST |
| Viñeta de confort contra el mareo al moverse | IMPLEMENTED, PENDING DEVICE TEST |
| Panel 3D en el visor (recentrar, prueba guiada, calibrar lentes, calidad, jugar) | IMPLEMENTED |
| Informe del teléfono (pantalla, sensores, cámaras, ARCore, térmico) | DEVICE TESTED |
| Registro de fallos + motivo del último cierre (ApplicationExitInfo) + compartir | DEVICE TESTED (detectó un CRASH_NATIVE) |
| Modos B y C (6DoF con ARCore) | NO DISPONIBLE: el teléfono da `UNSUPPORTED_DEVICE_NOT_CAPABLE` |
| Manos virtuales | NOT IMPLEMENTED (siguiente etapa) |

## Límites reales de este teléfono

- **Sin ARCore no hay 6DoF.** La app no puede seguir tus pasos reales por el cuarto. «Caminar en el sitio» es la alternativa.
- **Passthrough plano:** usa una sola cámara, así que no hay profundidad real.
- **Manos:** se pueden detectar en la imagen de la cámara (MediaPipe Hands). La precisión y el retraso dependen del teléfono.

## Reglas del proyecto (Zero Fake Features)

- Prohibido crear funciones falsas o simuladas presentadas como reales.
- Estados de cada función: NOT IMPLEMENTED → PROTOTYPE → SIMULATED → IMPLEMENTED → DEVICE TESTED → HEADSET TESTED → VERIFIED. Ningún estado sube sin pruebas.
- Sin pruebas en el teléfono, la validación física queda como PENDING DEVICE TEST. Nunca se inventan capturas, medidas ni resultados.
- Nada de parámetros ópticos inventados, ni FPS o resoluciones prometidos sin medir.
- No se instala el Meta XR SDK. No se afirma igualar todas las capacidades de Meta Quest 3.
- Versiones fijas: no se actualizan paquetes sin comprobar compatibilidad.

## Fases (13 en total, de la 0 a la 12)

| Fase | Nombre | Estado |
|---|---|---|
| 0 | Auditoría y prueba técnica en el teléfono | EN CURSO (v0.1–v0.4) |
| 1 | Core VR: giro estable, lentes calibradas, 60 FPS medidos, confort | Siguiente |
| 2 | Presencia espacial: entorno, escala real, recentrado, caminar en el sitio | Pendiente |
| 3 | Renderizado avanzado: nitidez por ojo, sombras, perfiles de calidad medidos | Pendiente |
| 4 | Manos: detección con la cámara, manos 3D, pellizco para pulsar y agarrar objetos | Pendiente |
| 5 | Física: agarrar, lanzar y apilar objetos con las manos | Pendiente |
| 6 | Ventanas espaciales: paneles flotantes que se mueven y cambian de tamaño | Pendiente |
| 7 | Realidad mixta: passthrough mejorado, objetos virtuales sobre tu cuarto | Pendiente (sin ARCore: 3DoF) |
| 8 | Audio espacial y comodidad (anti-mareo completo) | Pendiente |
| 9 | Sistema operativo: lanzador de apps, ajustes, inicio tipo Quest | Pendiente |
| 10 | Multimedia y PC: vídeo, 360°/180°, navegador, escritorio del PC | Pendiente |
| 11 | Plataforma de creadores: SDK para crear juegos y apps dentro | Pendiente |
| 12 | Validación final en el visor con medidas reales | Pendiente |

**Siguiente paso:** confirmar en el teléfono que la vista gira (v0.4). Después se cierra la Fase 0 y se empieza la Fase 1, con las manos adelantadas en cuanto el giro sea estable.
