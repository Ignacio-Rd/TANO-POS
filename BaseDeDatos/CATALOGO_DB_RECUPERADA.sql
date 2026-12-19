-- ***************************************************************
-- TANO POS - SCRIPT COMPLETO DE BASE DE DATOS
-- Base: CATALOGO_DB_RECUPERADA   Instancia: .\SQLEXPRESS01
--
-- Crea la base vacia con todas las tablas que usa el programa.
-- Basado en SCRIPT.sql (esquema del 3/4/2026) + lo que el codigo
-- agrego despues (DETALLE_COMPRAS_FIADO, metodo FIADO).
-- Los metodos de pago son los reales de TANO_SCRIPT.sql.
--
-- Se puede ejecutar mas de una vez: lo que ya existe no se toca.
-- ***************************************************************

IF DB_ID('CATALOGO_DB_RECUPERADA') IS NULL
    CREATE DATABASE [CATALOGO_DB_RECUPERADA];
GO

USE [CATALOGO_DB_RECUPERADA];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-----------------------------------------------------------------
-- 1. CATALOGO DE PRODUCTOS
-----------------------------------------------------------------

IF OBJECT_ID('dbo.MARCAS', 'U') IS NULL
CREATE TABLE dbo.MARCAS (
    Id          INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Descripcion VARCHAR(50) NULL
);
GO

IF OBJECT_ID('dbo.CATEGORIAS', 'U') IS NULL
CREATE TABLE dbo.CATEGORIAS (
    Id          INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Descripcion VARCHAR(50) NULL
);
GO

IF OBJECT_ID('dbo.ARTICULOS', 'U') IS NULL
CREATE TABLE dbo.ARTICULOS (
    Id          INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Codigo      VARCHAR(50)   NULL,          -- codigo de barras
    Nombre      VARCHAR(50)   NULL,
    Descripcion VARCHAR(150)  NULL,
    IdMarca     INT           NULL FOREIGN KEY REFERENCES dbo.MARCAS(Id),
    IdCategoria INT           NULL FOREIGN KEY REFERENCES dbo.CATEGORIAS(Id),
    ImagenUrl   VARCHAR(1000) NULL,
    Precio      MONEY         NULL,
    Stock       INT           NOT NULL DEFAULT 0,
    PrecioCosto MONEY         NOT NULL DEFAULT 0
);
GO

-----------------------------------------------------------------
-- 2. METODOS DE PAGO
-- IMPORTANTE: el programa busca los metodos por nombre ('Efectivo' y 'FIADO', exactos)
-- y NO depende del id: FIADO puede tener cualquier id_metodo. No lo renombres ni lo borres.
-----------------------------------------------------------------

IF OBJECT_ID('dbo.metodos_de_pago', 'U') IS NULL
CREATE TABLE dbo.metodos_de_pago (
    id_metodo     INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    metodo_pago   NVARCHAR(100) NOT NULL,
    porcentaje    DECIMAL(5,2)  NOT NULL DEFAULT 0,  -- recargo %
    fondo_inicial DECIMAL(18,2) NOT NULL DEFAULT 0   -- fondo de caja
);
GO

IF NOT EXISTS (SELECT 1 FROM dbo.metodos_de_pago)
BEGIN
    SET IDENTITY_INSERT dbo.metodos_de_pago ON;
    INSERT INTO dbo.metodos_de_pago (id_metodo, metodo_pago, porcentaje, fondo_inicial) VALUES
        (2,  N'Efectivo',       0.00, 0),
        (4,  N'Mercado Pago',  10.00, 0),
        (5,  N'Crédito',       10.00, 0),
        (6,  N'Débito',         5.00, 0),
        (7,  N'Transferencia',  3.00, 0),
        (10, N'Ualá',           7.00, 0),
        (11, N'FIADO',          0.00, 0);
    SET IDENTITY_INSERT dbo.metodos_de_pago OFF;
END
GO

-----------------------------------------------------------------
-- 3. CLIENTES (deudores / fiado)
-----------------------------------------------------------------

IF OBJECT_ID('dbo.Clientes', 'U') IS NULL
CREATE TABLE dbo.Clientes (
    Id       INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Nombre   VARCHAR(100) NOT NULL,
    NumeroID VARCHAR(20)  NULL,
    Estado   BIT          NOT NULL DEFAULT 1
);
GO

-----------------------------------------------------------------
-- 4. VENTAS
-----------------------------------------------------------------

