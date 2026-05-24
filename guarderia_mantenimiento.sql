-- =============================================================================
-- GUARDERÍA CRECERÉ — QUERIES DE MANTENIMIENTO Y SOPORTE (PostgreSQL)
-- Base de datos: db_crecere (Host=localhost, Port=5432, Username=postgres)
-- Uso: ejecutar en psql o DBeaver conectado a la BD de producción.
-- Cada bloque está comentado; NO ejecutar secciones completas sin leer primero.
-- Compatible con PostgreSQL 14+.
-- =============================================================================

-- =============================================================================
-- MIGRACIONES — ejecutar solo UNA VEZ cuando se actualice la aplicación
-- Todos los ALTER / CREATE son idempotentes (comprueban si ya existen antes de actuar).
-- =============================================================================

-- ── v2: Campos de número interno único (F-YYYY-NNNN, N-YYYY-NNNN, P-YYYY-NNNN) ──

DO $$
BEGIN
    -- Columna NumeroFactura en Facturas
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'Facturas' AND column_name = 'NumeroFactura'
    ) THEN
        ALTER TABLE "Facturas" ADD COLUMN "NumeroFactura" VARCHAR(20) NOT NULL DEFAULT '';
    END IF;

    -- Columna NumeroPago en Pagos
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'Pagos' AND column_name = 'NumeroPago'
    ) THEN
        ALTER TABLE "Pagos" ADD COLUMN "NumeroPago" VARCHAR(20) NOT NULL DEFAULT '';
    END IF;

    -- Columna NumeroNotaCredito en NotasCredito
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'NotasCredito' AND column_name = 'NumeroNotaCredito'
    ) THEN
        ALTER TABLE "NotasCredito" ADD COLUMN "NumeroNotaCredito" VARCHAR(20) NOT NULL DEFAULT '';
    END IF;

    -- Columna NumeroFacturaOriginal en NotasCredito
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'NotasCredito' AND column_name = 'NumeroFacturaOriginal'
    ) THEN
        ALTER TABLE "NotasCredito" ADD COLUMN "NumeroFacturaOriginal" VARCHAR(20) NOT NULL DEFAULT '';
    END IF;
END $$;

-- Índices únicos parciales (solo donde el campo no esté vacío)
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Facturas_NumeroFactura"
    ON "Facturas" ("NumeroFactura") WHERE "NumeroFactura" <> '';

CREATE UNIQUE INDEX IF NOT EXISTS "IX_Pagos_NumeroPago"
    ON "Pagos" ("NumeroPago") WHERE "NumeroPago" <> '';

CREATE UNIQUE INDEX IF NOT EXISTS "IX_NotasCredito_NumeroNotaCredito"
    ON "NotasCredito" ("NumeroNotaCredito") WHERE "NumeroNotaCredito" <> '';

-- Asignar números a registros existentes que tengan el campo vacío

-- Facturas: F-{Año}-{Seq 4 dígitos}
WITH cte AS (
    SELECT "Id",
        CONCAT('F-', EXTRACT(YEAR FROM "FechaEmision"), '-',
            LPAD(CAST(ROW_NUMBER() OVER
                (PARTITION BY EXTRACT(YEAR FROM "FechaEmision") ORDER BY "FechaEmision", "Id")
            AS TEXT), 4, '0')) AS "Numero"
    FROM "Facturas" WHERE "NumeroFactura" = ''
)
UPDATE "Facturas" f
SET "NumeroFactura" = cte."Numero"
FROM cte WHERE cte."Id" = f."Id";

-- Pagos: P-{Año}-{Seq 4 dígitos}
WITH cte AS (
    SELECT "Id",
        CONCAT('P-', EXTRACT(YEAR FROM "FechaPago"), '-',
            LPAD(CAST(ROW_NUMBER() OVER
                (PARTITION BY EXTRACT(YEAR FROM "FechaPago") ORDER BY "FechaPago", "Id")
            AS TEXT), 4, '0')) AS "Numero"
    FROM "Pagos" WHERE "NumeroPago" = ''
)
UPDATE "Pagos" p
SET "NumeroPago" = cte."Numero"
FROM cte WHERE cte."Id" = p."Id";

-- Notas de Crédito: N-{Año}-{Seq} + rellenar NumeroFacturaOriginal
WITH cte AS (
    SELECT nc."Id", f."NumeroFactura",
        CONCAT('N-', EXTRACT(YEAR FROM nc."FechaEmision"), '-',
            LPAD(CAST(ROW_NUMBER() OVER
                (PARTITION BY EXTRACT(YEAR FROM nc."FechaEmision") ORDER BY nc."FechaEmision", nc."Id")
            AS TEXT), 4, '0')) AS "Numero"
    FROM "NotasCredito" nc
    JOIN "Facturas" f ON f."Id" = nc."FacturaId"
    WHERE nc."NumeroNotaCredito" = ''
)
UPDATE "NotasCredito" nc
SET "NumeroNotaCredito"     = cte."Numero",
    "NumeroFacturaOriginal" = COALESCE(cte."NumeroFactura", '')
FROM cte WHERE cte."Id" = nc."Id";


