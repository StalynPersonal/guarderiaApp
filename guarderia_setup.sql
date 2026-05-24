-- =============================================================================
-- CRECERÉ — Guardería Infantil
-- Script de creación completa para PostgreSQL
-- Generado: 2026-05-23
--
-- Instrucciones:
--   1. Conectarse como superusuario (root / sasasa)
--   2. Crear la base de datos primero:
--        CREATE DATABASE crecere ENCODING 'UTF8';
--   3. Conectarse a la BD:  \c crecere
--   4. Ejecutar este script completo
--
-- Usuario administrador por defecto:
--   Email:    admin@guarderia.com
--   Password: Admin@2025!
--   ** Cambiar la contraseña en el primer inicio de sesión **
-- =============================================================================

-- =============================================================================
-- PARTE 1: ESQUEMA
-- (Ejecutar conectado a la BD crecere)
-- =============================================================================

CREATE TABLE IF NOT EXISTS "CategoriasAlimento" (
    "Id"          SERIAL        NOT NULL,
    "Nombre"      VARCHAR(100)  NOT NULL,
    "Descripcion" TEXT          NULL,
    "Icono"       TEXT          NULL,
    "Orden"       INTEGER       NOT NULL,
    "Activo"      BOOLEAN       NOT NULL,
    CONSTRAINT "PK_CategoriasAlimento" PRIMARY KEY ("Id")
);

CREATE TABLE IF NOT EXISTS "Configuraciones" (
    "Id"                  SERIAL        NOT NULL,
    "Clave"               VARCHAR(100)  NOT NULL,
    "Valor"               TEXT          NOT NULL,
    "Descripcion"         TEXT          NOT NULL,
    "Tipo"                INTEGER       NOT NULL,
    "Grupo"               VARCHAR(50)   NOT NULL,
    "EsSecreto"           BOOLEAN       NOT NULL,
    "FechaActualizacion"  TIMESTAMP     NOT NULL,
    "ActualizadoPorId"    INTEGER       NULL,
    CONSTRAINT "PK_Configuraciones" PRIMARY KEY ("Id")
);

CREATE TABLE IF NOT EXISTS "TiposEvento" (
    "Id"          INTEGER       NOT NULL,
    "Nombre"      VARCHAR(100)  NOT NULL,
    "Descripcion" VARCHAR(300)  NOT NULL,
    CONSTRAINT "PK_TiposEvento" PRIMARY KEY ("Id")
);