IF OBJECT_ID('dbo.Ventas', 'U') IS NULL
CREATE TABLE dbo.Ventas (
    Id        INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Fecha     DATETIME      NOT NULL,
    Total     DECIMAL(18,2) NOT NULL,
    id_metodo INT           NULL,
    IdCliente INT           NULL
);
GO

IF OBJECT_ID('dbo.Venta_Por_Producto', 'U') IS NULL
CREATE TABLE dbo.Venta_Por_Producto (
    Id             INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Fecha          DATETIME      NOT NULL,
    Producto       NVARCHAR(100) NOT NULL,
    Cantidad       INT           NOT NULL,
    IdVenta        INT           NULL CONSTRAINT FK_Detalle_Venta REFERENCES dbo.Ventas(Id),
    PrecioUnitario DECIMAL(18,2) NOT NULL DEFAULT 0,
    IdArticulo     INT           NULL CONSTRAINT FK_VentaPorProducto_Articulos REFERENCES dbo.ARTICULOS(Id),
    ImporteLinea   DECIMAL(10,2) NULL
);
GO

-- Detalle de lo que se llevo cada cliente fiado.
-- IdProducto guarda el CODIGO del articulo (no el Id).
IF OBJECT_ID('dbo.DETALLE_COMPRAS_FIADO', 'U') IS NULL
CREATE TABLE dbo.DETALLE_COMPRAS_FIADO (
    Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    IdVenta             INT           NOT NULL REFERENCES dbo.Ventas(Id) ON DELETE CASCADE,
    IdProducto          VARCHAR(50)   NOT NULL,
    Cantidad            INT           NOT NULL,
    PrecioCostoUnitario DECIMAL(18,2) NOT NULL DEFAULT 0,
    PrecioVentaUnitario DECIMAL(18,2) NOT NULL DEFAULT 0
);
GO

IF OBJECT_ID('dbo.PAGOS_DEUDORES', 'U') IS NULL
CREATE TABLE dbo.PAGOS_DEUDORES (
    Id            INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    IdCliente     INT           NOT NULL CONSTRAINT FK_Pagos_Clientes REFERENCES dbo.Clientes(Id),
    Fecha         DATETIME      NOT NULL,
    Monto         DECIMAL(18,2) NOT NULL,
    Observaciones VARCHAR(100)  NULL,
    IdMetodoPago  INT           NULL CONSTRAINT FK_PagoDeudor_Metodo REFERENCES dbo.metodos_de_pago(id_metodo)
);
GO

-- Tabla vieja de pagos de fiados (el programa hoy usa PAGOS_DEUDORES).
IF OBJECT_ID('dbo.Pagos_Fiados', 'U') IS NULL
CREATE TABLE dbo.Pagos_Fiados (
    Id          INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    IdCliente   INT           NOT NULL CONSTRAINT FK_Cliente_Pago REFERENCES dbo.Clientes(Id),
    Fecha       DATETIME      NULL DEFAULT GETDATE(),
    Monto       DECIMAL(18,2) NOT NULL,
    Observacion VARCHAR(150)  NULL
);
GO

IF OBJECT_ID('dbo.GananciasDiarias', 'U') IS NULL
CREATE TABLE dbo.GananciasDiarias (
    Fecha DATETIME      NOT NULL PRIMARY KEY,
    Total DECIMAL(18,2) NOT NULL
);
GO

-----------------------------------------------------------------
-- 5. PROVEEDORES Y COMPRAS DE MERCADERIA
-----------------------------------------------------------------

IF OBJECT_ID('dbo.PROVEEDORES', 'U') IS NULL
CREATE TABLE dbo.PROVEEDORES (
    Id       INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Nombre   VARCHAR(100) NOT NULL,
    Cuit     VARCHAR(20)  NULL,
    Telefono VARCHAR(50)  NULL,
    Estado   BIT          NOT NULL DEFAULT 1
);
GO

IF OBJECT_ID('dbo.COMPRAS', 'U') IS NULL
CREATE TABLE dbo.COMPRAS (
    Id             INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    IdProveedor    INT           NOT NULL CONSTRAINT FK_Compra_Proveedor REFERENCES dbo.PROVEEDORES(Id),
    Fecha          DATETIME      NULL DEFAULT GETDATE(),
    TotalCompra    DECIMAL(18,2) NULL,
    NroComprobante VARCHAR(50)   NULL
);
GO