-- ── v3: Teléfono de educadora (campo obligatorio agregado en esta versión) ──
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'Educadoras' AND column_name = 'Telefono'
    ) THEN
        ALTER TABLE "Educadoras" ADD COLUMN "Telefono" VARCHAR(20) NOT NULL DEFAULT '';
    END IF;
END $$;


-- ── v4: Separación del comprobante de pago en tabla dedicada ─────────────
-- Los comprobantes se almacenan ahora como BYTEA nativo en "PagosComprobantes".
-- La tabla "Pagos" pierde las columnas ComprobanteBase64, ComprobanteContentType,
-- ComprobanteNombreArchivo y RutaComprobanteBlob — que ya no se usan.

DO $$
BEGIN
    -- 1. Crear la tabla nueva solo si no existe
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.tables WHERE table_name = 'PagosComprobantes'
    ) THEN
        CREATE TABLE "PagosComprobantes" (
            "Id"             SERIAL        NOT NULL,
            "PagoId"         INTEGER       NOT NULL,
            "Datos"          BYTEA         NOT NULL,
            "ContentType"    VARCHAR(100)  NOT NULL,
            "NombreArchivo"  VARCHAR(260)  NOT NULL,
            "FechaSubida"    TIMESTAMP     NOT NULL DEFAULT NOW(),
            CONSTRAINT "PK_PagosComprobantes" PRIMARY KEY ("Id"),
            CONSTRAINT "FK_PagosComprobantes_Pagos_PagoId"
                FOREIGN KEY ("PagoId") REFERENCES "Pagos" ("Id") ON DELETE CASCADE
        );
        CREATE UNIQUE INDEX "IX_PagosComprobantes_PagoId" ON "PagosComprobantes" ("PagoId");
    END IF;

    -- 2. Eliminar columnas obsoletas de Pagos si aún existen
    IF EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'Pagos' AND column_name = 'ComprobanteBase64'
    ) THEN
        -- NOTA: si necesitas los comprobantes anteriores en Base64, expórtalos antes de continuar.
        ALTER TABLE "Pagos" DROP COLUMN "ComprobanteBase64";
    END IF;

    IF EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'Pagos' AND column_name = 'ComprobanteContentType'
    ) THEN
        ALTER TABLE "Pagos" DROP COLUMN "ComprobanteContentType";
    END IF;

    IF EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'Pagos' AND column_name = 'ComprobanteNombreArchivo'
    ) THEN
        ALTER TABLE "Pagos" DROP COLUMN "ComprobanteNombreArchivo";
    END IF;

    IF EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'Pagos' AND column_name = 'RutaComprobanteBlob'
    ) THEN
        ALTER TABLE "Pagos" DROP COLUMN "RutaComprobanteBlob";
    END IF;
END $$;


-- ── v5: NumeroFacturaOriginal en Pagos ────────────────────────────────────
-- Se guarda al momento del pago para no hacer JOIN en el recibo
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'Pagos' AND column_name = 'NumeroFacturaOriginal'
    ) THEN
        ALTER TABLE "Pagos" ADD COLUMN "NumeroFacturaOriginal" VARCHAR(20) NOT NULL DEFAULT '';
    END IF;
END $$;


-- ── v6: Campos DGII en NotasCredito ──────────────────────────────────────
-- Las notas de crédito e-CF también se envían a la DGII igual que las facturas
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'NotasCredito' AND column_name = 'CodigoSeguridad'
    ) THEN
        ALTER TABLE "NotasCredito" ADD COLUMN "CodigoSeguridad" TEXT NULL;
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'NotasCredito' AND column_name = 'KeyXml'
    ) THEN
        ALTER TABLE "NotasCredito" ADD COLUMN "KeyXml" TEXT NULL;
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'NotasCredito' AND column_name = 'RespuestaDGII'
    ) THEN
        ALTER TABLE "NotasCredito" ADD COLUMN "RespuestaDGII" TEXT NULL;
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'NotasCredito' AND column_name = 'EstadoEnvioDGII'
    ) THEN
        ALTER TABLE "NotasCredito" ADD COLUMN "EstadoEnvioDGII" INTEGER NOT NULL DEFAULT 0;
        -- 0 = Pendiente
    END IF;
END $$;


-- =============================================================================
-- AUTENTICACIÓN Y USUARIOS
-- =============================================================================

-- Ver todos los usuarios del sistema con rol y estado
SELECT u."Id",
       u."Nombre", u."Apellido", u."Email",
       CASE u."Rol"
           WHEN 0 THEN 'Administrador'
           WHEN 1 THEN 'Educadora'
           WHEN 2 THEN 'Padre'
       END AS "Rol",
       u."Activo", u."FechaCreacion", u."UltimoAcceso"
FROM "Usuarios" u
ORDER BY u."Rol", u."Nombre";

