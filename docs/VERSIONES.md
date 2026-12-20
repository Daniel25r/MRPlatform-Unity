# Versiones exactas

Comprobé cada versión en el registro oficial (packages.unity.com) y en el repositorio de Google
antes de fijarla. La instalación no actualiza nada automáticamente: `Packages/manifest.json` (y el menú 1) piden esas versiones exactas.

En la compilación de GitHub se usa la imagen Docker `unityci/editor` de **6000.0.58f2 con Android**; comprobé en Docker Hub que existe.

| Componente | Versión | Por qué esta versión |
|---|---|---|
| Unity Editor | **6000.0.58f2 o más nueva** (Unity 6 LTS) | `package.json` de Cardboard 1.36.0 declara `"unity": "6000.0", "unityRelease": "58f2"` |
| Universal RP (URP) | **17.0.4** | Paquete del núcleo de Unity 6000.0 (`package.json` de la rama 6000.0 de Unity-Technologies/Graphics); el editor lo fija |
| uGUI | **2.0.0** | Paquete del núcleo de Unity 6 |
| Test Framework | **1.4.6** | Para las pruebas NUnit del Editor |
| Google Cardboard XR Plugin | **1.36.0** (`https://github.com/googlevr/cardboard-xr-plugin.git#v1.36.0`) | Última versión con etiqueta; dependencias: inputsystem ≥ 1.7.0, xr.management ≥ 3.2.9, legacyinputhelpers ≥ 2.1.4 |
| AR Foundation | **6.7.1** | Línea 6.x para Unity 6000.0; requiere core-utils 2.6.0 y xr.management ≥ 4.4.0 |
| Google ARCore XR Plugin | **6.7.1** | Debe coincidir con AR Foundation |
| Input System | **1.14.2** | Satisface el mínimo de Cardboard (1.7.0) y de AR Foundation |
| XR Plugin Management | **4.5.4** | Satisface el mínimo de AR Foundation (≥ 4.4.0) |
| Gradle (Android) | La del editor | Unity 6 trae su Gradle/AGP |

Dependencias Android que el menú 2 añade a `mainTemplate.gradle` (sacadas de `sdk/build.gradle`
en github.com/googlevr/cardboard):

```
androidx.appcompat:appcompat:1.6.1
com.google.android.gms:play-services-vision:20.1.3
com.google.android.material:material:1.12.0
com.google.protobuf:protobuf-javalite:3.19.4
```

Ajustes del Player: IL2CPP, solo ARM64, minSdk 26 (lo exige ARCore con OpenGL ES 3),
OpenGL ES 3 (Vulkan con ARCore pide API 29; no lo uso), orientación horizontal izquierda,
`enableFrameTimingStats` activado.

**No instalé ni instalaré**: Meta XR SDK, OpenXR para Android, ni MediaPipe (llega en una fase posterior,
y solo si la base funciona).