-- IdProducto guarda el CODIGO del articulo (no el Id).
IF OBJECT_ID('dbo.DETALLE_COMPRAS', 'U') IS NULL
CREATE TABLE dbo.DETALLE_COMPRAS (
    Id                  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    IdCompra            INT           NOT NULL CONSTRAINT FK_Detalle_Compra REFERENCES dbo.COMPRAS(Id),
    IdProducto          NVARCHAR(50)  NULL,
    Cantidad            INT           NOT NULL,
    PrecioCostoUnitario DECIMAL(18,2) NULL
);
GO

-- IdCompra es NULL cuando se paga deuda sin compra asociada.
-- IdMetodoPago acepta NULL porque al guardar una compra el programa
-- registra el pago sin metodo.
IF OBJECT_ID('dbo.PAGOS_PROVEEDORES', 'U') IS NULL
CREATE TABLE dbo.PAGOS_PROVEEDORES (
    Id            INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    IdProveedor   INT           NOT NULL CONSTRAINT FK_Pago_Proveedor REFERENCES dbo.PROVEEDORES(Id),
    IdCompra      INT           NULL CONSTRAINT FK_Pago_Compra REFERENCES dbo.COMPRAS(Id),
    Monto         DECIMAL(18,2) NULL,
    Fecha         DATETIME      NULL DEFAULT GETDATE(),
    IdMetodoPago  INT           NULL CONSTRAINT FK_Pago_Metodo REFERENCES dbo.metodos_de_pago(id_metodo),
    Observaciones VARCHAR(200)  NULL,
    TotalCompra   DECIMAL(10,2) NULL
);
GO

-----------------------------------------------------------------
-- 6. PAGOS VARIOS (gastos)
-----------------------------------------------------------------