-- Crear un nuevo Administrador de emergencia (si no se puede acceder al panel)
-- Hash de ejemplo: Admin@2025! con BCrypt costo 11 — GENERAR UN HASH NUEVO desde la app
-- Roles: 0=Administrador  1=Educadora  2=Padre
INSERT INTO "Usuarios" ("Nombre", "Apellido", "Email", "PasswordHash", "Rol", "Activo", "FechaCreacion")
VALUES (
    'Nombre',                  -- cambiar
    'Apellido',                -- cambiar
    'correo@ejemplo.com',      -- cambiar (debe ser único)
    '$2a$11$rSb26fpq/6XzBspb0UNliOpPfp7gJqT9JLytZXqQIWcpbQZicsiBG', -- Admin@2025!
    0,                         -- 0 = Administrador
    TRUE,
    NOW()
);

-- Crear una Educadora manualmente (alternativa al panel admin)
-- Luego asignar grupos desde Admin → Grupos en el sistema
DO $$
DECLARE v_usuario_id INTEGER;
BEGIN
    INSERT INTO "Usuarios" ("Nombre", "Apellido", "Email", "PasswordHash", "Rol", "Activo", "FechaCreacion")
    VALUES (
        'Nombre',
        'Apellido',
        'educadora@ejemplo.com',   -- cambiar
        '$2a$11$rSb26fpq/6XzBspb0UNliOpPfp7gJqT9JLytZXqQIWcpbQZicsiBG',
        1, TRUE, NOW()
    )
    RETURNING "Id" INTO v_usuario_id;

    INSERT INTO "Educadoras" ("UsuarioId", "Telefono", "FechaCreacion")
    VALUES (v_usuario_id, '809-555-0000', NOW());
END $$;

-- Cambiar contraseña de un usuario
-- IMPORTANTE: generar el hash desde la app o una herramienta BCrypt confiable, no inventarlo
UPDATE "Usuarios"
SET "PasswordHash" = '$2a$11$HASH_AQUI'
WHERE "Email" = 'correo@ejemplo.com';

-- Desbloquear (activar) un usuario
UPDATE "Usuarios" SET "Activo" = TRUE WHERE "Email" = 'correo@ejemplo.com';

-- Desactivar un usuario sin eliminarlo
UPDATE "Usuarios" SET "Activo" = FALSE WHERE "Email" = 'correo@ejemplo.com';

-- Limpiar token de reset si un usuario quedó con token vencido y no puede iniciar sesión
UPDATE "Usuarios"
SET "TokenResetPassword"   = NULL,
    "TokenResetExpiracion" = NULL
WHERE "Email" = 'correo@ejemplo.com';


-- =============================================================================
-- PADRES — VERIFICACIÓN DE CUENTAS
-- EstadoVerificacion: 0=Pendiente | 1=EmailVerificado | 2=Verificado
-- =============================================================================

-- Ver estado de verificación de todos los padres
SELECT u."Nombre" || ' ' || u."Apellido" AS "Padre",
       u."Email", p."Telefono",
       CASE p."EstadoVerificacion"
           WHEN 0 THEN 'Pendiente (no verificó email)'
           WHEN 1 THEN 'Email verificado (esperando aprobación admin)'
           WHEN 2 THEN 'Verificado y activo'
       END AS "Estado",
       p."FechaCreacion", p."FechaVerificacion"
FROM "Padres" p
JOIN "Usuarios" u ON u."Id" = p."UsuarioId"
ORDER BY p."EstadoVerificacion", p."FechaCreacion" DESC;

-- Volver un padre al estado "Email verificado" (útil en pruebas)
UPDATE "Padres"
SET "EstadoVerificacion" = 1,
    "FechaVerificacion"  = NULL
WHERE "UsuarioId" = (SELECT "Id" FROM "Usuarios" WHERE "Email" = 'correo_del_padre@ejemplo.com');

-- Marcar email como verificado manualmente (si el SMTP no está configurado)
UPDATE "Padres"
SET "EstadoVerificacion" = 1,
    "TokenVerificacion"  = NULL,
    "TokenExpiracion"    = NULL
WHERE "UsuarioId" = (SELECT "Id" FROM "Usuarios" WHERE "Email" = 'correo_del_padre@ejemplo.com');

-- Aprobar manualmente la cuenta de un padre (mismo efecto que el botón "Verificar" del admin)
UPDATE "Padres"
SET "EstadoVerificacion" = 2,
    "FechaVerificacion"  = NOW()
WHERE "UsuarioId" = (SELECT "Id" FROM "Usuarios" WHERE "Email" = 'correo_del_padre@ejemplo.com');

-- Ver padres con token de verificación de email aún pendiente
SELECT u."Nombre" || ' ' || u."Apellido" AS "Padre",
       u."Email",
       p."TokenExpiracion",
       CASE WHEN p."TokenExpiracion" < NOW() THEN 'EXPIRADO' ELSE 'Vigente' END AS "EstadoToken"
FROM "Padres" p
JOIN "Usuarios" u ON u."Id" = p."UsuarioId"
WHERE p."TokenVerificacion" IS NOT NULL;


-- =============================================================================
-- NIÑOS Y GRUPOS
-- Nota: la tanda activa de un niño se obtiene a través de la tabla "Inscripciones".
-- =============================================================================

