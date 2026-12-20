# Obtener el APK desde GitHub, sin instalar el editor de Unity

GitHub compila el proyecto en sus servidores con [GameCI](https://game.ci) cada vez que hay
cambios en `main`. Tú solo descargas el APK.

Unity exige una licencia incluso para compilar en la nube. La licencia Personal es gratis,
pero hay que generarla **una sola vez** con Unity Hub (el lanzador, ~100 MB, **sin** el editor).

## 1. Generar el archivo de licencia (una vez)

1. Instala **Unity Hub**: https://unity.com/download. El editor **no** hace falta.
2. Abre Unity Hub e inicia sesión con tu cuenta de Unity. Si no tienes, créala; es gratis.
3. Ve a **Preferences (Preferencias) → Licenses (Licencias) → Add (Agregar) → Get a free personal license**.
   Pulsa **Add** aunque ya veas una licencia: ese paso es el que crea el archivo.
4. Busca el archivo `Unity_lic.ulf`:
   - Windows: `C:\ProgramData\Unity\Unity_lic.ulf`
   - Mac: `/Library/Application Support/Unity/Unity_lic.ulf`
   - Linux: `~/.local/share/unity3d/Unity/Unity_lic.ulf`

   Son carpetas ocultas; activa «mostrar archivos ocultos» si no las ves.
5. Abre `Unity_lic.ulf` con el Bloc de notas y copia **todo** su contenido.
6. Después de copiarlo, **cierra sesión en Unity Hub**. Así tu computadora no se queda ocupando la licencia.

## 2. Guardar los secrets en GitHub (una vez)

En https://github.com/Daniel25r/MRPlatform-Unity entra a **Settings → Secrets and variables → Actions → New repository secret**
y crea estos tres:

| Nombre | Valor |
|---|---|
| `UNITY_LICENSE` | Todo el contenido de `Unity_lic.ulf` |
| `UNITY_EMAIL` | El correo de tu cuenta de Unity |
| `UNITY_PASSWORD` | La contraseña de tu cuenta de Unity |

Notas:
- Los secrets solo los ve GitHub Actions; nadie más puede leerlos, ni siquiera en un repositorio público.
- **No los pegues en ningún chat**, tampoco aquí.
- GameCI recomienda una contraseña sin caracteres especiales (solo letras y números). Con símbolos a veces falla la activación.

## 3. Compilar y descargar

1. Ve a la pestaña **Actions** del repositorio → **Compilar APK** → **Run workflow**.
   También se ejecuta solo con cada cambio en `main`.
2. Tarda unos 20–40 minutos la primera vez; luego menos, gracias a la caché.
3. Cuando aparezca la palomita verde ✔, abre la ejecución. Abajo, en **Artifacts**, descarga
   **MRPlatform_Fase0_APK**. Es un `.zip` que contiene el `.apk`.
4. Pasa el `.apk` al teléfono e instálalo. Android pedirá permitir «instalar apps de origen desconocido».

## Si sale una ✘ roja

- **«Faltan secrets del repositorio»**: falta alguno de los tres del paso 2, o tiene otro nombre.
- **Error de activación o licencia**: vuelve a generar el `.ulf` (paso 1) y actualiza `UNITY_LICENSE`.
  Revisa también el correo y la contraseña.
- **Cualquier otro error**: avísame. Puedo leer el log de la ejecución y corregir el proyecto.

## Qué hace el flujo (`.github/workflows/build-apk.yml`)

1. Comprueba que los secrets existen.
2. Ejecuta las pruebas unitarias de la matemática de lentes y fusión (`dotnet test`).
3. Arranque 1 de Unity 6000.0.58f2: `MRP.EditorTools.MRPCI.Configure`. Configura Android, URP,
   XR (Cardboard + ARCore sin autoarranque), Gradle, los materiales y la escena.
4. Arranque 2: `MRP.EditorTools.MRPCI.Build`. Repasa la lista de comprobación y, si todo está ✔, compila el APK.
5. Sube el APK como artifact (se guarda 30 días).

Que GitHub compile el APK no significa que funcione en el visor. La prueba física sigue pendiente (PENDING DEVICE TEST).
