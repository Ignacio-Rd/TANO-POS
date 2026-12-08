-- Quita todo lo que cargó Cargar-DatosDemo.sql (lo marcado [DEMO] / DEMO###) y deja los fondos iniciales en 0.
-- No toca ningún otro dato de la base.

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

DECLARE @ventas TABLE (Id int);
INSERT INTO @ventas SELECT DISTINCT IdVenta FROM Venta_Por_Producto WHERE Producto LIKE '[[]DEMO]%' AND IdVenta IS NOT NULL;

DELETE FROM Venta_Por_Producto WHERE IdVenta IN (SELECT Id FROM @ventas);
DELETE FROM Ventas WHERE Id IN (SELECT Id FROM @ventas);

DELETE FROM PAGOS_DEUDORES WHERE IdCliente IN (SELECT Id FROM Clientes WHERE Nombre LIKE '[[]DEMO]%');
DELETE FROM Clientes WHERE Nombre LIKE '[[]DEMO]%';

DELETE FROM PAGOS_PROVEEDORES WHERE IdCompra IN (SELECT Id FROM COMPRAS WHERE NroComprobante LIKE 'DEMO-%');
DELETE FROM DETALLE_COMPRAS WHERE IdCompra IN (SELECT Id FROM COMPRAS WHERE NroComprobante LIKE 'DEMO-%');
DELETE FROM COMPRAS WHERE NroComprobante LIKE 'DEMO-%';
DELETE FROM PROVEEDORES WHERE Nombre LIKE '[[]DEMO]%';

DELETE FROM PAGOS_VARIOS WHERE Observacion LIKE '[[]DEMO]%';

DELETE FROM ARTICULOS WHERE Codigo LIKE 'DEMO%';
DELETE FROM MARCAS WHERE Descripcion LIKE '[[]DEMO]%';
DELETE FROM CATEGORIAS WHERE Descripcion LIKE '[[]DEMO]%';

UPDATE metodos_de_pago SET fondo_inicial = 0 WHERE metodo_pago IN ('Efectivo', 'Mercado Pago');

COMMIT TRANSACTION;

SELECT 'Articulos demo restantes' AS Concepto, COUNT(*) AS Cantidad FROM ARTICULOS WHERE Codigo LIKE 'DEMO%'
UNION ALL SELECT 'Ventas totales en la base', COUNT(*) FROM Ventas;