-- Ver todos los niños con grupo, tanda activa y padre
SELECT n."Id",
       n."Nombre" || ' ' || n."Apellido" AS "Nino",
       n."FechaNacimiento",
       (EXTRACT(YEAR FROM AGE(CURRENT_DATE, n."FechaNacimiento")) * 12
        + EXTRACT(MONTH FROM AGE(CURRENT_DATE, n."FechaNacimiento")))::INTEGER AS "EdadMeses",
       g."Nombre" AS "Grupo",
       t."Nombre" AS "Tanda",
       u."Nombre" || ' ' || u."Apellido" AS "Padre",
       n."Activo"
FROM "Ninos" n
LEFT JOIN "Grupos" g ON g."Id" = n."GrupoId"
-- La tanda activa se obtiene por la inscripción activa más reciente
LEFT JOIN LATERAL (
    SELECT i."TandaId"
    FROM "Inscripciones" i
    WHERE i."NinoId" = n."Id" AND i."Activo" = TRUE
    ORDER BY i."Id" DESC
    LIMIT 1
) ins ON TRUE
LEFT JOIN "Tandas" t ON t."Id" = ins."TandaId"
JOIN "Padres" p     ON p."Id" = n."PadreId"
JOIN "Usuarios" u   ON u."Id" = p."UsuarioId"
ORDER BY g."Nombre", n."Nombre";

-- Ver niños activos sin grupo asignado (posible error de configuración)
SELECT n."Id",
       n."Nombre" || ' ' || n."Apellido" AS "Nino",
       n."FechaNacimiento",
       (EXTRACT(YEAR FROM AGE(CURRENT_DATE, n."FechaNacimiento")) * 12
        + EXTRACT(MONTH FROM AGE(CURRENT_DATE, n."FechaNacimiento")))::INTEGER AS "EdadMeses"
FROM "Ninos" n
WHERE n."GrupoId" IS NULL AND n."Activo" = TRUE;

-- Cambiar el grupo de un niño manualmente
UPDATE "Ninos"
SET "GrupoId" = (SELECT "Id" FROM "Grupos" WHERE "Nombre" = 'Caminantes')
WHERE "Id" = 1; -- cambiar por el Id real del niño

-- Cambiar la tanda activa de un niño: actualizar la inscripción activa
UPDATE "Inscripciones"
SET "TandaId" = (SELECT "Id" FROM "Tandas" WHERE "Nombre" = 'Extendida')
WHERE "NinoId" = 1 AND "Activo" = TRUE; -- cambiar por el Id real del niño

-- Desactivar un niño (no se elimina, solo se oculta)
UPDATE "Ninos" SET "Activo" = FALSE WHERE "Id" = 1;


-- =============================================================================
-- ASISTENCIA Y CHECK-IN/OUT
-- Nota: la tabla se llama "Asistencias" (entidad AsistenciaDiaria).
-- Estado: 0=Presente | 1=Ausente | 2=TardanzaEntrada | 3=SalidaTemprana
-- =============================================================================

-- Ver la asistencia de HOY de todos los niños
SELECT n."Nombre" || ' ' || n."Apellido" AS "Nino",
       g."Nombre" AS "Grupo",
       a."HoraEntrada", a."HoraSalida",
       CASE a."Estado"
           WHEN 0 THEN 'Presente'
           WHEN 1 THEN 'Ausente'
           WHEN 2 THEN 'Tardanza entrada'
           WHEN 3 THEN 'Salida temprana'
       END AS "Estado"
FROM "Asistencias" a
JOIN "Ninos" n       ON n."Id" = a."NinoId"
LEFT JOIN "Grupos" g ON g."Id" = n."GrupoId"
WHERE a."Fecha" = CURRENT_DATE
ORDER BY g."Nombre", n."Nombre";

-- Corregir la hora de entrada de un niño (si se registró mal hoy)
UPDATE "Asistencias"
SET "HoraEntrada" = '07:30:00'
WHERE "NinoId" = 1                  -- cambiar por el Id real
  AND "Fecha"  = CURRENT_DATE;

-- Registrar salida manual para un niño que no hizo check-out
UPDATE "Asistencias"
SET "HoraSalida" = '13:00:00'
WHERE "NinoId"    = 1               -- cambiar por el Id real
  AND "Fecha"     = CURRENT_DATE
  AND "HoraSalida" IS NULL;


-- =============================================================================
-- FACTURAS Y PAGOS
-- EstadoPago: 0=Pendiente | 1=Pagada | 2=Vencida | 3=Anulada
-- =============================================================================

-- Ver todas las facturas con su estado
SELECT f."Id", f."NumeroFactura", f."NumeroComprobante",
       u."Nombre" || ' ' || u."Apellido" AS "Padre",
       n."Nombre" || ' ' || n."Apellido" AS "Nino",
       f."Mes", f."Anio", f."Total",
       CASE f."EstadoPago"
           WHEN 0 THEN 'Pendiente'
           WHEN 1 THEN 'Pagada'
           WHEN 2 THEN 'Vencida'
           WHEN 3 THEN 'Anulada'
       END AS "EstadoPago",
       f."FechaEmision", f."FechaVencimiento"
