# ✂️ Klip — Eliminador de fondos con IA local para Windows

**Klip** es una aplicación de escritorio para Windows diseñada para quitar el fondo de tus imágenes en segundos utilizando inteligencia artificial (**RMBG-1.4**) **100 % local y sin conexión**. No requiere subir fotos a la nube, pagar suscripciones ni instalar dependencias adicionales.

---

## 🎥 Demo


https://github.com/user-attachments/assets/d273d178-f91a-4e07-9943-48d1db501a4f



---

## ✨ Características principales

* **Procesamiento 100 % offline:** Todo el recorte se ejecuta en tu equipo con **ONNX Runtime** (`rmbg14.onnx`), protegiendo la privacidad de tus imágenes.
* **Drag & Drop universal:** Arrastra imágenes directamente desde el **Explorador de Windows** o desde navegadores (**Chrome / Edge**).
* **Interfaz limpia y minimalista:** Splash Screen moderno con retroalimentación en tiempo real de la carga del modelo de IA.
* **Instalador autocontenido (`Self-Contained`):** Incluye el runtime de `.NET 10` y todas las librerías necesarias; no pide permisos de administrador.

---

## 📦 Descarga e instalación

1. Ve a la sección de [**Releases**](https://github.com/leos2e3434/klip/releases) y descarga el instalador más reciente (**`Klip-Setup-1.2.1.exe`**).
2. Ejecuta el archivo y sigue el asistente de instalación.
3. Abre **Klip** desde el Menú Inicio o desde el acceso directo del Escritorio.

---

## ⚠️ Aviso importante: SmartScreen y Antivirus

Como **Klip** es una aplicación independiente y actualmente **no cuenta con un certificado de firma digital comercial** (code signing), es completamente normal que Windows o tu antivirus bloqueen el instalador la primera vez por precaución:

1. **Pantalla azul de Windows SmartScreen (*"Windows protegió su PC"*):**
   * Haz clic en **Más información** y luego en **Ejecutar de todas formas**.
2. **Bloqueo del antivirus (falso positivo):**
   * Si tu antivirus (Windows Defender, Avast, McAfee, etc.) impide ejecutar el instalador o elimina algún archivo durante la instalación, **desactiva temporalmente la protección en tiempo real** mientras instalas **Klip** (o agrega una excepción para la carpeta `%LocalAppData%\Programs\Klip`).
   * Una vez finalizada la instalación, puedes volver a activar tu antivirus con normalidad.

---

## 💻 Requisitos del sistema

* **Sistema operativo:** Windows 10 / 11 (64 bits)
* **Dependencias:** Ninguna (todo el motor `.NET 10` y el modelo `RMBG-1.4` están incluidos en el instalador)
* **Internet:** No requerido

---

## 🛠️ Stack tecnológico

* **C# / WPF (.NET 10)**
* **Microsoft.ML.OnnxRuntime** (`RMBG-1.4`)
* **SixLabors.ImageSharp** `v3.1.11` (Apache 2.0)
* **Inno Setup** (Empaquetado e instalador)
