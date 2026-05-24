/**
 * funcionesCustom.js — Funciones JavaScript utilizadas desde Blazor mediante JSInterop.
 * Todas las funciones del sistema se agrupan bajo el namespace `guarderiaApp`.
 */
window.guarderiaApp = {

    /**
     * Realiza el POST al endpoint /api/auth/login y setea la cookie HttpOnly.
     * Retorna true si el login fue exitoso, false si las credenciales son inválidas.
     * Lanza un error si hay un problema de red o el servidor devuelve 5xx.
     *
     * @param {string} email - Correo electrónico del usuario
     * @param {string} password - Contraseña en texto plano
     * @returns {Promise<boolean>}
     */
    login: async function (email, password) {
        try {
            const response = await fetch('/api/auth/login', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ email, password }),
                credentials: 'same-origin' // Necesario para que el browser acepte la cookie HttpOnly
            });

            if (response.ok) {
                return true;
            }

            if (response.status === 401) {
                return false; // Credenciales inválidas
            }

            // Error del servidor
            throw new Error(`Error del servidor: ${response.status}`);
        } catch (error) {
            // Re-lanzar para que Blazor lo capture y muestre "Error de conexión"
            throw error;
        }
    },

    /**
     * Registra un nuevo padre en el sistema mediante POST a /api/auth/registro.
     * Retorna un objeto { exitoso: bool, error: string|null, emailEnviado: bool }.
     * emailEnviado indica si el correo de verificación fue enviado correctamente.
     * Si es false, el SMTP no está configurado y el admin deberá verificar manualmente.
     *
     * @param {string} nombre
     * @param {string} apellido
     * @param {string} email
     * @param {string} password
     * @param {string} telefono
     * @param {string} direccion
     * @returns {Promise<{exitoso: boolean, error: string|null, emailEnviado: boolean}>}
     */
    registro: async function (nombre, apellido, email, password, telefono, direccion) {
        try {
            const response = await fetch('/api/auth/registro', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ nombre, apellido, email, password, telefono, direccion }),
                credentials: 'same-origin'
            });

            if (response.ok) {
                // Parsear el cuerpo para obtener emailEnviado
                let emailEnviado = true;
                try {
                    const data = await response.json();
                    emailEnviado = data.emailEnviado !== false; // true por defecto si no viene
                } catch { /* ignorar si no hay JSON */ }
                return { exitoso: true, error: null, emailEnviado };
            }

            // El servidor devuelve { mensaje: "..." } en caso de error
            let mensajeError = 'No se pudo crear la cuenta.';
            try {
                const data = await response.json();
                mensajeError = data.mensaje || data.message || mensajeError;
            } catch { /* ignorar si no hay JSON */ }

            return { exitoso: false, error: mensajeError, emailEnviado: false };
        } catch (error) {
            throw error;
        }
    },

    /**
     * Cierra la sesión del usuario enviando POST a /api/auth/logout.
     * El servidor elimina la cookie HttpOnly.
     */
    logout: async function () {
        try {
            await fetch('/api/auth/logout', {
                method: 'POST',
                credentials: 'same-origin'
            });
        } catch {
            // Ignorar errores de red en logout — redirigir igual
        }
        window.location.href = '/login';
    },

    /**
     * Descarga un archivo desde una URL segura (blob del servidor).
     * Crea un <a> temporal y simula el click para iniciar la descarga.
     *
     * @param {string} url - URL del endpoint seguro
     * @param {string} nombreArchivo - Nombre sugerido para el archivo descargado
     */
    descargarArchivo: function (url, nombreArchivo) {
        const enlace = document.createElement('a');
        enlace.href = url;
        enlace.download = nombreArchivo;
        document.body.appendChild(enlace);
        enlace.click();
        document.body.removeChild(enlace);
    },

    /**
     * Copia texto al portapapeles del usuario.
     * @param {string} texto - Texto a copiar
     * @returns {Promise<boolean>} true si se copió exitosamente
     */
    copiarAlPortapapeles: async function (texto) {
        try {
            await navigator.clipboard.writeText(texto);
            return true;
        } catch {
            return false;
        }
    },

    /**
     * Hace scroll suave hacia un elemento con el ID dado.
     * @param {string} elementoId - ID del elemento destino
     */
    scrollHacia: function (elementoId) {
        const elemento = document.getElementById(elementoId);
        if (elemento) {
            elemento.scrollIntoView({ behavior: 'smooth', block: 'start' });
        }
    },

    /**
     * Obtiene la hora actual del servidor del cliente (hora local del navegador).
     * Se usa solo para mostrar al usuario; la hora autoritativa se toma siempre del servidor.
     * @returns {string} Hora en formato HH:mm
     */
    obtenerHoraLocal: function () {
        const ahora = new Date();
        return ahora.toLocaleTimeString('es-DO', { hour: '2-digit', minute: '2-digit' });
    },

    /**
     * Descarga un archivo desde un string base64.
     * Usado para exportar Excel/PDF generados en el servidor sin un endpoint dedicado.
     *
     * @param {string} base64 - Contenido del archivo en base64
     * @param {string} nombreArchivo - Nombre con extensión del archivo a descargar
     * @param {string} mimeType - Tipo MIME del archivo (ej. application/vnd.openxmlformats-officedocument.spreadsheetml.sheet)
     */
    /**
     * Envía el token y la nueva contraseña al endpoint /api/auth/reset-password.
     * @param {string} token - Token recibido por correo
     * @param {string} nuevaPassword - Nueva contraseña del usuario
     * @returns {Promise<{exitoso: boolean, error: string|null}>}
     */
    resetPassword: async function (token, nuevaPassword) {
        try {
            const response = await fetch('/api/auth/reset-password', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ token, nuevaPassword }),
                credentials: 'same-origin'
            });

            if (response.ok) return { exitoso: true, error: null };

            let mensajeError = 'No se pudo actualizar la contraseña.';
            try {
                const data = await response.json();
                mensajeError = data.mensaje || mensajeError;
            } catch { /* ignorar */ }

            return { exitoso: false, error: mensajeError };
        } catch (error) {
            throw error;
        }
    },

    descargarBase64: function (base64, nombreArchivo, mimeType) {
        const byteCharacters = atob(base64);
        const byteNumbers = new Uint8Array(byteCharacters.length);
        for (let i = 0; i < byteCharacters.length; i++) {
            byteNumbers[i] = byteCharacters.charCodeAt(i);
        }
        const blob = new Blob([byteNumbers], { type: mimeType });
        const url = URL.createObjectURL(blob);
        const enlace = document.createElement('a');
        enlace.href = url;
        enlace.download = nombreArchivo;
        document.body.appendChild(enlace);
        enlace.click();
        document.body.removeChild(enlace);
        URL.revokeObjectURL(url);
    }
};