FROM "Facturas" f
JOIN "Padres" p   ON p."Id" = f."PadreId"
JOIN "Usuarios" u ON u."Id" = p."UsuarioId"
JOIN "Ninos" n    ON n."Id" = f."NinoId"
ORDER BY f."FechaEmision" DESC;

-- Ver facturas pendientes que ya están vencidas
SELECT f."NumeroFactura", f."NumeroComprobante",
       u."Nombre" || ' ' || u."Apellido" AS "Padre",
       u."Email",
       f."Total", f."FechaVencimiento",
       (CURRENT_DATE - f."FechaVencimiento"::DATE) AS "DiasVencida"
FROM "Facturas" f
JOIN "Padres" p   ON p."Id" = f."PadreId"
JOIN "Usuarios" u ON u."Id" = p."UsuarioId"
WHERE f."EstadoPago" = 0
  AND f."FechaVencimiento" < NOW()
ORDER BY "DiasVencida" DESC;

-- Anular una factura manualmente (solo si no está pagada)
UPDATE "Facturas"
SET "EstadoPago" = 3       -- 3 = Anulada
WHERE "Id" = 1
  AND "EstadoPago" <> 1;   -- no se puede anular si ya está pagada

-- Marcar una factura como pagada manualmente (efectivo o error de sistema)
-- Usar con cautela — no genera comprobante ni pago asociado en el sistema
UPDATE "Facturas"
SET "EstadoPago" = 1        -- 1 = Pagada
WHERE "NumeroComprobante" = 'E31XXXXXXXXXXXX';  -- cambiar por el NCF real

-- Ver pagos pendientes de validación por el administrador
SELECT pg."Id", pg."NumeroPago", f."NumeroFactura",
       u."Nombre" || ' ' || u."Apellido" AS "Padre",
       pg."FechaPago", pg."Monto", pg."MetodoPago", pg."ReferenciaBancaria",
       CASE WHEN EXISTS (
           SELECT 1 FROM "PagosComprobantes" c WHERE c."PagoId" = pg."Id"
       ) THEN 'Con comprobante' ELSE 'Sin comprobante' END AS "Comprobante",
       CASE WHEN pg."ValidadoPorAdminId" IS NULL AND pg."Rechazado" = FALSE THEN 'Pendiente'
            WHEN pg."Rechazado" = TRUE                                      THEN 'Rechazado'
            ELSE 'Validado' END AS "Estado"
FROM "Pagos" pg
JOIN "Facturas" f ON f."Id" = pg."FacturaId"
JOIN "Padres" p   ON p."Id" = f."PadreId"
JOIN "Usuarios" u ON u."Id" = p."UsuarioId"
WHERE pg."ValidadoPorAdminId" IS NULL AND pg."Rechazado" = FALSE
ORDER BY pg."FechaPago";

-- Eliminar una factura duplicada (solo si no tiene pagos ni notas de crédito)
-- Ejecutar primero el SELECT para verificar, luego los DELETE en orden
DELETE FROM "DetallesFactura" WHERE "FacturaId" = 1;
DELETE FROM "NotasCredito"    WHERE "FacturaId" = 1;
DELETE FROM "Pagos"           WHERE "FacturaId" = 1;
DELETE FROM "Facturas"        WHERE "Id" = 1;

-- Ver todas las notas de crédito emitidas
SELECT nc."Id", nc."NumeroNotaCredito",
       nc."NumeroComprobante"              AS "NCF_NotaCredito",
       nc."NumeroFacturaOriginal"          AS "FacturaAfectada",
       n."Nombre" || ' ' || n."Apellido"  AS "Nino",
       u."Nombre" || ' ' || u."Apellido"  AS "Padre",
       nc."Monto", nc."Motivo", nc."FechaEmision",
       ua."Nombre" || ' ' || ua."Apellido" AS "GeneradaPor"
FROM "NotasCredito" nc
JOIN "Facturas" f    ON f."Id"  = nc."FacturaId"
JOIN "Ninos" n       ON n."Id"  = f."NinoId"
JOIN "Padres" p      ON p."Id"  = f."PadreId"
JOIN "Usuarios" u    ON u."Id"  = p."UsuarioId"
LEFT JOIN "Usuarios" ua ON ua."Id" = nc."GeneradaPorAdminId"
ORDER BY nc."FechaEmision" DESC;

-- Ver notas de crédito de una factura específica
SELECT nc."NumeroNotaCredito", nc."Monto", nc."Motivo", nc."FechaEmision"
FROM "NotasCredito" nc
JOIN "Facturas" f ON f."Id" = nc."FacturaId"
WHERE f."NumeroComprobante" = 'E3100000001';  -- cambiar por el NCF deseado

-- Total acreditado vs saldo efectivo por factura (útil para auditoría)
SELECT f."NumeroFactura", f."NumeroComprobante",
       f."Total"                                 AS "TotalFactura",
       COALESCE(SUM(nc."Monto"), 0)              AS "TotalAcreditado",
       f."Total" - COALESCE(SUM(nc."Monto"), 0)  AS "SaldoEfectivo"
