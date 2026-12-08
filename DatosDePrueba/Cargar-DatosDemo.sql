-- Datos de prueba para TANO POS. Todo lo que carga este script lleva la marca [DEMO] (o el código DEMO###),
-- así Borrar-DatosDemo.sql lo puede sacar sin tocar nada tuyo.
-- Base: CATALOGO_DB_RECUPERADA. Se ejecuta una sola vez (si ya hay datos demo, avisa y no hace nada).

SET NOCOUNT ON;
SET XACT_ABORT ON;

IF EXISTS (SELECT 1 FROM ARTICULOS WHERE Codigo LIKE 'DEMO%')
BEGIN
    RAISERROR('Ya hay datos demo cargados. Ejecutá primero Borrar-DatosDemo.sql si querés recargarlos.', 16, 1);
    RETURN;
END

BEGIN TRANSACTION;

-- ---------- Fondo inicial (informativo; el de Efectivo entra al efectivo neto) ----------
UPDATE metodos_de_pago SET fondo_inicial = 10000 WHERE metodo_pago = 'Efectivo';
UPDATE metodos_de_pago SET fondo_inicial = 20000 WHERE metodo_pago = 'Mercado Pago';

-- ---------- Marcas y rubros ----------
INSERT INTO MARCAS (Descripcion) VALUES ('[DEMO] Coca-Cola'), ('[DEMO] Arcor'), ('[DEMO] La Serenisima'), ('[DEMO] Varios');
INSERT INTO CATEGORIAS (Descripcion) VALUES ('[DEMO] Bebidas'), ('[DEMO] Golosinas'), ('[DEMO] Lacteos'), ('[DEMO] Almacen');

DECLARE @mCoca int = (SELECT Id FROM MARCAS WHERE Descripcion = '[DEMO] Coca-Cola');
DECLARE @mArcor int = (SELECT Id FROM MARCAS WHERE Descripcion = '[DEMO] Arcor');
DECLARE @mSere int = (SELECT Id FROM MARCAS WHERE Descripcion = '[DEMO] La Serenisima');
DECLARE @mVar int = (SELECT Id FROM MARCAS WHERE Descripcion = '[DEMO] Varios');
DECLARE @cBeb int = (SELECT Id FROM CATEGORIAS WHERE Descripcion = '[DEMO] Bebidas');
DECLARE @cGol int = (SELECT Id FROM CATEGORIAS WHERE Descripcion = '[DEMO] Golosinas');
DECLARE @cLac int = (SELECT Id FROM CATEGORIAS WHERE Descripcion = '[DEMO] Lacteos');
DECLARE @cAlm int = (SELECT Id FROM CATEGORIAS WHERE Descripcion = '[DEMO] Almacen');

-- ---------- Artículos (el stock ya está descontado por las ventas de abajo) ----------
INSERT INTO ARTICULOS (Codigo, Nombre, Descripcion, IdMarca, IdCategoria, ImagenUrl, Precio, Stock, PrecioCosto) VALUES
('DEMO001', '[DEMO] Coca-Cola 500ml',   'Gaseosa cola 500ml',  @mCoca, @cBeb, '', 1800, 34, 1200),
('DEMO002', '[DEMO] Coca-Cola 1,5L',    'Gaseosa cola 1,5L',   @mCoca, @cBeb, '', 3200, 22, 2300),
('DEMO003', '[DEMO] Agua Mineral 500ml','Agua sin gas',        @mVar,  @cBeb, '', 1000, 55, 600),
('DEMO004', '[DEMO] Alfajor Triple',    'Alfajor triple',      @mArcor,@cGol, '',  900, 70, 550),
('DEMO005', '[DEMO] Chocolate 100g',    'Tableta de chocolate',@mArcor,@cGol, '', 2500, 27, 1700),
('DEMO006', '[DEMO] Caramelos x10',     'Bolsa de caramelos',  @mArcor,@cGol, '',  500, 92, 280),
('DEMO007', '[DEMO] Leche Entera 1L',   'Leche larga vida',    @mSere, @cLac, '', 1700, 29, 1250),
('DEMO008', '[DEMO] Yogur Bebible 1L',  'Yogur frutilla',      @mSere, @cLac, '', 2100, 17, 1500),
('DEMO009', '[DEMO] Queso Cremoso kg',  'Queso por kilo',      @mSere, @cLac, '', 7500, 10, 5800),
('DEMO010', '[DEMO] Fideos 500g',       'Fideos spaghetti',    @mVar,  @cAlm, '', 1600, 41, 1050),
('DEMO011', '[DEMO] Arroz 1kg',         'Arroz largo fino',    @mVar,  @cAlm, '', 2200, 27, 1500),
('DEMO012', '[DEMO] Aceite 900ml',      'Aceite de girasol',   @mVar,  @cAlm, '', 3900, 16, 2900);

-- ---------- Proveedores y clientes ----------
INSERT INTO PROVEEDORES (Nombre, Cuit, Telefono, Estado) VALUES
('[DEMO] Distribuidora Norte', '30-11111111-1', '11 5555-0001', 1),
('[DEMO] Mayorista Sur',       '30-22222222-2', '11 5555-0002', 1);

INSERT INTO Clientes (Nombre, NumeroID, Estado) VALUES
('[DEMO] Juan Perez',        '20111111', 1),
('[DEMO] Maria Gomez',       '20222222', 1),
('[DEMO] Kiosco Don Carlos', '20333333', 1);

-- ---------- Ventas (con el recargo de cada método, igual que la registradora) ----------
CREATE TABLE #v (k int, dias int, hh int, mm int, metodo varchar(50), cliente varchar(100) NULL);
CREATE TABLE #i (k int, codigo varchar(50), cant int);

INSERT INTO #v (k, dias, hh, mm, metodo, cliente) VALUES
( 1, 0,  8, 15, 'Efectivo',      NULL),
( 2, 0,  9, 40, 'Efectivo',      NULL),
( 3, 0, 11,  5, 'Débito',        NULL),
( 4, 0, 12, 30, 'Mercado Pago',  NULL),
( 5, 0, 14, 10, 'Transferencia', NULL),
( 6, 0, 16, 45, 'FIADO',         '[DEMO] Juan Perez'),
( 7, 0, 18, 20, 'Crédito',       NULL),
( 8, 1,  9,  0, 'Efectivo',      NULL),
( 9, 1, 13, 25, 'Ualá',          NULL),
(10, 1, 17, 50, 'FIADO',         '[DEMO] Maria Gomez'),
(11, 2, 10, 10, 'Efectivo',      NULL),
(12, 2, 15, 35, 'Débito',        NULL),
(13, 2, 19,  5, 'Mercado Pago',  NULL),
(14, 3, 11, 45, 'Efectivo',      NULL),
(15, 3, 18, 15, 'FIADO',         '[DEMO] Kiosco Don Carlos'),
(16, 3, 20,  0, 'Transferencia', NULL);

INSERT INTO #i (k, codigo, cant) VALUES
( 1,'DEMO001',2),( 1,'DEMO004',3),
( 2,'DEMO007',2),( 2,'DEMO010',1),
( 3,'DEMO002',1),( 3,'DEMO005',2),
( 4,'DEMO003',4),( 4,'DEMO006',5),
( 5,'DEMO009',1),( 5,'DEMO011',2),
( 6,'DEMO012',1),( 6,'DEMO001',3),( 6,'DEMO010',2),
( 7,'DEMO008',2),( 7,'DEMO004',4),
( 8,'DEMO001',1),( 8,'DEMO006',4),
( 9,'DEMO002',2),( 9,'DEMO005',1),
(10,'DEMO009',1),(10,'DEMO007',3),
(11,'DEMO004',6),(11,'DEMO003',2),
(12,'DEMO012',2),(12,'DEMO011',1),
(13,'DEMO001',4),(13,'DEMO008',1),
(14,'DEMO010',3),(14,'DEMO007',1),
(15,'DEMO002',3),(15,'DEMO004',5),
(16,'DEMO005',2),(16,'DEMO001',2);

DECLARE @k int, @dias int, @hh int, @mm int, @metodo varchar(50), @cliente varchar(100);
DECLARE @idMetodo int, @pct decimal(9,2), @idCliente int, @fecha datetime, @total decimal(18,2), @idVenta int;

DECLARE cur CURSOR LOCAL FAST_FORWARD FOR SELECT k, dias, hh, mm, metodo, cliente FROM #v ORDER BY k;
OPEN cur;
FETCH NEXT FROM cur INTO @k, @dias, @hh, @mm, @metodo, @cliente;
WHILE @@FETCH_STATUS = 0
BEGIN
    SELECT @idMetodo = id_metodo, @pct = porcentaje FROM metodos_de_pago WHERE metodo_pago = @metodo;
    SET @idCliente = CASE WHEN @cliente IS NULL THEN NULL ELSE (SELECT Id FROM Clientes WHERE Nombre = @cliente) END;
    SET @fecha = DATEADD(MINUTE, @hh * 60 + @mm, CAST(DATEADD(DAY, -@dias, CAST(GETDATE() AS date)) AS datetime));

    SELECT @total = SUM(ROUND(a.Precio * i.cant * (1 + @pct / 100.0), 2))
    FROM #i i INNER JOIN ARTICULOS a ON a.Codigo = i.codigo WHERE i.k = @k;

    INSERT INTO Ventas (Fecha, Total, id_metodo, IdCliente) VALUES (@fecha, @total, @idMetodo, @idCliente);
    SET @idVenta = SCOPE_IDENTITY();

    INSERT INTO Venta_Por_Producto (IdVenta, IdArticulo, Fecha, Producto, Cantidad, PrecioUnitario, ImporteLinea, StockDescontado)
    SELECT @idVenta, a.Id, @fecha, a.Nombre, i.cant, a.Precio, ROUND(a.Precio * i.cant * (1 + @pct / 100.0), 2), 1
    FROM #i i INNER JOIN ARTICULOS a ON a.Codigo = i.codigo WHERE i.k = @k;

    FETCH NEXT FROM cur INTO @k, @dias, @hh, @mm, @metodo, @cliente;
END
CLOSE cur; DEALLOCATE cur;
DROP TABLE #v; DROP TABLE #i;

-- ---------- Cobros a deudores ----------
INSERT INTO PAGOS_DEUDORES (IdCliente, Fecha, Monto, Observaciones, IdMetodoPago)
SELECT c.Id, DATEADD(HOUR, -3, GETDATE()), 5000, '[DEMO] Entrega parcial', (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'Efectivo')
FROM Clientes c WHERE c.Nombre = '[DEMO] Juan Perez';

INSERT INTO PAGOS_DEUDORES (IdCliente, Fecha, Monto, Observaciones, IdMetodoPago)
SELECT c.Id, DATEADD(DAY, -1, GETDATE()), 4000, '[DEMO] Entrega parcial', (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'Transferencia')
FROM Clientes c WHERE c.Nombre = '[DEMO] Maria Gomez';

-- ---------- Compra a proveedor (con pago parcial: queda deuda) ----------
DECLARE @prov int = (SELECT Id FROM PROVEEDORES WHERE Nombre = '[DEMO] Distribuidora Norte');
DECLARE @compra int;
INSERT INTO COMPRAS (IdProveedor, Fecha, TotalCompra, NroComprobante)
VALUES (@prov, DATEADD(DAY, -2, GETDATE()), 60000, 'DEMO-0001');
SET @compra = SCOPE_IDENTITY();

INSERT INTO DETALLE_COMPRAS (IdCompra, IdProducto, Cantidad, PrecioCostoUnitario) VALUES
(@compra, 'DEMO001', 20, 1200),
(@compra, 'DEMO002', 10, 2300),
(@compra, 'DEMO003', 20, 600);

INSERT INTO PAGOS_PROVEEDORES (IdProveedor, IdCompra, Monto, Fecha, IdMetodoPago, Observaciones, TotalCompra)
VALUES (@prov, @compra, 25000, DATEADD(DAY, -2, GETDATE()), (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'Efectivo'), '[DEMO] Pago parcial', 60000);

-- ---------- Gastos varios ----------
DECLARE @cat1 int = (SELECT MIN(IdCategoria) FROM CATEGORIAS_PAGOS_VARIOS);
DECLARE @cat2 int = (SELECT MAX(IdCategoria) FROM CATEGORIAS_PAGOS_VARIOS);
INSERT INTO PAGOS_VARIOS (IdCategoria, IdMetodoPago, Monto, Fecha, Observacion) VALUES
(@cat1, (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'Efectivo'),      3500, DATEADD(HOUR, -4, GETDATE()), '[DEMO] Gasto en efectivo'),
(@cat2, (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'Transferencia'), 8000, DATEADD(DAY, -1, GETDATE()),  '[DEMO] Gasto por transferencia');

COMMIT TRANSACTION;

SELECT 'Ventas demo' AS Concepto, COUNT(*) AS Cantidad FROM Ventas v WHERE EXISTS (SELECT 1 FROM Venta_Por_Producto p WHERE p.IdVenta = v.Id AND p.Producto LIKE '[[]DEMO]%')
UNION ALL SELECT 'Articulos demo', COUNT(*) FROM ARTICULOS WHERE Codigo LIKE 'DEMO%'
UNION ALL SELECT 'Clientes demo', COUNT(*) FROM Clientes WHERE Nombre LIKE '[[]DEMO]%';
