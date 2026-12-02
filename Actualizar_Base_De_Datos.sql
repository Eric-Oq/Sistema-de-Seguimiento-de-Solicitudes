/*
  Actualizar_Base_De_Datos.sql
  Script unico de actualizacion de la base SistemaSolicitudes para esta version del sistema
  (Modulo 1: Seguimiento de Solicitudes y Modulo 2: Recursos de Revision).

  Ejecutar una sola vez, con respaldo previo de la base.
  Cada cambio valida si ya existe antes de aplicarlo, por lo que es seguro volver a ejecutarlo.
  Prerrequisito: las tablas dbo.Expedientes y dbo.DiaInhabilManual deben existir (base original del sistema).
*/
USE SistemaSolicitudes;
GO

/* =========================================================
   MODULO 1: SEGUIMIENTO DE SOLICITUDES
   ========================================================= */
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.Expedientes', N'U') IS NULL
        THROW 50001, 'No existe la tabla dbo.Expedientes.', 1;
    IF OBJECT_ID(N'dbo.DiaInhabilManual', N'U') IS NULL
        THROW 50005, 'No existe la tabla dbo.DiaInhabilManual. Cree el calendario institucional antes de migrar.', 1;

    DECLARE @Bloqueo int;
    DECLARE @MotivoAmpliacion nvarchar(200) = N'AMPLIACI' + NCHAR(211) + N'N';
    SELECT @Bloqueo = COUNT(*) FROM dbo.Expedientes WITH (TABLOCKX, HOLDLOCK);

    IF EXISTS (
        SELECT 1 FROM dbo.Expedientes WHERE Folio IS NOT NULL
        GROUP BY LTRIM(RTRIM(Folio)) HAVING COUNT(*) > 1
    )
    BEGIN
        -- Diagnostico: muestra los folios repetidos y sus IDs antes de abortar.
        SELECT LTRIM(RTRIM(Folio)) AS FolioDuplicado, COUNT(*) AS Repeticiones,
            STRING_AGG(CONVERT(varchar(20), ID), ', ') AS IdsExpedientes
        FROM dbo.Expedientes
        WHERE Folio IS NOT NULL
        GROUP BY LTRIM(RTRIM(Folio))
        HAVING COUNT(*) > 1;
        THROW 50002, 'Hay folios duplicados (ver diagnostico). Corrija los duplicados y vuelva a ejecutar la migracion.', 1;
    END;

    UPDATE dbo.Expedientes SET Folio = LTRIM(RTRIM(Folio))
    WHERE Folio IS NOT NULL AND DATALENGTH(Folio) <> DATALENGTH(LTRIM(RTRIM(Folio)));

    IF COL_LENGTH('dbo.Expedientes', 'FechaPrevencion') IS NULL
        ALTER TABLE dbo.Expedientes ADD FechaPrevencion datetime2 NULL;
    IF COL_LENGTH('dbo.Expedientes', 'FechaContestacionPrevencion') IS NULL
        ALTER TABLE dbo.Expedientes ADD FechaContestacionPrevencion datetime2 NULL;
    IF COL_LENGTH('dbo.Expedientes', 'PartidoJudicial') IS NULL
        ALTER TABLE dbo.Expedientes ADD PartidoJudicial nvarchar(100) NULL;
    IF COL_LENGTH('dbo.Expedientes', 'Version') IS NULL
        ALTER TABLE dbo.Expedientes ADD Version rowversion NOT NULL;
    ELSE IF NOT EXISTS (
        SELECT 1 FROM sys.columns
        WHERE object_id = OBJECT_ID(N'dbo.Expedientes') AND name = N'Version' AND system_type_id = 189
    )
        THROW 50004, 'La columna Version existente no es rowversion.', 1;

    DECLARE @TablaSesionesCreada bit = 0;
    IF OBJECT_ID(N'dbo.SesionesComiteExpediente', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.SesionesComiteExpediente (
            Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_SesionesComiteExpediente PRIMARY KEY,
            ExpedienteId int NOT NULL,
            NumeroSesion int NULL,
            FechaSesion datetime2 NULL,
            MotivoTipoActa nvarchar(200) NULL,
            CONSTRAINT FK_SesionesComiteExpediente_Expedientes FOREIGN KEY (ExpedienteId)
                REFERENCES dbo.Expedientes(ID) ON DELETE CASCADE
        );
        CREATE INDEX IX_SesionesComiteExpediente_ExpedienteId
            ON dbo.SesionesComiteExpediente(ExpedienteId);
        SET @TablaSesionesCreada = 1;
    END;

    IF @TablaSesionesCreada = 1
       AND COL_LENGTH('dbo.Expedientes', 'NumeroSesionComiteAmpliacion') IS NOT NULL
       AND COL_LENGTH('dbo.Expedientes', 'FechaSesionComiteAmpliacion') IS NOT NULL
    EXEC sp_executesql N'
        INSERT INTO dbo.SesionesComiteExpediente (ExpedienteId, NumeroSesion, FechaSesion, MotivoTipoActa)
        SELECT e.ID, NULLIF(e.NumeroSesionComiteAmpliacion, 0), e.FechaSesionComiteAmpliacion, @MotivoAmpliacion
        FROM dbo.Expedientes e
        WHERE (ISNULL(e.NumeroSesionComiteAmpliacion, 0) <> 0 OR e.FechaSesionComiteAmpliacion IS NOT NULL)
          AND NOT EXISTS (
            SELECT 1 FROM dbo.SesionesComiteExpediente s
            WHERE s.ExpedienteId = e.ID AND s.MotivoTipoActa = @MotivoAmpliacion
              AND ISNULL(s.NumeroSesion, 0) = ISNULL(e.NumeroSesionComiteAmpliacion, 0)
              AND (s.FechaSesion = e.FechaSesionComiteAmpliacion OR
                   (s.FechaSesion IS NULL AND e.FechaSesionComiteAmpliacion IS NULL))
          );', N'@MotivoAmpliacion nvarchar(200)', @MotivoAmpliacion = @MotivoAmpliacion;

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Expedientes') AND name = N'UX_Expedientes_Folio' AND is_unique = 0)
        THROW 50003, 'El indice UX_Expedientes_Folio ya existe y no es unico.', 1;
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Expedientes') AND name = N'UX_Expedientes_Folio')
        CREATE UNIQUE INDEX UX_Expedientes_Folio ON dbo.Expedientes(Folio) WHERE Folio IS NOT NULL;

    -- Recalculo de expedientes activos (Estatus PROCESO) con las mismas reglas del servicio de plazos:
    -- DAI = 10 dias habiles, ARCO = 20 dias habiles, +10 si hay ampliacion; excluye sabado, domingo y DiaInhabilManual.
    -- SQL dinamico permite referirse a las columnas agregadas en esta misma transaccion.
    EXEC sp_executesql N'
        DECLARE @Plazos TABLE (
            ExpedienteId int NOT NULL,
            Clase char(1) NOT NULL,
            TipoSolicitud varchar(4) NOT NULL,
            Fecha date NOT NULL,
            Restantes int NOT NULL,
            PRIMARY KEY (ExpedienteId, Clase)
        );

        INSERT INTO @Plazos (ExpedienteId, Clase, TipoSolicitud, Fecha, Restantes)
        SELECT e.ID, ''R'', e.TipoSolicitud,
            CONVERT(date, CASE WHEN e.Prevencion = 1 AND e.FechaContestacionPrevencion IS NOT NULL
                THEN e.FechaContestacionPrevencion ELSE e.FechaInicio END),
            CASE WHEN e.Prevencion = 1 AND e.FechaContestacionPrevencion IS NOT NULL THEN 20
                ELSE CASE WHEN e.TipoSolicitud = ''DAI'' THEN 10 ELSE 20 END
                    + CASE WHEN LTRIM(RTRIM(e.Ampliacion)) COLLATE Latin1_General_100_CI_AI = ''SI'' THEN 10 ELSE 0 END
            END
        FROM dbo.Expedientes e
        WHERE e.FechaInicio IS NOT NULL
            AND e.TipoSolicitud COLLATE Latin1_General_100_BIN2 IN (''DAI'', ''ARCO'')
            AND UPPER(LTRIM(RTRIM(e.Estado))) IN (''PROCESO'', ''EN PROCESO'');

        INSERT INTO @Plazos (ExpedienteId, Clase, TipoSolicitud, Fecha, Restantes)
        SELECT e.ID, ''P'', e.TipoSolicitud, CONVERT(date, e.FechaPrevencion), 10
        FROM dbo.Expedientes e
        INNER JOIN @Plazos p ON p.ExpedienteId = e.ID AND p.Clase = ''R''
        WHERE e.FechaPrevencion IS NOT NULL;

        WHILE EXISTS (SELECT 1 FROM @Plazos WHERE Restantes > 0)
        BEGIN
            UPDATE @Plazos SET Fecha = DATEADD(day, 1, Fecha) WHERE Restantes > 0;
            UPDATE p SET Restantes = Restantes - 1
            FROM @Plazos p
            WHERE p.Restantes > 0
                AND ((DATEDIFF(day, CONVERT(date, ''19000101'', 112), p.Fecha) % 7 + 7) % 7) NOT IN (5, 6)
                AND NOT EXISTS (SELECT 1 FROM dbo.DiaInhabilManual d WHERE CONVERT(date, d.Fecha) = p.Fecha);
        END;

        UPDATE e SET
            FechaLimiteRespuesta10dias = CASE WHEN r.TipoSolicitud = ''DAI'' THEN r.Fecha ELSE NULL END,
            FechaLimiteRespuesta20dias = CASE WHEN r.TipoSolicitud = ''ARCO'' THEN r.Fecha ELSE NULL END,
            FechaLimitePrevencion10dias = COALESCE(p.Fecha, e.FechaLimitePrevencion10dias)
        FROM dbo.Expedientes e
        INNER JOIN @Plazos r ON r.ExpedienteId = e.ID AND r.Clase = ''R''
        LEFT JOIN @Plazos p ON p.ExpedienteId = e.ID AND p.Clase = ''P''
        WHERE EXISTS (
            SELECT e.FechaLimiteRespuesta10dias, e.FechaLimiteRespuesta20dias, e.FechaLimitePrevencion10dias
            EXCEPT
            SELECT CASE WHEN r.TipoSolicitud = ''DAI'' THEN r.Fecha ELSE NULL END,
                CASE WHEN r.TipoSolicitud = ''ARCO'' THEN r.Fecha ELSE NULL END,
                COALESCE(p.Fecha, e.FechaLimitePrevencion10dias)
        );';

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO

/* =========================================================
   MODULO 2: RECURSOS DE REVISION
   ========================================================= */
IF OBJECT_ID(N'dbo.Expediente_Recurso', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Expediente_Recurso (
        id_expediente INT IDENTITY(1,1) PRIMARY KEY,
        numero_recurso NVARCHAR(50) NOT NULL UNIQUE,
        folio_solicitud NVARCHAR(50) NOT NULL,
        materia_recurso NVARCHAR(100) NULL,
        nombre_recurrente NVARCHAR(200) NULL,
        fecha_presentacion DATETIME NULL,
        estatus NVARCHAR(100) NULL,
        responsable_interno NVARCHAR(150) NULL,
        contenido_solicitud NVARCHAR(MAX) NULL,
        fecha_respuesta_solicitud DATETIME NULL,
        respuesta_otorgada NVARCHAR(MAX) NULL,
        razon_interposicion NVARCHAR(500) NULL,
        fecha_admision DATETIME NULL,
        fecha_notificacion_admision DATETIME NULL,
        fecha_limite_contestacion DATETIME NULL,
        fecha_contestacion_recurso DATETIME NULL,
        sentido_contestacion NVARCHAR(500) NULL,
        fecha_cierre_instruccion DATETIME NULL,
        fecha_resolucion DATETIME NULL,
        sentido_resolucion NVARCHAR(200) NULL,
        fecha_notificacion_resolucion DATETIME NULL,
        requiere_cumplimiento BIT NULL DEFAULT 0,
        fecha_limite_cumplimiento DATETIME NULL,
        fecha_cumplio DATETIME NULL,
        cumplio_resolucion NVARCHAR(100) NULL,
        acuerdo_cumplimiento NVARCHAR(MAX) NULL,
        observaciones NVARCHAR(MAX) NULL,
        fecha_creacion DATETIME NOT NULL DEFAULT GETDATE(),
        fecha_modificacion DATETIME NOT NULL DEFAULT GETDATE(),
        archivado BIT NOT NULL CONSTRAINT DF_Expediente_Recurso_archivado DEFAULT (0),
        fecha_archivado DATETIME NULL,
        usuario_archivo NVARCHAR(100) NULL
    );
END;
GO

-- Columnas de archivado para bases creadas antes de esta version
IF COL_LENGTH(N'dbo.Expediente_Recurso', N'archivado') IS NULL
    ALTER TABLE dbo.Expediente_Recurso
        ADD archivado BIT NOT NULL CONSTRAINT DF_Expediente_Recurso_archivado DEFAULT (0);
IF COL_LENGTH(N'dbo.Expediente_Recurso', N'fecha_archivado') IS NULL
    ALTER TABLE dbo.Expediente_Recurso ADD fecha_archivado DATETIME NULL;
IF COL_LENGTH(N'dbo.Expediente_Recurso', N'usuario_archivo') IS NULL
    ALTER TABLE dbo.Expediente_Recurso ADD usuario_archivo NVARCHAR(100) NULL;
GO

IF OBJECT_ID(N'dbo.Expediente_Archivos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Expediente_Archivos (
        id_archivo INT IDENTITY(1,1) PRIMARY KEY,
        id_expediente INT NOT NULL,
        nombre_archivo NVARCHAR(255) NOT NULL,
        contenido VARBINARY(MAX) NOT NULL,
        tipo_documento NVARCHAR(100) NULL,
        fecha_documento DATE NULL,
        descripcion NVARCHAR(MAX) NULL,
        usuario_registro NVARCHAR(100) NULL DEFAULT 'Usuario',
        fecha_registro DATETIME NOT NULL DEFAULT GETDATE(),
        bloqueado_eliminacion BIT NOT NULL CONSTRAINT DF_Expediente_Archivos_bloqueado_eliminacion DEFAULT (0),
        CONSTRAINT fk_Expediente_Archivos FOREIGN KEY (id_expediente)
            REFERENCES dbo.Expediente_Recurso(id_expediente) ON DELETE CASCADE
    );
END;
GO

IF COL_LENGTH(N'dbo.Expediente_Archivos', N'bloqueado_eliminacion') IS NULL
    ALTER TABLE dbo.Expediente_Archivos
        ADD bloqueado_eliminacion BIT NOT NULL CONSTRAINT DF_Expediente_Archivos_bloqueado_eliminacion DEFAULT (0);
GO

IF OBJECT_ID(N'dbo.Expediente_Bitacora', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Expediente_Bitacora (
        id_actuacion INT IDENTITY(1,1) PRIMARY KEY,
        id_expediente INT NOT NULL,
        fecha_actuacion DATE NOT NULL,
        actuacion NVARCHAR(150) NOT NULL,
        descripcion NVARCHAR(MAX) NULL,
        documento_vinculado NVARCHAR(255) NULL,
        usuario NVARCHAR(100) NULL DEFAULT 'Usuario',
        fecha_registro DATETIME NOT NULL DEFAULT GETDATE(),
        CONSTRAINT fk_Expediente_Bitacora FOREIGN KEY (id_expediente)
            REFERENCES dbo.Expediente_Recurso(id_expediente) ON DELETE CASCADE
    );
END;
GO

PRINT 'Actualizar_Base_De_Datos.sql: migracion completa aplicada (Modulo 1 y Modulo 2).';
GO