CREATE TABLE IF NOT EXISTS "ConfiguracionesNotificacion" (
    "Id"             SERIAL   NOT NULL,
    "TipoEvento"     INTEGER  NOT NULL,
    "CanalDashboard" BOOLEAN  NOT NULL,
    "CanalEmail"     BOOLEAN  NOT NULL,
    "CanalWhatsApp"  BOOLEAN  NOT NULL,
    CONSTRAINT "PK_ConfiguracionesNotificacion" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_ConfiguracionesNotificacion_TiposEvento"
        FOREIGN KEY ("TipoEvento") REFERENCES "TiposEvento" ("Id") ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS "Tandas" (
    "Id"           SERIAL         NOT NULL,
    "Nombre"       VARCHAR(100)   NOT NULL,
    "HoraEntrada"  TIME           NOT NULL,
    "HoraSalida"   TIME           NOT NULL,
    "CostoMensual" NUMERIC(10,2)  NOT NULL,
    "Activo"       BOOLEAN        NOT NULL,
    CONSTRAINT "PK_Tandas" PRIMARY KEY ("Id")
);

CREATE TABLE IF NOT EXISTS "TiposComprobante" (
    "Id"               SERIAL        NOT NULL,
    "Codigo"           VARCHAR(10)   NOT NULL,
    "Descripcion"      VARCHAR(200)  NOT NULL,
    "SecuencialDesde"  INTEGER       NOT NULL,
    "SecuencialHasta"  INTEGER       NOT NULL,
    "SecuencialActual" INTEGER       NOT NULL,
    "Longitud"         INTEGER       NOT NULL,
    "FechaVencimiento" TIMESTAMP     NULL,
    "Activo"           BOOLEAN       NOT NULL,
    "VisibleParaPadres" BOOLEAN      NOT NULL,
    CONSTRAINT "PK_TiposComprobante" PRIMARY KEY ("Id")
);

CREATE TABLE IF NOT EXISTS "Usuarios" (
    "Id"                   SERIAL        NOT NULL,
    "Nombre"               VARCHAR(100)  NOT NULL,
    "Apellido"             VARCHAR(100)  NOT NULL,
    "Email"                VARCHAR(256)  NOT NULL,
    "PasswordHash"         VARCHAR(512)  NOT NULL,
    "Rol"                  INTEGER       NOT NULL,
    "Activo"               BOOLEAN       NOT NULL,
    "FechaCreacion"        TIMESTAMP     NOT NULL,
    "UltimoAcceso"         TIMESTAMP     NULL,
    "TokenResetPassword"   VARCHAR(64)   NULL,
    "TokenResetExpiracion" TIMESTAMP     NULL,
    CONSTRAINT "PK_Usuarios" PRIMARY KEY ("Id")
);

CREATE TABLE IF NOT EXISTS "Alimentos" (
    "Id"          SERIAL        NOT NULL,
    "CategoriaId" INTEGER       NOT NULL,
    "Nombre"      VARCHAR(200)  NOT NULL,
    "Descripcion" TEXT          NULL,
    "Activo"      BOOLEAN       NOT NULL,
    "Orden"       INTEGER       NOT NULL,
    CONSTRAINT "PK_Alimentos" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Alimentos_CategoriasAlimento_CategoriaId"
        FOREIGN KEY ("CategoriaId") REFERENCES "CategoriasAlimento" ("Id") ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS "PlantillasNotificacion" (
    "Id"                          SERIAL    NOT NULL,
    "ConfiguracionNotificacionId" INTEGER   NOT NULL,
    "TipoEvento"                  INTEGER   NOT NULL,
    "Canal"                       INTEGER   NOT NULL,
    "Asunto"                      TEXT         NOT NULL,
    "Cuerpo"                      TEXT         NOT NULL,
    -- Nombre del template aprobado en Meta Business Manager (solo canal WhatsApp).
    -- Si está vacío se intenta texto libre (requiere ventana 24h activa).
    "NombreTemplateMeta"          VARCHAR(100) NULL,
    CONSTRAINT "PK_PlantillasNotificacion" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_PlantillasNotificacion_ConfiguracionesNotificacion"
        FOREIGN KEY ("ConfiguracionNotificacionId") REFERENCES "ConfiguracionesNotificacion" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_PlantillasNotificacion_TiposEvento"
        FOREIGN KEY ("TipoEvento") REFERENCES "TiposEvento" ("Id") ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS "Auditoria" (
    "Id"           SERIAL         NOT NULL,
    "Fecha"        TIMESTAMP      NOT NULL,
    "UsuarioId"    INTEGER        NULL,
    "UsuarioNombre" VARCHAR(200)  NOT NULL,
    "Accion"       VARCHAR(50)    NOT NULL,
    "Entidad"      VARCHAR(100)   NOT NULL,
    "EntidadId"    INTEGER        NULL,
    "Descripcion"  VARCHAR(1000)  NOT NULL,
    CONSTRAINT "PK_Auditoria" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Auditoria_Usuarios_UsuarioId"
        FOREIGN KEY ("UsuarioId") REFERENCES "Usuarios" ("Id") ON DELETE SET NULL
);

CREATE TABLE IF NOT EXISTS "Educadoras" (
    "Id"           SERIAL       NOT NULL,
    "UsuarioId"    INTEGER      NOT NULL,
    "Telefono"     VARCHAR(20)  NOT NULL DEFAULT '',
    "FechaCreacion" TIMESTAMP   NOT NULL DEFAULT NOW(),
    CONSTRAINT "PK_Educadoras" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Educadoras_Usuarios_UsuarioId"
        FOREIGN KEY ("UsuarioId") REFERENCES "Usuarios" ("Id") ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS "Notificaciones" (
    "Id"               SERIAL     NOT NULL,
    "UsuarioDestinoId" INTEGER    NOT NULL,
    "Titulo"           TEXT       NOT NULL,
    "Mensaje"          TEXT       NOT NULL,
    "Tipo"             INTEGER    NOT NULL,
    "Leida"            BOOLEAN    NOT NULL,
    "FechaCreacion"    TIMESTAMP  NOT NULL,
    "FechaLeida"       TIMESTAMP  NULL,
    CONSTRAINT "PK_Notificaciones" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Notificaciones_Usuarios_UsuarioDestinoId"
        FOREIGN KEY ("UsuarioDestinoId") REFERENCES "Usuarios" ("Id") ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS "Padres" (
    "Id"                  SERIAL       NOT NULL,
    "UsuarioId"           INTEGER      NOT NULL,
    "Telefono"            VARCHAR(20)  NOT NULL,
    "Direccion"           TEXT         NULL,
    "EstadoVerificacion"  INTEGER      NOT NULL,
    "TokenVerificacion"   VARCHAR(64)  NULL,
    "TokenExpiracion"     TIMESTAMP    NULL,
    "FechaVerificacion"   TIMESTAMP    NULL,
    "VerificadoPorAdminId" INTEGER     NULL,
    "FechaCreacion"       TIMESTAMP    NOT NULL DEFAULT NOW(),
    CONSTRAINT "PK_Padres" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Padres_Usuarios_UsuarioId"
        FOREIGN KEY ("UsuarioId") REFERENCES "Usuarios" ("Id") ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS "Grupos" (
    "Id"           SERIAL        NOT NULL,
    "Nombre"       VARCHAR(100)  NOT NULL,
    "EdadMinMeses" INTEGER       NOT NULL,
    "EdadMaxMeses" INTEGER       NOT NULL,
    "EducadoraId"  INTEGER       NULL,
    CONSTRAINT "PK_Grupos" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Grupos_Educadoras_EducadoraId"
        FOREIGN KEY ("EducadoraId") REFERENCES "Educadoras" ("Id") ON DELETE SET NULL
);

CREATE TABLE IF NOT EXISTS "DatosFiscales" (
    "Id"                          SERIAL        NOT NULL,
    "PadreId"                     INTEGER       NOT NULL,
    "RncCedula"                   VARCHAR(20)   NOT NULL,
    "RazonSocial"                 VARCHAR(200)  NOT NULL,
    "Direccion"                   TEXT          NOT NULL,
    "CorreoFacturacion"           TEXT          NOT NULL,
    "RegimenFiscal"               TEXT          NULL,
    "TipoComprobantePorDefectoId" INTEGER       NULL,
    "Validado"                    BOOLEAN       NOT NULL,
    "FechaActualizacion"          TIMESTAMP     NOT NULL,
    CONSTRAINT "PK_DatosFiscales" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_DatosFiscales_Padres_PadreId"
        FOREIGN KEY ("PadreId") REFERENCES "Padres" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_DatosFiscales_TiposComprobante_TipoComprobantePorDefectoId"
        FOREIGN KEY ("TipoComprobantePorDefectoId") REFERENCES "TiposComprobante" ("Id") ON DELETE SET NULL
);

CREATE TABLE IF NOT EXISTS "Ninos" (
    "Id"                       SERIAL     NOT NULL,
    "Nombre"                   VARCHAR(100) NOT NULL,
    "Apellido"                 VARCHAR(100) NOT NULL,
    "FechaNacimiento"          TIMESTAMP  NOT NULL,
    "Alergias"                 TEXT       NULL,
    "Medicamentos"             TEXT       NULL,
    "AutorizacionMedica"       TEXT       NULL,
    "PadreId"                  INTEGER    NOT NULL,
    "GrupoId"                  INTEGER    NULL,
    "GrupoAsignadoManualmente" BOOLEAN    NOT NULL,
    "Activo"                   BOOLEAN    NOT NULL,
    "FechaInscripcion"         TIMESTAMP  NOT NULL,
    CONSTRAINT "PK_Ninos" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Ninos_Grupos_GrupoId"
        FOREIGN KEY ("GrupoId") REFERENCES "Grupos" ("Id") ON DELETE SET NULL,
    CONSTRAINT "FK_Ninos_Padres_PadreId"
        FOREIGN KEY ("PadreId") REFERENCES "Padres" ("Id") ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS "Actividades" (
    "Id"             SERIAL    NOT NULL,
    "NinoId"         INTEGER   NOT NULL,
    "Fecha"          DATE      NOT NULL,
    "Tipo"           INTEGER   NOT NULL,
    "Hora"           TIME      NOT NULL,
    "Descripcion"    TEXT      NULL,
    "EducadoraId"    INTEGER   NOT NULL,
    "HoraFin"        TIME      NULL,
    "SubTipo"        TEXT      NULL,
    "Animo"          INTEGER   NULL,
    "NotaIncidente"  TEXT      NULL,
    CONSTRAINT "PK_Actividades" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Actividades_Educadoras_EducadoraId"
        FOREIGN KEY ("EducadoraId") REFERENCES "Educadoras" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Actividades_Ninos_NinoId"
        FOREIGN KEY ("NinoId") REFERENCES "Ninos" ("Id") ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS "Asistencias" (
    "Id"                       SERIAL    NOT NULL,
    "NinoId"                   INTEGER   NOT NULL,
    "Fecha"                    DATE      NOT NULL,
    "HoraEntrada"              TIME      NULL,
    "HoraSalida"               TIME      NULL,
    "TandaId"                  INTEGER   NULL,
    "Estado"                   INTEGER   NOT NULL,
    "RegistradaPorEducadoraId" INTEGER   NULL,
    "CheckInPorPadre"          BOOLEAN   NOT NULL,
    "CheckOutPorPadre"         BOOLEAN   NOT NULL,
    "ObservacionAusencia"      TEXT      NULL,
    CONSTRAINT "PK_Asistencias" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Asistencias_Educadoras_RegistradaPorEducadoraId"
        FOREIGN KEY ("RegistradaPorEducadoraId") REFERENCES "Educadoras" ("Id") ON DELETE SET NULL,
    CONSTRAINT "FK_Asistencias_Ninos_NinoId"
        FOREIGN KEY ("NinoId") REFERENCES "Ninos" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Asistencias_Tandas_TandaId"
        FOREIGN KEY ("TandaId") REFERENCES "Tandas" ("Id") ON DELETE SET NULL
);

CREATE TABLE IF NOT EXISTS "Facturas" (
    "Id"                    SERIAL         NOT NULL,
    "NumeroFactura"         VARCHAR(20)    NOT NULL DEFAULT '',
    "NumeroComprobante"     VARCHAR(30)    NOT NULL,
    "TipoComprobanteFiscalId" INTEGER      NOT NULL,
    "PadreId"               INTEGER        NOT NULL,
    "NinoId"                INTEGER        NOT NULL,
    "Mes"                   INTEGER        NOT NULL,
    "Anio"                  INTEGER        NOT NULL,
    "FechaEmision"          TIMESTAMP      NOT NULL,
    "Subtotal"              NUMERIC(12,2)  NOT NULL,
    "Itbis"                 NUMERIC(12,2)  NOT NULL,
    "Total"                 NUMERIC(12,2)  NOT NULL,
    "EstadoPago"            INTEGER        NOT NULL,
    "FechaVencimiento"      TIMESTAMP      NOT NULL,
    "RutaPdfBlob"           TEXT           NULL,
    "RutaXmlBlob"           TEXT           NULL,
    "MotivoAnulacion"       TEXT           NULL,
    "SnapshotJson"          TEXT           NULL,
    "CodigoSeguridad"       TEXT           NULL,
    "KeyXml"                TEXT           NULL,
    "RespuestaDGII"         TEXT           NULL,
    "EstadoEnvioDGII"       INTEGER        NOT NULL,
    CONSTRAINT "PK_Facturas" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Facturas_Ninos_NinoId"
        FOREIGN KEY ("NinoId") REFERENCES "Ninos" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Facturas_Padres_PadreId"
        FOREIGN KEY ("PadreId") REFERENCES "Padres" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Facturas_TiposComprobante_TipoComprobanteFiscalId"
        FOREIGN KEY ("TipoComprobanteFiscalId") REFERENCES "TiposComprobante" ("Id") ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS "Inscripciones" (
    "Id"               SERIAL     NOT NULL,
    "NinoId"           INTEGER    NOT NULL,
    "TandaId"          INTEGER    NOT NULL,
    "Mes"              INTEGER    NOT NULL,
    "Anio"             INTEGER    NOT NULL,
    "FechaInscripcion" TIMESTAMP  NOT NULL,
    "Activo"           BOOLEAN    NOT NULL,
    CONSTRAINT "PK_Inscripciones" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Inscripciones_Ninos_NinoId"
        FOREIGN KEY ("NinoId") REFERENCES "Ninos" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Inscripciones_Tandas_TandaId"
        FOREIGN KEY ("TandaId") REFERENCES "Tandas" ("Id") ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS "ActividadAlimentos" (
    "Id"               SERIAL   NOT NULL,
    "ActividadDiariaId" INTEGER NOT NULL,
    "AlimentoId"       INTEGER  NOT NULL,
    "Cantidad"         TEXT     NULL,
    "Observacion"      TEXT     NULL,
    CONSTRAINT "PK_ActividadAlimentos" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_ActividadAlimentos_Actividades_ActividadDiariaId"
        FOREIGN KEY ("ActividadDiariaId") REFERENCES "Actividades" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_ActividadAlimentos_Alimentos_AlimentoId"
        FOREIGN KEY ("AlimentoId") REFERENCES "Alimentos" ("Id") ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS "HorasExtra" (
    "Id"             SERIAL         NOT NULL,
    "AsistenciaId"   INTEGER        NOT NULL,
    "MinutosExtra"   INTEGER        NOT NULL,
    "CostoCalculado" NUMERIC(10,2)  NOT NULL,
    "Aplicado"       BOOLEAN        NOT NULL,
    CONSTRAINT "PK_HorasExtra" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_HorasExtra_Asistencias_AsistenciaId"
        FOREIGN KEY ("AsistenciaId") REFERENCES "Asistencias" ("Id") ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS "DetallesFactura" (
    "Id"             SERIAL         NOT NULL,
    "FacturaId"      INTEGER        NOT NULL,
    "Descripcion"    TEXT           NOT NULL,
    "Cantidad"       NUMERIC(10,2)  NOT NULL,
    "PrecioUnitario" NUMERIC(12,2)  NOT NULL,
    "Subtotal"       NUMERIC(12,2)  NOT NULL,
    "EsTanda"        BOOLEAN        NOT NULL,
    CONSTRAINT "PK_DetallesFactura" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_DetallesFactura_Facturas_FacturaId"
        FOREIGN KEY ("FacturaId") REFERENCES "Facturas" ("Id") ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS "Pagos" (
    "Id"                    SERIAL         NOT NULL,
    "NumeroPago"            VARCHAR(20)    NOT NULL DEFAULT '',
    "FacturaId"             INTEGER        NOT NULL,
    "NumeroFacturaOriginal" VARCHAR(20)    NOT NULL DEFAULT '',
    "FechaPago"             TIMESTAMP      NOT NULL,
    "Monto"                 NUMERIC(12,2)  NOT NULL,
    "MetodoPago"            TEXT           NOT NULL,
    "ReferenciaBancaria"    TEXT           NULL,
    "ValidadoPorAdminId"    INTEGER        NULL,
    "FechaValidacion"       TIMESTAMP      NULL,
    "Notas"                 TEXT           NULL,
    "Rechazado"             BOOLEAN        NOT NULL,
    "MotivoRechazo"         TEXT           NULL,
    CONSTRAINT "PK_Pagos" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_Pagos_Facturas_FacturaId"
        FOREIGN KEY ("FacturaId") REFERENCES "Facturas" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Pagos_Usuarios_ValidadoPorAdminId"
        FOREIGN KEY ("ValidadoPorAdminId") REFERENCES "Usuarios" ("Id") ON DELETE SET NULL
);

-- Comprobantes de pago separados de la tabla Pagos.
-- Los bytes se almacenan como BYTEA nativo de PostgreSQL, sin overhead de Base64.
CREATE TABLE IF NOT EXISTS "PagosComprobantes" (
    "Id"            SERIAL        NOT NULL,
    "PagoId"        INTEGER       NOT NULL,
    "Datos"         BYTEA         NOT NULL,
    "ContentType"   VARCHAR(100)  NOT NULL,
    "NombreArchivo" VARCHAR(260)  NOT NULL,
    "FechaSubida"   TIMESTAMP     NOT NULL DEFAULT NOW(),
    CONSTRAINT "PK_PagosComprobantes" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_PagosComprobantes_Pagos_PagoId"
        FOREIGN KEY ("PagoId") REFERENCES "Pagos" ("Id") ON DELETE CASCADE
);

-- Notas de crédito fiscales
CREATE TABLE IF NOT EXISTS "NotasCredito" (
    "Id"                    SERIAL         NOT NULL,
    "NumeroNotaCredito"     VARCHAR(20)    NOT NULL DEFAULT '',
    "FacturaId"             INTEGER        NOT NULL,
    "NumeroComprobante"     VARCHAR(30)    NOT NULL,
    "NCFOriginal"           VARCHAR(30)    NOT NULL,
    "NumeroFacturaOriginal" VARCHAR(20)    NOT NULL DEFAULT '',
    "Motivo"                VARCHAR(500)   NOT NULL,
    "Monto"                 NUMERIC(12,2)  NOT NULL,
    "FechaEmision"          TIMESTAMP      NOT NULL DEFAULT NOW(),
    "GeneradaPorAdminId"    INTEGER        NOT NULL,
    -- Campos DGII e-CF (igual que en Facturas)
    "CodigoSeguridad"       TEXT           NULL,
    "KeyXml"                TEXT           NULL,
    "RespuestaDGII"         TEXT           NULL,
    "EstadoEnvioDGII"       INTEGER        NOT NULL DEFAULT 0,
    CONSTRAINT "PK_NotasCredito" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_NotasCredito_Facturas_FacturaId"
        FOREIGN KEY ("FacturaId") REFERENCES "Facturas" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_NotasCredito_Usuarios_GeneradaPorAdminId"
        FOREIGN KEY ("GeneradaPorAdminId") REFERENCES "Usuarios" ("Id") ON DELETE RESTRICT
);

-- =============================================================================
-- PARTE 2: ÍNDICES
-- =============================================================================

CREATE INDEX IF NOT EXISTS "IX_ActividadAlimentos_ActividadDiariaId"   ON "ActividadAlimentos" ("ActividadDiariaId");
CREATE INDEX IF NOT EXISTS "IX_ActividadAlimentos_AlimentoId"          ON "ActividadAlimentos" ("AlimentoId");
CREATE INDEX IF NOT EXISTS "IX_Actividades_EducadoraId"                ON "Actividades"        ("EducadoraId");
CREATE INDEX IF NOT EXISTS "IX_Actividades_NinoId"                     ON "Actividades"        ("NinoId");
CREATE INDEX IF NOT EXISTS "IX_Alimentos_CategoriaId"                  ON "Alimentos"          ("CategoriaId");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Asistencias_NinoId_Fecha"        ON "Asistencias"        ("NinoId", "Fecha");
CREATE INDEX IF NOT EXISTS "IX_Asistencias_RegistradaPorEducadoraId"   ON "Asistencias"        ("RegistradaPorEducadoraId");
CREATE INDEX IF NOT EXISTS "IX_Asistencias_TandaId"                    ON "Asistencias"        ("TandaId");
CREATE INDEX IF NOT EXISTS "IX_Auditoria_Entidad_EntidadId"            ON "Auditoria"          ("Entidad", "EntidadId");
CREATE INDEX IF NOT EXISTS "IX_Auditoria_Fecha"                        ON "Auditoria"          ("Fecha");
CREATE INDEX IF NOT EXISTS "IX_Auditoria_UsuarioId"                    ON "Auditoria"          ("UsuarioId");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Configuraciones_Clave"           ON "Configuraciones"    ("Clave");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_ConfiguracionesNotificacion_TipoEvento" ON "ConfiguracionesNotificacion" ("TipoEvento");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_DatosFiscales_PadreId"           ON "DatosFiscales"      ("PadreId");
CREATE INDEX IF NOT EXISTS "IX_DatosFiscales_TipoComprobantePorDefectoId" ON "DatosFiscales"   ("TipoComprobantePorDefectoId");
CREATE INDEX IF NOT EXISTS "IX_DetallesFactura_FacturaId"              ON "DetallesFactura"    ("FacturaId");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Educadoras_UsuarioId"            ON "Educadoras"         ("UsuarioId");
CREATE INDEX IF NOT EXISTS "IX_Facturas_NinoId"                        ON "Facturas"           ("NinoId");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Facturas_NumeroComprobante"      ON "Facturas"           ("NumeroComprobante");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Facturas_NumeroFactura"          ON "Facturas"           ("NumeroFactura") WHERE "NumeroFactura" <> '';
CREATE INDEX IF NOT EXISTS "IX_Facturas_PadreId"                       ON "Facturas"           ("PadreId");
CREATE INDEX IF NOT EXISTS "IX_Facturas_TipoComprobanteFiscalId"       ON "Facturas"           ("TipoComprobanteFiscalId");
CREATE INDEX IF NOT EXISTS "IX_Grupos_EducadoraId"                     ON "Grupos"             ("EducadoraId");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_HorasExtra_AsistenciaId"         ON "HorasExtra"         ("AsistenciaId");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Inscripciones_NinoId_Mes_Anio"  ON "Inscripciones"      ("NinoId", "Mes", "Anio");
CREATE INDEX IF NOT EXISTS "IX_Inscripciones_TandaId"                  ON "Inscripciones"      ("TandaId");
CREATE INDEX IF NOT EXISTS "IX_Ninos_GrupoId"                          ON "Ninos"              ("GrupoId");
CREATE INDEX IF NOT EXISTS "IX_Ninos_PadreId"                          ON "Ninos"              ("PadreId");
CREATE INDEX IF NOT EXISTS "IX_Notificaciones_UsuarioDestinoId"        ON "Notificaciones"     ("UsuarioDestinoId");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Padres_UsuarioId"                ON "Padres"             ("UsuarioId");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Pagos_NumeroPago"                ON "Pagos"              ("NumeroPago") WHERE "NumeroPago" <> '';
CREATE INDEX IF NOT EXISTS "IX_Pagos_FacturaId"                        ON "Pagos"              ("FacturaId");
CREATE INDEX IF NOT EXISTS "IX_Pagos_ValidadoPorAdminId"               ON "Pagos"              ("ValidadoPorAdminId");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_PagosComprobantes_PagoId"        ON "PagosComprobantes"  ("PagoId");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_PlantillasNotificacion_ConfiguracionNotificacionId_Canal"
    ON "PlantillasNotificacion" ("ConfiguracionNotificacionId", "Canal");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_TiposComprobante_Codigo"         ON "TiposComprobante"   ("Codigo");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Usuarios_Email"                  ON "Usuarios"           ("Email");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_NotasCredito_NumeroComprobante"  ON "NotasCredito"       ("NumeroComprobante");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_NotasCredito_NumeroNotaCredito"  ON "NotasCredito"       ("NumeroNotaCredito") WHERE "NumeroNotaCredito" <> '';
CREATE INDEX IF NOT EXISTS "IX_NotasCredito_FacturaId"                 ON "NotasCredito"       ("FacturaId");

-- =============================================================================
-- PARTE 3: DATOS INICIALES
-- =============================================================================

-- -----------------------------------------------------------------------------
-- Tipos de Comprobante Fiscal e-CF (DGII República Dominicana)
-- VisibleParaPadres: E31=false (crédito fiscal, solo empresas), E32=true (consumidor final)
-- -----------------------------------------------------------------------------
INSERT INTO "TiposComprobante"
    ("Codigo","Descripcion","SecuencialDesde","SecuencialHasta","SecuencialActual","Longitud","FechaVencimiento","Activo","VisibleParaPadres")
VALUES
    ('E31', 'Factura de Crédito Fiscal',   1, 999999999, 0, 13, NULL, TRUE, FALSE),
    ('E32', 'Factura de Consumidor Final', 1, 999999999, 0, 13, NULL, TRUE, TRUE),
    ('E45', 'Factura Gubernamental',       1, 999999999, 0, 13, NULL, TRUE, FALSE),
    ('E46', 'Factura Especial',            1, 999999999, 0, 13, NULL, TRUE, FALSE),
    ('E34', 'Nota de Crédito',             1, 999999999, 0, 13, NULL, TRUE, FALSE);

-- -----------------------------------------------------------------------------
-- Grupos de niños
-- -----------------------------------------------------------------------------
INSERT INTO "Grupos" ("Nombre","EdadMinMeses","EdadMaxMeses","EducadoraId") VALUES
    ('Gateadores', 4,  18, NULL),
    ('Caminantes', 19, 24, NULL);

-- -----------------------------------------------------------------------------
-- Tandas / Horarios
-- -----------------------------------------------------------------------------
INSERT INTO "Tandas" ("Nombre","HoraEntrada","HoraSalida","CostoMensual","Activo") VALUES
    ('Tanda Base',      '07:00:00', '13:00:00', 200.00, TRUE),
    ('Tanda Extendida', '07:00:00', '16:00:00', 280.00, TRUE),
    ('Tanda Completa',  '07:00:00', '18:00:00', 350.00, TRUE);

-- -----------------------------------------------------------------------------
-- Configuraciones del sistema
-- TipoCampo: Texto=1  Decimal=2  Entero=3  Booleano=4  Hora=5  Fecha=6
-- -----------------------------------------------------------------------------
INSERT INTO "Configuraciones" ("Clave","Valor","Descripcion","Tipo","Grupo","EsSecreto","FechaActualizacion","ActualizadoPorId") VALUES
    ('CheckIn.HoraMinima',              '06:30', 'Hora mínima de check-in',                                          5, 'Horarios',       FALSE, NOW(), NULL),
    ('CheckIn.HoraMaxima',              '09:00', 'Hora máxima de check-in',                                          5, 'Horarios',       FALSE, NOW(), NULL),
    ('HoraExtra.MinutosGracia',         '15',    'Minutos de gracia antes de cobrar hora extra',                     3, 'Horarios',       FALSE, NOW(), NULL),
    ('HoraExtra.CostoPor30Min',         '3.00',  'Costo por cada 30 minutos o fracción de hora extra',               2, 'Horarios',       FALSE, NOW(), NULL),
    ('Alerta.MinutosAntesVencimiento',  '15',    'Minutos antes del fin de tanda para alertar al padre',             3, 'Horarios',       FALSE, NOW(), NULL),
    ('Alerta.MinutosToleranciaSinRecoger','30',  'Minutos post-tanda para alerta de niño no recogido',               3, 'Horarios',       FALSE, NOW(), NULL),
    ('Itbis.Porcentaje',                '18',    'Porcentaje de ITBIS/IVA',                                          2, 'Facturacion',    FALSE, NOW(), NULL),
    ('Factura.MinDiasHabiles',          '0',     'Mínimo de días hábiles con asistencia (0 = sin restricción)',      3, 'Facturacion',    FALSE, NOW(), NULL),
    ('Factura.DiasVencimiento',         '15',    'Días hasta vencimiento de la factura desde su emisión',            3, 'Facturacion',    FALSE, NOW(), NULL),
    ('Factura.DatoBancario.Banco',      '',      'Nombre del banco para instrucciones de pago',                      1, 'Facturacion',    FALSE, NOW(), NULL),
    ('Factura.DatoBancario.Cuenta',     '',      'Número de cuenta bancaria',                                        1, 'Facturacion',    FALSE, NOW(), NULL),
    ('Factura.DatoBancario.Titular',    '',      'Nombre del titular de la cuenta',                                  1, 'Facturacion',    FALSE, NOW(), NULL),
    ('DGII.Api.UrlCodigoSeguridad',     '',      'URL del API de la DGII para obtener el código de seguridad e-CF', 1, 'DGII',           FALSE, NOW(), NULL),
    ('DGII.Api.UrlEnviarXml',           '',      'URL del API de la DGII para enviar el XML del e-CF',              1, 'DGII',           FALSE, NOW(), NULL),
    ('DGII.Api.Token',                  '',      'Token Bearer para el API de la DGII',                             1, 'DGII',           TRUE,  NOW(), NULL),
    ('DGII.Api.RncEmisor',              '',      'RNC del emisor registrado ante la DGII',                          1, 'DGII',           FALSE, NOW(), NULL),
    ('Guarderia.Nombre',                '',      'Nombre oficial de la guardería',                                   1, 'Guarderia',      FALSE, NOW(), NULL),
    ('Guarderia.RNC',                   '',      'RNC de la guardería',                                              1, 'Guarderia',      FALSE, NOW(), NULL),
    ('Guarderia.Direccion',             '',      'Dirección fiscal',                                                 1, 'Guarderia',      FALSE, NOW(), NULL),
    ('Guarderia.Telefono',              '',      'Teléfono de contacto',                                             1, 'Guarderia',      FALSE, NOW(), NULL),
    ('Guarderia.LogoUrl',               '',      'URL del logo',                                                     1, 'Guarderia',      FALSE, NOW(), NULL),
    ('Guarderia.CorreoContacto',        '',      'Correo de contacto de la guardería',                               1, 'Guarderia',      FALSE, NOW(), NULL),
    ('Email.Smtp.Host',                 'smtp.gmail.com', 'Host del servidor SMTP',                                  1, 'Email',          FALSE, NOW(), NULL),
    ('Email.Smtp.Puerto',               '587',            'Puerto SMTP',                                             3, 'Email',          FALSE, NOW(), NULL),
    ('Email.Smtp.Usuario',              '',               'Correo remitente (usuario SMTP)',                         1, 'Email',          FALSE, NOW(), NULL),
    ('Email.Smtp.Clave',                '',               'Contraseña o App Password',                               1, 'Email',          TRUE,  NOW(), NULL),
    ('Email.Smtp.RemitenteNombre',      'Creceré',        'Nombre que aparece en el remitente',                      1, 'Email',          FALSE, NOW(), NULL),
    ('Email.Smtp.Ssl',                  'true',           'Usar SSL/TLS',                                            4, 'Email',          FALSE, NOW(), NULL),
    ('Notificaciones.Meta.PhoneNumberId',  '', 'Meta Cloud API — Phone Number ID (Meta for Developers)',          1, 'Notificaciones', FALSE, NOW(), NULL),
    ('Notificaciones.Meta.AccessToken',   '', 'Meta Cloud API — Access Token permanente (System User)',            1, 'Notificaciones', TRUE,  NOW(), NULL),
    ('Pago.DiasAvisoPrevioVencimiento', '3', 'Días antes del vencimiento para notificar al padre',                  3, 'Pagos',          FALSE, NOW(), NULL),
    ('Pago.DiasRepeticionRecordatorio', '3', 'Cada cuántos días repetir recordatorio de pago pendiente',            3, 'Pagos',          FALSE, NOW(), NULL),
    ('Pago.MaxRecordatorios',           '5', 'Número máximo de recordatorios antes de solo listar como moroso',     3, 'Pagos',          FALSE, NOW(), NULL);

-- -----------------------------------------------------------------------------
-- Tipos de evento para notificaciones
-- TipoEvento: 1=NinoNoRecogido 2=NinoEnfermo 3=RecordatorioSalida
--             4=FacturaGenerada 5=PagoValidado 6=PagoRechazado
--             7=PadrePendiente 8=FacturaProximaVencer 9=FacturaVencida
--             10=RecordatorioPago 11=PadreVerificado 12=NotaCreditoEmitida
-- Canal: 1=Dashboard  2=Email  3=WhatsApp
-- -----------------------------------------------------------------------------
INSERT INTO "TiposEvento" ("Id","Nombre","Descripcion") VALUES
    (1,  'NinoNoRecogidoATiempo',      'El niño no fue recogido dentro del tiempo permitido tras el fin de su tanda'),
    (2,  'NinoMarcadoEnfermo',         'La educadora marcó al niño como enfermo durante el día'),
    (3,  'RecordatorioSalida',         'Recordatorio 15 minutos antes de que venza la tanda del niño'),
    (4,  'FacturaGenerada',            'Se generó una nueva factura mensual para el padre'),
    (5,  'PagoValidado',               'El administrador validó el comprobante de pago del padre'),
    (6,  'PagoRechazado',              'El administrador rechazó el comprobante de pago del padre'),
    (7,  'PadrePendienteVerificacion', 'Un nuevo padre se registró y está pendiente de aprobación por el admin'),
    (8,  'FacturaProximaVencer',       'Una factura vence en los próximos días configurados'),
    (9,  'FacturaVencida',             'Una factura venció sin haber sido pagada'),
    (10, 'RecordatorioPago',           'Recordatorio periódico de factura pendiente de pago'),
    (11, 'PadreVerificado',            'El administrador aprobó y verificó la cuenta del padre'),
    (12, 'NotaCreditoEmitida',         'Se emitió una nota de crédito sobre una factura del padre');

-- -----------------------------------------------------------------------------
-- Configuraciones de notificación y plantillas (por evento)
-- Se usa DO $$ para poder capturar los IDs generados con RETURNING
-- -----------------------------------------------------------------------------
DO $$
DECLARE
    v_c1  INTEGER; v_c2  INTEGER; v_c3  INTEGER; v_c4  INTEGER;
    v_c5  INTEGER; v_c6  INTEGER; v_c7  INTEGER; v_c8  INTEGER;
    v_c9  INTEGER; v_c10 INTEGER; v_c11 INTEGER; v_c12 INTEGER;
BEGIN

-- Evento 1: Niño no recogido a tiempo
INSERT INTO "ConfiguracionesNotificacion" ("TipoEvento","CanalDashboard","CanalEmail","CanalWhatsApp")
    VALUES (1, TRUE, TRUE, FALSE) RETURNING "Id" INTO v_c1;
INSERT INTO "PlantillasNotificacion" ("ConfiguracionNotificacionId","TipoEvento","Canal","Asunto","Cuerpo") VALUES
    (v_c1,1,1,'{{NombreNino}} no ha sido recogido','{{NombreNino}} debió salir a las {{HoraTanda}} y aún está en la guardería. Por favor recójalo a la brevedad.'),
    (v_c1,1,2,'{{NombreNino}} no ha sido recogido','{{NombreNino}} debió salir a las {{HoraTanda}} y aún está en la guardería. Por favor recójalo a la brevedad.'),
    (v_c1,1,3,'{{NombreNino}} no ha sido recogido','{{NombreNino}} debió salir a las {{HoraTanda}} y aún está en la guardería. Por favor recójalo a la brevedad.');

-- Evento 2: Niño marcado enfermo
INSERT INTO "ConfiguracionesNotificacion" ("TipoEvento","CanalDashboard","CanalEmail","CanalWhatsApp")
    VALUES (2, TRUE, TRUE, FALSE) RETURNING "Id" INTO v_c2;
INSERT INTO "PlantillasNotificacion" ("ConfiguracionNotificacionId","TipoEvento","Canal","Asunto","Cuerpo") VALUES
    (v_c2,2,1,'{{NombreNino}} fue marcado como enfermo','La educadora marcó a {{NombreNino}} como enfermo hoy {{Fecha}}. Descripción: {{Descripcion}}.'),
    (v_c2,2,2,'{{NombreNino}} fue marcado como enfermo','La educadora marcó a {{NombreNino}} como enfermo hoy {{Fecha}}. Descripción: {{Descripcion}}.'),
    (v_c2,2,3,'{{NombreNino}} fue marcado como enfermo','La educadora marcó a {{NombreNino}} como enfermo hoy {{Fecha}}. Descripción: {{Descripcion}}.');

-- Evento 3: Recordatorio de salida
INSERT INTO "ConfiguracionesNotificacion" ("TipoEvento","CanalDashboard","CanalEmail","CanalWhatsApp")
    VALUES (3, TRUE, FALSE, FALSE) RETURNING "Id" INTO v_c3;
INSERT INTO "PlantillasNotificacion" ("ConfiguracionNotificacionId","TipoEvento","Canal","Asunto","Cuerpo") VALUES
    (v_c3,3,1,'Recordatorio: hora de recoger a {{NombreNino}}','En 15 minutos ({{HoraSalida}}) vence la tanda de {{NombreNino}}.'),
    (v_c3,3,2,'Recordatorio: hora de recoger a {{NombreNino}}','En 15 minutos ({{HoraSalida}}) vence la tanda de {{NombreNino}}.'),
    (v_c3,3,3,'Recordatorio: hora de recoger a {{NombreNino}}','En 15 minutos ({{HoraSalida}}) vence la tanda de {{NombreNino}}.');

-- Evento 4: Factura generada
INSERT INTO "ConfiguracionesNotificacion" ("TipoEvento","CanalDashboard","CanalEmail","CanalWhatsApp")
    VALUES (4, TRUE, TRUE, FALSE) RETURNING "Id" INTO v_c4;
INSERT INTO "PlantillasNotificacion" ("ConfiguracionNotificacionId","TipoEvento","Canal","Asunto","Cuerpo") VALUES
    (v_c4,4,1,'Nueva factura generada — {{NumeroComprobante}}','Se generó la factura {{NumeroComprobante}} por ${{Total}} para el mes {{Mes}} del año {{Anio}}.'),
    (v_c4,4,2,'Nueva factura generada — {{NumeroComprobante}}','Se generó la factura {{NumeroComprobante}} por ${{Total}} para el mes {{Mes}} del año {{Anio}}.'),
    (v_c4,4,3,'Nueva factura generada — {{NumeroComprobante}}','Se generó la factura {{NumeroComprobante}} por ${{Total}} para el mes {{Mes}} del año {{Anio}}.');

-- Evento 5: Pago validado
INSERT INTO "ConfiguracionesNotificacion" ("TipoEvento","CanalDashboard","CanalEmail","CanalWhatsApp")
    VALUES (5, TRUE, TRUE, FALSE) RETURNING "Id" INTO v_c5;
INSERT INTO "PlantillasNotificacion" ("ConfiguracionNotificacionId","TipoEvento","Canal","Asunto","Cuerpo") VALUES
    (v_c5,5,1,'Pago confirmado — {{NumeroComprobante}}','Su pago de ${{Monto}} para la factura {{NumeroComprobante}} ha sido confirmado. ¡Gracias!'),
    (v_c5,5,2,'Pago confirmado — {{NumeroComprobante}}','Su pago de ${{Monto}} para la factura {{NumeroComprobante}} ha sido confirmado. ¡Gracias!'),
    (v_c5,5,3,'Pago confirmado — {{NumeroComprobante}}','Su pago de ${{Monto}} para la factura {{NumeroComprobante}} ha sido confirmado. ¡Gracias!');

-- Evento 6: Pago rechazado
INSERT INTO "ConfiguracionesNotificacion" ("TipoEvento","CanalDashboard","CanalEmail","CanalWhatsApp")
    VALUES (6, TRUE, TRUE, FALSE) RETURNING "Id" INTO v_c6;
INSERT INTO "PlantillasNotificacion" ("ConfiguracionNotificacionId","TipoEvento","Canal","Asunto","Cuerpo") VALUES
    (v_c6,6,1,'Comprobante rechazado — {{NumeroComprobante}}','El comprobante para la factura {{NumeroComprobante}} fue rechazado. Motivo: {{Motivo}}. Por favor suba uno nuevo.'),
    (v_c6,6,2,'Comprobante rechazado — {{NumeroComprobante}}','El comprobante para la factura {{NumeroComprobante}} fue rechazado. Motivo: {{Motivo}}. Por favor suba uno nuevo.'),
    (v_c6,6,3,'Comprobante rechazado — {{NumeroComprobante}}','El comprobante para la factura {{NumeroComprobante}} fue rechazado. Motivo: {{Motivo}}. Por favor suba uno nuevo.');

-- Evento 7: Padre pendiente de verificación
INSERT INTO "ConfiguracionesNotificacion" ("TipoEvento","CanalDashboard","CanalEmail","CanalWhatsApp")
    VALUES (7, TRUE, TRUE, FALSE) RETURNING "Id" INTO v_c7;
INSERT INTO "PlantillasNotificacion" ("ConfiguracionNotificacionId","TipoEvento","Canal","Asunto","Cuerpo") VALUES
    (v_c7,7,1,'Nuevo padre pendiente de verificación','El padre {{NombrePadre}} ({{Email}}) se registró y está pendiente de verificación.'),
    (v_c7,7,2,'Nuevo padre pendiente de verificación','El padre {{NombrePadre}} ({{Email}}) se registró y está pendiente de verificación.'),
    (v_c7,7,3,'Nuevo padre pendiente de verificación','El padre {{NombrePadre}} ({{Email}}) se registró y está pendiente de verificación.');

-- Evento 8: Factura próxima a vencer
INSERT INTO "ConfiguracionesNotificacion" ("TipoEvento","CanalDashboard","CanalEmail","CanalWhatsApp")
    VALUES (8, TRUE, TRUE, FALSE) RETURNING "Id" INTO v_c8;
INSERT INTO "PlantillasNotificacion" ("ConfiguracionNotificacionId","TipoEvento","Canal","Asunto","Cuerpo") VALUES
    (v_c8,8,1,'Factura {{NumeroComprobante}} vence en {{DiasRestantes}} días','La factura {{NumeroComprobante}} por ${{Total}} vence el {{FechaVencimiento}} (en {{DiasRestantes}} días).'),
    (v_c8,8,2,'Factura {{NumeroComprobante}} vence en {{DiasRestantes}} días','La factura {{NumeroComprobante}} por ${{Total}} vence el {{FechaVencimiento}} (en {{DiasRestantes}} días).'),
    (v_c8,8,3,'Factura {{NumeroComprobante}} vence en {{DiasRestantes}} días','La factura {{NumeroComprobante}} por ${{Total}} vence el {{FechaVencimiento}} (en {{DiasRestantes}} días).');

-- Evento 9: Factura vencida
INSERT INTO "ConfiguracionesNotificacion" ("TipoEvento","CanalDashboard","CanalEmail","CanalWhatsApp")
    VALUES (9, TRUE, TRUE, FALSE) RETURNING "Id" INTO v_c9;
INSERT INTO "PlantillasNotificacion" ("ConfiguracionNotificacionId","TipoEvento","Canal","Asunto","Cuerpo") VALUES
    (v_c9,9,1,'Factura {{NumeroComprobante}} está VENCIDA','La factura {{NumeroComprobante}} por ${{Total}} venció el {{FechaVencimiento}} y no ha sido pagada.'),
    (v_c9,9,2,'Factura {{NumeroComprobante}} está VENCIDA','La factura {{NumeroComprobante}} por ${{Total}} venció el {{FechaVencimiento}} y no ha sido pagada.'),
    (v_c9,9,3,'Factura {{NumeroComprobante}} está VENCIDA','La factura {{NumeroComprobante}} por ${{Total}} venció el {{FechaVencimiento}} y no ha sido pagada.');

-- Evento 10: Recordatorio de pago
INSERT INTO "ConfiguracionesNotificacion" ("TipoEvento","CanalDashboard","CanalEmail","CanalWhatsApp")
    VALUES (10, TRUE, TRUE, FALSE) RETURNING "Id" INTO v_c10;
INSERT INTO "PlantillasNotificacion" ("ConfiguracionNotificacionId","TipoEvento","Canal","Asunto","Cuerpo") VALUES
    (v_c10,10,1,'Recordatorio: factura {{NumeroComprobante}} pendiente','Tiene la factura {{NumeroComprobante}} por ${{Total}} pendiente de pago desde {{FechaEmision}}.'),
    (v_c10,10,2,'Recordatorio: factura {{NumeroComprobante}} pendiente','Tiene la factura {{NumeroComprobante}} por ${{Total}} pendiente de pago desde {{FechaEmision}}.'),
    (v_c10,10,3,'Recordatorio: factura {{NumeroComprobante}} pendiente','Tiene la factura {{NumeroComprobante}} por ${{Total}} pendiente de pago desde {{FechaEmision}}.');

-- Evento 11: Padre verificado por admin
INSERT INTO "ConfiguracionesNotificacion" ("TipoEvento","CanalDashboard","CanalEmail","CanalWhatsApp")
    VALUES (11, TRUE, TRUE, FALSE) RETURNING "Id" INTO v_c11;
INSERT INTO "PlantillasNotificacion" ("ConfiguracionNotificacionId","TipoEvento","Canal","Asunto","Cuerpo") VALUES
    (v_c11,11,1,'Su cuenta fue aprobada','{{NombrePadre}}, su cuenta en Creceré ha sido aprobada. Ya puede registrar a sus hijos y usar todas las funciones del sistema.'),
    (v_c11,11,2,'Su cuenta fue aprobada — Creceré','Hola {{NombrePadre}},
Su cuenta en Creceré ha sido aprobada por el administrador.
Ya puede iniciar sesión y registrar a sus hijos.
Bienvenido a Creceré.');

-- Evento 12: Nota de crédito emitida
INSERT INTO "ConfiguracionesNotificacion" ("TipoEvento","CanalDashboard","CanalEmail","CanalWhatsApp")
    VALUES (12, TRUE, TRUE, FALSE) RETURNING "Id" INTO v_c12;
INSERT INTO "PlantillasNotificacion" ("ConfiguracionNotificacionId","TipoEvento","Canal","Asunto","Cuerpo") VALUES
    (v_c12,12,1,'Nota de crédito emitida — {{NumeroComprobante}}','Se emitió una nota de crédito de ${{Monto}} sobre la factura {{NCFOriginal}}. Motivo: {{Motivo}}.'),
    (v_c12,12,2,'Nota de crédito emitida — Creceré','Hola,
Se ha emitido una nota de crédito a su favor:

  • NCF Nota de Crédito: {{NumeroComprobante}}
  • NCF Factura original: {{NCFOriginal}}
  • Monto acreditado:    ${{Monto}}
  • Motivo:              {{Motivo}}

Puede consultar el detalle en el portal de Creceré.');

END $$;

-- -----------------------------------------------------------------------------
-- Categorías y alimentos
-- -----------------------------------------------------------------------------
DO $$
DECLARE
    v_ca1 INTEGER; v_ca2 INTEGER; v_ca3 INTEGER;
    v_ca4 INTEGER; v_ca5 INTEGER; v_ca6 INTEGER;
BEGIN
    INSERT INTO "CategoriasAlimento" ("Nombre","Descripcion","Icono","Orden","Activo")
        VALUES ('Frutas',    NULL, '🍎', 1, TRUE) RETURNING "Id" INTO v_ca1;
    INSERT INTO "Alimentos" ("CategoriaId","Nombre","Descripcion","Activo","Orden") VALUES
        (v_ca1,'Plátano',NULL,TRUE,1),(v_ca1,'Manzana',NULL,TRUE,2),(v_ca1,'Papaya',NULL,TRUE,3),(v_ca1,'Melón',NULL,TRUE,4);

    INSERT INTO "CategoriasAlimento" ("Nombre","Descripcion","Icono","Orden","Activo")
        VALUES ('Vegetales', NULL, '🥦', 2, TRUE) RETURNING "Id" INTO v_ca2;
    INSERT INTO "Alimentos" ("CategoriaId","Nombre","Descripcion","Activo","Orden") VALUES
        (v_ca2,'Zanahoria',NULL,TRUE,1),(v_ca2,'Calabaza',NULL,TRUE,2),(v_ca2,'Papa',NULL,TRUE,3);

    INSERT INTO "CategoriasAlimento" ("Nombre","Descripcion","Icono","Orden","Activo")
        VALUES ('Proteínas', NULL, '🍗', 3, TRUE) RETURNING "Id" INTO v_ca3;
    INSERT INTO "Alimentos" ("CategoriaId","Nombre","Descripcion","Activo","Orden") VALUES
        (v_ca3,'Pollo',NULL,TRUE,1),(v_ca3,'Res',NULL,TRUE,2),(v_ca3,'Huevo',NULL,TRUE,3);

    INSERT INTO "CategoriasAlimento" ("Nombre","Descripcion","Icono","Orden","Activo")
        VALUES ('Lácteos',   NULL, '🥛', 4, TRUE) RETURNING "Id" INTO v_ca4;
    INSERT INTO "Alimentos" ("CategoriaId","Nombre","Descripcion","Activo","Orden") VALUES
        (v_ca4,'Leche',NULL,TRUE,1),(v_ca4,'Yogur',NULL,TRUE,2),(v_ca4,'Queso',NULL,TRUE,3);

    INSERT INTO "CategoriasAlimento" ("Nombre","Descripcion","Icono","Orden","Activo")
        VALUES ('Cereales',  NULL, '🌾', 5, TRUE) RETURNING "Id" INTO v_ca5;
    INSERT INTO "Alimentos" ("CategoriaId","Nombre","Descripcion","Activo","Orden") VALUES
        (v_ca5,'Arroz',NULL,TRUE,1),(v_ca5,'Avena',NULL,TRUE,2),(v_ca5,'Pan',NULL,TRUE,3);

    INSERT INTO "CategoriasAlimento" ("Nombre","Descripcion","Icono","Orden","Activo")
        VALUES ('Líquidos',  NULL, '💧', 6, TRUE) RETURNING "Id" INTO v_ca6;
    INSERT INTO "Alimentos" ("CategoriaId","Nombre","Descripcion","Activo","Orden") VALUES
        (v_ca6,'Agua',NULL,TRUE,1),(v_ca6,'Jugo natural',NULL,TRUE,2),(v_ca6,'Fórmula',NULL,TRUE,3);
END $$;

-- -----------------------------------------------------------------------------
-- Usuario administrador por defecto
-- Email:    admin@guarderia.com
-- Password: Admin@2025!   (BCrypt workFactor 11)
-- IMPORTANTE: cambiar la contraseña en el primer inicio de sesión.
-- -----------------------------------------------------------------------------
INSERT INTO "Usuarios"
    ("Nombre","Apellido","Email","PasswordHash","Rol","Activo","FechaCreacion","UltimoAcceso","TokenResetPassword","TokenResetExpiracion")
VALUES
    ('Administrador', 'Sistema', 'admin@guarderia.com',
     '$2a$11$rSb26fpq/6XzBspb0UNliOpPfp7gJqT9JLytZXqQIWcpbQZicsiBG',
     1, TRUE, NOW(), NULL, NULL, NULL);

-- =============================================================================
-- FIN — La base de datos está lista para usar.
-- =============================================================================