FROM "Facturas" f
LEFT JOIN "NotasCredito" nc ON nc."FacturaId" = f."Id"
WHERE f."EstadoPago" = 1   -- solo facturas pagadas
GROUP BY f."Id", f."NumeroFactura", f."NumeroComprobante", f."Total"
HAVING COALESCE(SUM(nc."Monto"), 0) > 0
ORDER BY f."NumeroFactura";


-- =============================================================================
-- ELIMINAR FACTURAS DE UN MES PARA VOLVER A GENERARLAS (facturación masiva)
-- Útil durante pruebas o si las facturas se generaron con datos incorrectos.
-- ADVERTENCIA: elimina también los pagos y detalles vinculados.
-- NO USAR si hay pagos reales aprobados — solo en ambiente de pruebas.
-- Ajustar los valores de mes_borrar y anio_borrar antes de ejecutar.
-- =============================================================================

-- Para usar en psql: \set mes_borrar 5
-- Para usar en psql: \set anio_borrar 2026
-- Luego usar :mes_borrar y :anio_borrar en las queries.
-- Si prefieres, reemplaza directamente los valores numéricos en cada query.

-- PASO 1: Verificar qué se va a borrar antes de ejecutar los DELETE
-- (reemplazar 5 y 2026 con el mes y año deseados)
SELECT f."Id", f."NumeroFactura",
       n."Nombre" || ' ' || n."Apellido" AS "Nino",
       u."Nombre" || ' ' || u."Apellido" AS "Padre",
       f."Total",
       CASE f."EstadoPago"
           WHEN 0 THEN 'Pendiente' WHEN 1 THEN 'Pagada'
           WHEN 2 THEN 'Vencida'   WHEN 3 THEN 'Anulada'
       END AS "EstadoPago"
FROM "Facturas" f
JOIN "Ninos" n    ON n."Id" = f."NinoId"
JOIN "Padres" p   ON p."Id" = f."PadreId"
JOIN "Usuarios" u ON u."Id" = p."UsuarioId"
WHERE f."Mes" = 5 AND f."Anio" = 2026;  -- <-- AJUSTAR

-- PASO 2: Eliminar comprobantes de los pagos vinculados
-- Nota: PostgreSQL no permite JOIN en USING — se listan las tablas con coma y las condiciones van en WHERE
DELETE FROM "PagosComprobantes" pc
USING "Pagos" pg, "Facturas" f
WHERE pc."PagoId" = pg."Id"
  AND pg."FacturaId" = f."Id"
  AND f."Mes" = 5 AND f."Anio" = 2026;  -- <-- AJUSTAR

-- PASO 3: Eliminar pagos vinculados
DELETE FROM "Pagos" pg
USING "Facturas" f
WHERE f."Id" = pg."FacturaId"
  AND f."Mes" = 5 AND f."Anio" = 2026;  -- <-- AJUSTAR

-- PASO 4: Eliminar notas de crédito vinculadas
DELETE FROM "NotasCredito" nc
USING "Facturas" f
WHERE f."Id" = nc."FacturaId"
  AND f."Mes" = 5 AND f."Anio" = 2026;  -- <-- AJUSTAR

-- PASO 5: Eliminar los detalles (líneas) de las facturas
DELETE FROM "DetallesFactura" df
USING "Facturas" f
WHERE f."Id" = df."FacturaId"
  AND f."Mes" = 5 AND f."Anio" = 2026;  -- <-- AJUSTAR

-- PASO 6: Eliminar las facturas
DELETE FROM "Facturas" WHERE "Mes" = 5 AND "Anio" = 2026;  -- <-- AJUSTAR

-- PASO 7: Confirmar que quedaron eliminadas (debe retornar 0)
SELECT COUNT(*) AS "FacturasRestantes" FROM "Facturas"
WHERE "Mes" = 5 AND "Anio" = 2026;  -- <-- AJUSTAR


-- =============================================================================
-- NOTIFICACIONES
-- =============================================================================

-- Ver las notificaciones no leídas de un usuario específico
SELECT n."Id", n."Titulo", n."Mensaje", n."FechaCreacion"
FROM "Notificaciones" n
JOIN "Usuarios" u ON u."Id" = n."UsuarioDestinoId"
WHERE u."Email" = 'correo@ejemplo.com'
  AND n."Leida" = FALSE
ORDER BY n."FechaCreacion" DESC;

-- Limpiar notificaciones leídas con más de 30 días (mantenimiento rutinario)
DELETE FROM "Notificaciones"
WHERE "Leida" = TRUE
  AND "FechaCreacion" < NOW() - INTERVAL '30 days';

-- Ver configuración de canales activos por tipo de evento
SELECT cn."TipoEvento", te."Nombre" AS "Evento", te."Descripcion",
       cn."CanalDashboard", cn."CanalEmail", cn."CanalWhatsApp"
FROM "ConfiguracionesNotificacion" cn
JOIN "TiposEvento" te ON te."Id" = cn."TipoEvento"
ORDER BY cn."TipoEvento";

-- Activar o desactivar un canal para un tipo de evento
-- Ejemplo: activar email para el evento 3 (Recordatorio salida)
UPDATE "ConfiguracionesNotificacion"
SET "CanalEmail" = TRUE
WHERE "TipoEvento" = 3;