IF OBJECT_ID('dbo.CATEGORIAS_PAGOS_VARIOS', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.CATEGORIAS_PAGOS_VARIOS (
        IdCategoria INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Nombre      VARCHAR(50) NOT NULL
    );

    INSERT INTO dbo.CATEGORIAS_PAGOS_VARIOS (Nombre) VALUES
        ('Alquiler'),
        ('Sueldo'),
        ('Impuestos'),
        ('Servicios (luz/agua/gas)'),
        ('Insumos de limpieza'),
        ('Mantenimiento'),
        ('Publicidad'),
        ('Contador/Gestor'),
        ('Seguro'),
        ('Varios');
END
GO

IF OBJECT_ID('dbo.PAGOS_VARIOS', 'U') IS NULL
CREATE TABLE dbo.PAGOS_VARIOS (
    IdPago       INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    IdCategoria  INT           NOT NULL FOREIGN KEY REFERENCES dbo.CATEGORIAS_PAGOS_VARIOS(IdCategoria),
    IdMetodoPago INT           NOT NULL FOREIGN KEY REFERENCES dbo.metodos_de_pago(id_metodo),
    Monto        DECIMAL(18,2) NOT NULL,
    Fecha        DATETIME      NOT NULL DEFAULT GETDATE(),
    Observacion  VARCHAR(200)  NULL
);
GO

-----------------------------------------------------------------
-- 7. CONFIGURACION (impresora de tickets, una sola fila Id = 1)
-----------------------------------------------------------------

IF OBJECT_ID('dbo.CONFIGURACION', 'U') IS NULL
CREATE TABLE dbo.CONFIGURACION (
    Id              INT NOT NULL PRIMARY KEY CHECK (Id = 1),
    NombreImpresora VARCHAR(200) NOT NULL
);
GO

IF NOT EXISTS (SELECT 1 FROM dbo.CONFIGURACION WHERE Id = 1)
    INSERT INTO dbo.CONFIGURACION (Id, NombreImpresora) VALUES (1, 'Microsoft Print to PDF');
GO

-----------------------------------------------------------------
-- 8. AUDITORIA DE VENTAS ELIMINADAS Y DEVOLUCION DE STOCK
-- Borrar una venta ya no es un DELETE suelto: el programa guarda aca
-- QUIEN la borro, CUANDO y POR QUE, junto con una copia de la venta y
-- de sus lineas, y devuelve el stock a los articulos.
-----------------------------------------------------------------

IF OBJECT_ID('dbo.VENTAS_ELIMINADAS', 'U') IS NULL
CREATE TABLE dbo.VENTAS_ELIMINADAS (
    IdAuditoria      INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    IdVenta          INT           NOT NULL,           -- numero que tenia la venta
    FechaVenta       DATETIME      NOT NULL,
    Total            DECIMAL(18,2) NOT NULL,
    IdMetodo         INT           NULL,
    MetodoPago       NVARCHAR(100) NULL,               -- nombre al momento de borrar
    IdCliente        INT           NULL,               -- si era un fiado
    FechaEliminacion DATETIME      NOT NULL CONSTRAINT DF_VentasEliminadas_Fecha DEFAULT GETDATE(),
    Usuario          NVARCHAR(256) NOT NULL,           -- usuario de Windows
    Equipo           NVARCHAR(128) NOT NULL,
    Motivo           NVARCHAR(300) NOT NULL,
    Responsable      NVARCHAR(100) NULL                -- nombre que escribio quien elimino la venta
);
GO

-- Bases creadas antes de pedir el nombre de quien elimina: se agrega la columna (las eliminaciones viejas quedan sin nombre).
IF OBJECT_ID('dbo.VENTAS_ELIMINADAS', 'U') IS NOT NULL AND COL_LENGTH('dbo.VENTAS_ELIMINADAS', 'Responsable') IS NULL
    ALTER TABLE dbo.VENTAS_ELIMINADAS ADD Responsable NVARCHAR(100) NULL;
GO

IF OBJECT_ID('dbo.VENTAS_ELIMINADAS_DETALLE', 'U') IS NULL
CREATE TABLE dbo.VENTAS_ELIMINADAS_DETALLE (
    Id             INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    IdAuditoria    INT           NOT NULL CONSTRAINT FK_VentasElimDetalle_Auditoria REFERENCES dbo.VENTAS_ELIMINADAS(IdAuditoria),
    IdArticulo     INT           NULL,
    Producto       NVARCHAR(100) NOT NULL,
    Cantidad       INT           NOT NULL,
    PrecioUnitario DECIMAL(18,2) NOT NULL,
    ImporteLinea   DECIMAL(18,2) NULL,
    StockRepuesto  BIT           NOT NULL               -- 1 = se devolvieron las unidades al stock
);
GO

-- Marca las lineas cuyo stock NO se pudo descontar al vender (no habia stock suficiente):
-- al borrar esa venta no hay nada que devolver. Las ventas anteriores quedan en 1.
IF COL_LENGTH('dbo.Venta_Por_Producto', 'StockDescontado') IS NULL
    ALTER TABLE dbo.Venta_Por_Producto ADD StockDescontado BIT NOT NULL CONSTRAINT DF_VentaPorProducto_StockDescontado DEFAULT 1;
GO

-- ---------------------------------------------------------------
-- 9. Cambios masivos de precios: informe y rollback del ultimo cambio.
-- Cada cambio masivo guarda una cabecera y el antes/despues de cada articulo tocado.
-- "Revertido" marca que el cambio ya se deshizo (solo se puede deshacer el ultimo).
-- ---------------------------------------------------------------
IF OBJECT_ID('dbo.AJUSTES_PRECIOS', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AJUSTES_PRECIOS (
        Id             INT IDENTITY(1,1) CONSTRAINT PK_AjustesPrecios PRIMARY KEY,
        Fecha          DATETIME      NOT NULL CONSTRAINT DF_AjustesPrecios_Fecha DEFAULT GETDATE(),
        Usuario        NVARCHAR(100) NULL,
        Alcance        NVARCHAR(200) NOT NULL,
        TipoAjuste     VARCHAR(20)   NOT NULL,
        Valor          DECIMAL(18,4) NOT NULL,
        Excepciones    NVARCHAR(500) NULL,
        Revertido      BIT           NOT NULL CONSTRAINT DF_AjustesPrecios_Revertido DEFAULT 0,
        FechaRevertido DATETIME      NULL
    );
END
GO

IF OBJECT_ID('dbo.AJUSTES_PRECIOS_DETALLE', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AJUSTES_PRECIOS_DETALLE (
        Id             INT IDENTITY(1,1) CONSTRAINT PK_AjustesPreciosDetalle PRIMARY KEY,
        IdAjuste       INT           NOT NULL,
        IdArticulo     INT           NOT NULL,
        Codigo         VARCHAR(50)   NULL,
        Nombre         VARCHAR(100)  NULL,
        CostoAntes     DECIMAL(18,2) NOT NULL,
        CostoDespues   DECIMAL(18,2) NOT NULL,
        PrecioAntes    DECIMAL(18,2) NOT NULL,
        PrecioDespues  DECIMAL(18,2) NOT NULL
    );
    CREATE INDEX IX_AjustesPreciosDetalle_Ajuste ON dbo.AJUSTES_PRECIOS_DETALLE (IdAjuste);
END
GO

-- ---------------------------------------------------------------
-- 10. PAGOS MIXTOS (una venta puede pagarse con varios medios).
--
-- PagosVenta guarda UNA FILA POR MEDIO de cada venta nueva:
--   MontoBase  = parte del subtotal de productos que se paga con ese medio (la suma de las filas = subtotal de la venta)
--   Porcentaje = recargo/descuento del medio al momento de cobrar (queda congelado: si despues cambia el porcentaje
--                del medio, la venta no cambia)
--   Recargo    = ROUND(MontoBase * Porcentaje / 100, 2), por fila
--   Total      = MontoBase + Recargo  = lo que entra a la caja por ese medio
--   Ventas.Total = suma de los Total de sus filas. Ventas.id_metodo queda con el medio de mayor importe (el "principal"):
--   asi cualquier consulta o version vieja del programa sigue viendo la venta.
--
-- Las ventas HISTORICAS (anteriores a este cambio) NO se tocan ni se copian: no tienen filas en PagosVenta y la vista
-- vw_PagosVenta les deriva una fila desde Ventas.id_metodo y Ventas.Total (EsHistorica = 1; MontoBase y Recargo = NULL
-- porque el subtotal original nunca se guardo). Todos los informes leen la vista, no la tabla.
-- ---------------------------------------------------------------
IF OBJECT_ID('dbo.PagosVenta', 'U') IS NULL
CREATE TABLE dbo.PagosVenta (
    Id         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PagosVenta PRIMARY KEY,
    IdVenta    INT           NOT NULL CONSTRAINT FK_PagosVenta_Ventas  REFERENCES dbo.Ventas(Id) ON DELETE CASCADE,
    Orden      TINYINT       NOT NULL,                 -- 1, 2, 3... en el orden en que se cargaron
    id_metodo  INT           NOT NULL CONSTRAINT FK_PagosVenta_Metodo  REFERENCES dbo.metodos_de_pago(id_metodo),
    MontoBase  DECIMAL(18,2) NOT NULL,
    Porcentaje DECIMAL(5,2)  NOT NULL,
    Recargo    DECIMAL(18,2) NOT NULL,
    Total      DECIMAL(18,2) NOT NULL,
    CONSTRAINT UQ_PagosVenta_Orden UNIQUE (IdVenta, Orden),
    CONSTRAINT CK_PagosVenta_Total CHECK (Total = MontoBase + Recargo)
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_PagosVenta_Metodo' AND object_id = OBJECT_ID('dbo.PagosVenta'))
    CREATE INDEX IX_PagosVenta_Metodo ON dbo.PagosVenta (id_metodo) INCLUDE (IdVenta, Total);
GO

-- Constancia de los pagos de una venta eliminada (la cabecera ya guarda los medios en MetodoPago).
IF OBJECT_ID('dbo.VENTAS_ELIMINADAS_PAGOS', 'U') IS NULL
CREATE TABLE dbo.VENTAS_ELIMINADAS_PAGOS (
    Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_VentasElimPagos PRIMARY KEY,
    IdAuditoria INT           NOT NULL CONSTRAINT FK_VentasElimPagos_Auditoria REFERENCES dbo.VENTAS_ELIMINADAS(IdAuditoria) ON DELETE CASCADE,
    Orden       INT           NOT NULL,
    IdMetodo    INT           NULL,
    MetodoPago  NVARCHAR(100) NULL,                    -- nombre al momento de borrar
    MontoBase   DECIMAL(18,2) NULL,
    Porcentaje  DECIMAL(5,2)  NULL,
    Recargo     DECIMAL(18,2) NULL,
    Total       DECIMAL(18,2) NOT NULL
);
GO

-- Una fila por (venta, medio de pago): las nuevas salen de PagosVenta; las historicas se derivan de Ventas.
IF OBJECT_ID('dbo.vw_PagosVenta', 'V') IS NOT NULL
    DROP VIEW dbo.vw_PagosVenta;
GO

CREATE VIEW dbo.vw_PagosVenta AS
    SELECT P.IdVenta,
           V.Fecha,
           CAST(P.Orden AS INT)     AS Orden,
           P.id_metodo,
           P.MontoBase,
           P.Porcentaje,
           P.Recargo,
           P.Total,
           CAST(0 AS BIT)           AS EsHistorica
    FROM dbo.PagosVenta P
    INNER JOIN dbo.Ventas V ON V.Id = P.IdVenta
    UNION ALL
    SELECT V.Id,
           V.Fecha,
           1,
           V.id_metodo,
           CAST(NULL AS DECIMAL(18,2)),
           CAST(ISNULL(M.porcentaje, 0) AS DECIMAL(5,2)),
           CAST(NULL AS DECIMAL(18,2)),
           V.Total,
           CAST(1 AS BIT)
    FROM dbo.Ventas V
    LEFT JOIN dbo.metodos_de_pago M ON M.id_metodo = V.id_metodo
    WHERE V.id_metodo IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM dbo.PagosVenta P WHERE P.IdVenta = V.Id);
GO

-- ---------------------------------------------------------------
-- 11. EMPLEADOS (CAJEROS) Y TURNOS DE CAJA
--
-- Empleados: baja logica con Activo (no se borran: los turnos viejos los siguen nombrando).
-- TurnosCaja: un turno arranca cuando se confirma el primer cajero (FechaHoraInicio) y termina con "Cerrar caja"
--             (FechaHoraCierre). Abierto = FechaHoraCierre IS NULL. Solo puede haber UN turno abierto a la vez.
-- TurnosCajaEmpleados: los cajeros de cada turno (hasta 3; el maximo lo controla el programa en una transaccion).
-- El informe del cierre usa la franja [FechaHoraInicio, FechaHoraCierre]: las ventas no guardan el turno.
-- ---------------------------------------------------------------
IF OBJECT_ID('dbo.Empleados', 'U') IS NULL
CREATE TABLE dbo.Empleados (
    Id        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Empleados PRIMARY KEY,
    Nombre    NVARCHAR(100) NOT NULL,
    Activo    BIT           NOT NULL CONSTRAINT DF_Empleados_Activo DEFAULT 1,
    FechaAlta DATETIME      NOT NULL CONSTRAINT DF_Empleados_FechaAlta DEFAULT GETDATE(),
    CONSTRAINT CK_Empleados_Nombre CHECK (LEN(LTRIM(RTRIM(Nombre))) > 0)
);
GO

-- Sin nombres repetidos (la intercalacion de la base no distingue mayusculas: "Ana" y "ANA" son el mismo).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UQ_Empleados_Nombre' AND object_id = OBJECT_ID('dbo.Empleados'))
    CREATE UNIQUE INDEX UQ_Empleados_Nombre ON dbo.Empleados (Nombre);
GO

IF OBJECT_ID('dbo.TurnosCaja', 'U') IS NULL
CREATE TABLE dbo.TurnosCaja (
    Id              INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_TurnosCaja PRIMARY KEY,
    FechaHoraInicio DATETIME NOT NULL CONSTRAINT DF_TurnosCaja_Inicio DEFAULT GETDATE(),
    FechaHoraCierre DATETIME NULL,
    CONSTRAINT CK_TurnosCaja_Rango CHECK (FechaHoraCierre IS NULL OR FechaHoraCierre >= FechaHoraInicio)
);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_TurnosCaja_Abierto' AND object_id = OBJECT_ID('dbo.TurnosCaja'))
    CREATE INDEX IX_TurnosCaja_Abierto ON dbo.TurnosCaja (FechaHoraCierre) INCLUDE (FechaHoraInicio);
GO

IF OBJECT_ID('dbo.TurnosCajaEmpleados', 'U') IS NULL
CREATE TABLE dbo.TurnosCajaEmpleados (
    IdTurno          INT      NOT NULL CONSTRAINT FK_TurnosCajaEmpleados_Turno    REFERENCES dbo.TurnosCaja(Id) ON DELETE CASCADE,
    IdEmpleado       INT      NOT NULL CONSTRAINT FK_TurnosCajaEmpleados_Empleado REFERENCES dbo.Empleados(Id),
    FechaHoraIngreso DATETIME NOT NULL CONSTRAINT DF_TurnosCajaEmpleados_Ingreso DEFAULT GETDATE(),
    CONSTRAINT PK_TurnosCajaEmpleados PRIMARY KEY (IdTurno, IdEmpleado)   -- el mismo cajero no se repite en un turno
);
GO

PRINT 'Base CATALOGO_DB_RECUPERADA lista.';
GO