-- Insertar evento 11 (Padre verificado) si la BD fue creada antes de esta versión
DO $$
DECLARE v_config_id INTEGER;
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM "ConfiguracionesNotificacion" WHERE "TipoEvento" = 11
    ) THEN
        INSERT INTO "ConfiguracionesNotificacion" ("TipoEvento","CanalDashboard","CanalEmail","CanalWhatsApp")
        VALUES (11, TRUE, TRUE, FALSE)
        RETURNING "Id" INTO v_config_id;

        INSERT INTO "PlantillasNotificacion" ("ConfiguracionNotificacionId","TipoEvento","Canal","Asunto","Cuerpo")
        VALUES
            (v_config_id, 11, 1,
                'Su cuenta fue aprobada',
                '{{NombrePadre}}, su cuenta en Creceré ha sido aprobada. Ya puede registrar a sus hijos.'),
            (v_config_id, 11, 2,
                'Su cuenta fue aprobada — Creceré',
                E'Hola {{NombrePadre}},\n\nSu cuenta en Creceré ha sido aprobada por el administrador.\n\nYa puede iniciar sesión y usar todas las funciones del sistema.\n\nBienvenido a Creceré.');
    END IF;
END $$;

-- Insertar evento 12 (Nota de crédito emitida) si la BD fue creada antes de esta versión
DO $$
DECLARE v_config_id INTEGER;
BEGIN
    IF NOT EXISTS (SELECT 1 FROM "TiposEvento" WHERE "Id" = 12) THEN
        INSERT INTO "TiposEvento" ("Id", "Nombre", "Descripcion")
        VALUES (12, 'NotaCreditoEmitida', 'Se emitió una nota de crédito sobre una factura pagada');
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM "ConfiguracionesNotificacion" WHERE "TipoEvento" = 12
    ) THEN
        INSERT INTO "ConfiguracionesNotificacion" ("TipoEvento","CanalDashboard","CanalEmail","CanalWhatsApp")
        VALUES (12, TRUE, TRUE, FALSE)
        RETURNING "Id" INTO v_config_id;

        INSERT INTO "PlantillasNotificacion" ("ConfiguracionNotificacionId","TipoEvento","Canal","Asunto","Cuerpo")
        VALUES
            (v_config_id, 12, 1,
                'Nota de crédito emitida — {{NumeroComprobante}}',
                'Se emitió una nota de crédito de ${{Monto}} sobre la factura {{NumeroFacturaOriginal}}. Motivo: {{Motivo}}.'),
            (v_config_id, 12, 2,
                'Nota de crédito emitida — Creceré',
                E'Hola,\nSe emitió una nota de crédito con los siguientes datos:\n\n  • NCF Nota de Crédito: {{NumeroComprobante}}\n  • Factura original:    {{NumeroFacturaOriginal}}\n  • Monto acreditado:   ${{Monto}}\n  • Motivo:              {{Motivo}}\n\nPuede consultar el detalle en el portal de Creceré.');
    END IF;
END $$;


-- =============================================================================
-- AGREGAR UN NUEVO TIPO DE EVENTO DE NOTIFICACIÓN
-- Ejecutar los pasos en orden cuando sea necesario.
-- Los IDs 1-12 están reservados. Consultar el próximo disponible:
--   SELECT MAX("Id") + 1 AS "ProximoId" FROM "TiposEvento";
-- Canal: 1=Dashboard  2=Email  3=WhatsApp
-- Placeholders disponibles: {{NombrePadre}}, {{NombreNino}}, {{Hora}}, {{Monto}},
--   {{FechaVencimiento}}, {{NumeroComprobante}}, {{NumeroFacturaOriginal}}, {{Motivo}}
-- =============================================================================

DO $$
DECLARE v_config_id INTEGER;
BEGIN
    -- PASO 1: Registrar el tipo de evento (cambiar Id y valores)
    IF NOT EXISTS (SELECT 1 FROM "TiposEvento" WHERE "Id" = 13) THEN
        INSERT INTO "TiposEvento" ("Id", "Nombre", "Descripcion")
        VALUES (13, 'NombreInterno', 'Descripción visible en el panel de notificaciones');
    END IF;

    -- PASO 2: Configurar qué canales estarán activos
    IF NOT EXISTS (
        SELECT 1 FROM "ConfiguracionesNotificacion" WHERE "TipoEvento" = 13
    ) THEN
        INSERT INTO "ConfiguracionesNotificacion" ("TipoEvento","CanalDashboard","CanalEmail","CanalWhatsApp")
        VALUES (13, TRUE, TRUE, FALSE)
        RETURNING "Id" INTO v_config_id;

        -- PASO 3: Crear plantillas de mensaje para cada canal activo
        INSERT INTO "PlantillasNotificacion" ("ConfiguracionNotificacionId","TipoEvento","Canal","Asunto","Cuerpo")
        VALUES
            (v_config_id, 13, 1, 'Título en el dashboard', 'Mensaje para {{NombrePadre}}.'),
            (v_config_id, 13, 2, 'Asunto del correo', E'Hola {{NombrePadre}},\n\nCuerpo del correo.\n\nSaludos,\nCreceré.');
    END IF;
END $$;


-- =============================================================================
-- CONFIGURACIÓN DEL SISTEMA
-- La tabla se llama "Configuraciones" (no "ConfiguracionSistema")
-- =============================================================================

-- Ver toda la configuración actual agrupada por categoría
SELECT "Clave", "Valor", "Descripcion", "Grupo"
FROM "Configuraciones"
ORDER BY "Grupo", "Clave";

-- Ver solo la configuración de SMTP (correo saliente)
SELECT "Clave", "Valor"
FROM "Configuraciones"
WHERE "Clave" LIKE 'Email.Smtp.%'
ORDER BY "Clave";

-- Actualizar un parámetro de configuración desde SQL
-- Ejemplo: cambiar el costo de horas extra
UPDATE "Configuraciones"
SET "Valor" = '4.00'
WHERE "Clave" = 'HoraExtra.CostoPor30Min';

-- Configurar SMTP directamente desde SQL (si no se puede acceder al panel admin)
UPDATE "Configuraciones" SET "Valor" = 'smtp.gmail.com'      WHERE "Clave" = 'Email.Smtp.Host';
UPDATE "Configuraciones" SET "Valor" = '587'                 WHERE "Clave" = 'Email.Smtp.Puerto';
UPDATE "Configuraciones" SET "Valor" = 'cuenta@gmail.com'    WHERE "Clave" = 'Email.Smtp.Usuario';
UPDATE "Configuraciones" SET "Valor" = 'app_password_aqui'   WHERE "Clave" = 'Email.Smtp.Clave';
UPDATE "Configuraciones" SET "Valor" = 'true'                WHERE "Clave" = 'Email.Smtp.Ssl';
UPDATE "Configuraciones" SET "Valor" = 'Creceré'             WHERE "Clave" = 'Email.Smtp.RemitenteNombre';


-- =============================================================================
-- AUDITORÍA
-- Columnas reales: "Fecha", "UsuarioId", "UsuarioNombre", "Accion",
--                  "Entidad", "EntidadId", "Descripcion"
-- No existe columna "Ip" ni "FechaHora" ni "Detalle" — no usarlas.
-- =============================================================================

-- Ver las últimas 50 acciones registradas en el sistema
SELECT a."Fecha",
       a."UsuarioNombre" AS "Usuario",
       CASE u."Rol"
           WHEN 0 THEN 'Administrador'
           WHEN 1 THEN 'Educadora'
           WHEN 2 THEN 'Padre'
           ELSE '(Sistema)'
       END AS "Rol",
       a."Accion", a."Entidad", a."EntidadId", a."Descripcion"
FROM "Auditoria" a
LEFT JOIN "Usuarios" u ON u."Id" = a."UsuarioId"
ORDER BY a."Fecha" DESC
LIMIT 50;

-- Ver todas las acciones de un usuario específico
SELECT a."Fecha", a."Accion", a."Entidad", a."EntidadId", a."Descripcion"
FROM "Auditoria" a
JOIN "Usuarios" u ON u."Id" = a."UsuarioId"
WHERE u."Email" = 'correo@ejemplo.com'
ORDER BY a."Fecha" DESC;

-- Ver intentos de inicio de sesión (detectar accesos sospechosos)
SELECT a."Fecha", a."UsuarioNombre" AS "Usuario", a."Descripcion"
FROM "Auditoria" a
WHERE a."Accion" = 'Login'
ORDER BY a."Fecha" DESC;

-- Limpiar registros de auditoría con más de 1 año (mantenimiento programado)
DELETE FROM "Auditoria"
WHERE "Fecha" < NOW() - INTERVAL '1 year';


-- =============================================================================
-- RESUMEN GENERAL — verificar que el sistema tiene datos correctos
-- =============================================================================

SELECT
    (SELECT COUNT(*) FROM "Usuarios" WHERE "Activo" = TRUE AND "Rol" = 0)          AS "Administradores",
    (SELECT COUNT(*) FROM "Usuarios" WHERE "Activo" = TRUE AND "Rol" = 1)          AS "Educadoras",
    (SELECT COUNT(*) FROM "Usuarios" WHERE "Activo" = TRUE AND "Rol" = 2)          AS "Padres",
    (SELECT COUNT(*) FROM "Padres"   WHERE "EstadoVerificacion" = 2)               AS "PadresVerificados",
    (SELECT COUNT(*) FROM "Ninos"    WHERE "Activo" = TRUE)                        AS "NinosActivos",
    (SELECT COUNT(*) FROM "Facturas" WHERE "EstadoPago" = 0)                       AS "FacturasPendientes",
    (SELECT COUNT(*) FROM "Facturas" WHERE "EstadoPago" = 1)                       AS "FacturasPagadas",
    (SELECT COUNT(*) FROM "Pagos"    WHERE "ValidadoPorAdminId" IS NULL
                                       AND "Rechazado" = FALSE)                    AS "PagosPendientesValidacion";
