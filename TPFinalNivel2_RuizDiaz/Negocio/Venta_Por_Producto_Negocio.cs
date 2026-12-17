using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Negocios;
using Negocio_;
using Negocio_.Calculos;
using Dominio;
using System.Data;
using System.Data.SqlClient;



namespace Negocio_
{
    public class Venta_Por_Producto_Negocio
    {


        public TICKET Agregar_Venta_Producto(List<Articulos> producto_Vendidos, DateTime fecha, int idVenta, decimal TOTAL, string impuestos, decimal TOTALFINAL)
        {

            if (producto_Vendidos == null)
                throw new ArgumentNullException(nameof(producto_Vendidos));
            Articulos art = new Articulos();

            ArticuloNegocio artNegocio = new ArticuloNegocio();

            // Diccionario para almacenar el ID del Artículo como clave, y la Cantidad acumulada como valor.
            Dictionary<int, int> cantidadesAcumuladas = new Dictionary<int, int>();

            // Necesitamos una referencia a los detalles del artículo (Nombre, Precio)
            // Usaremos un diccionario para almacenar los datos únicos del artículo.
            Dictionary<int, Articulos> detallesArticulos = new Dictionary<int, Articulos>();


            // 1. Acumulamos cantidades y guardamos una referencia de los datos


            foreach (var producto in producto_Vendidos)
            {

                if (producto == null || producto.Id == 0) continue;

                int idArticulo = producto.Id;

                // A) Acumular Cantidad
                if (cantidadesAcumuladas.ContainsKey(idArticulo))
                {
                    cantidadesAcumuladas[idArticulo] += 1;
                }
                else
                {
                    cantidadesAcumuladas.Add(idArticulo, 1);

                    // B) Guardar una referencia del objeto Articulos (tiene Nombre y Precio)
                    if (!detallesArticulos.ContainsKey(idArticulo))
                    {
                        detallesArticulos.Add(idArticulo, producto);
                    }
                }


            }

            // 2. Recorremos los artículos únicos (por ID)
            foreach (var idArticulo in cantidadesAcumuladas.Keys)
            {
                int cantidadVendida = cantidadesAcumuladas[idArticulo];
                Articulos detalle = detallesArticulos[idArticulo];

                // 3. 🚨 OBTENEMOS EL PRECIO 🚨
                // Suponemos que tu objeto Articulos (detalle) tiene la propiedad Precio,
                // o la consultamos aquí si no la tiene:
                decimal precioUnitario = artNegocio.ObtenerPrecioPorId(idArticulo);
                decimal Importe = precioUnitario * cantidadVendida;

                // El resto de tu lógica para InsertarVenta (sin la lógica obsoleta de ActualizarVenta)

                InsertarVenta(
                    idVenta,
                    idArticulo,
                    fecha,
                    detalle.Nombre,
                    cantidadVendida,
                    precioUnitario,
                    Importe

                );


            }

            TICKET ticketFinal = FinalizarVentaYPrepararImpresion(idVenta, fecha, ObtenerDetallePorId(idVenta), TOTAL, impuestos, TOTALFINAL);

            return ticketFinal;






        }


        private int ObtenerCantidad(DateTime fecha, string producto)
        {
            AccesoDATOS datos = new AccesoDATOS();
            {
                datos.SetearConsultaClear("SELECT Cantidad FROM Venta_Por_Producto WHERE Fecha = @fecha AND Producto = @producto");
                datos.setearParametro("@fecha", fecha);
                datos.setearParametro("@producto", producto);
                datos.EjecutarLectura();

                int cantidad = 0;
                if (datos.Lector.Read())
                    cantidad = (int)datos.Lector["Cantidad"];

                datos.Lector.Close();
                return cantidad;
            }
        }

        private void ActualizarVenta(DateTime fecha, string producto, int cantidad)
        {
            AccesoDATOS datos = new AccesoDATOS();
            {
                datos.SetearConsultaClear("UPDATE Venta_Por_Producto SET Cantidad = @cantidad WHERE Fecha = @fecha AND Producto = @producto");
                datos.setearParametro("@cantidad", cantidad);
                datos.setearParametro("@fecha", fecha);
                datos.setearParametro("@producto", producto);
                datos.EjecutarAccionNUEVO();
            }
        }

        private void InsertarVenta(int idVenta, int idArticulo, DateTime fecha, string producto, int cantidad, decimal precioUnitario, decimal Importe)
        {
            AccesoDATOS datos = new AccesoDATOS();
            {
                Console.WriteLine($"Insertando -> IdVenta: {idVenta}, IdArticulo: {idArticulo}, Producto: {producto}, Cantidad: {cantidad}, Precio: {precioUnitario}");

                // 🚨 CONSULTA FINAL CON LAS NUEVAS COLUMNAS 🚨
                datos.SetearConsultaClear("INSERT INTO Venta_Por_Producto(IdVenta, IdArticulo, Fecha, Producto, Cantidad, PrecioUnitario, ImporteLinea) VALUES (@idVenta, @idArticulo, @fecha, @producto, @cantidad, @precioUnitario, @Importe)");

                // Seteo de los 6 parámetros
                datos.setearParametro("@idVenta", idVenta);
                datos.setearParametro("@idArticulo", idArticulo); // Nuevo
                datos.setearParametro("@fecha", fecha);
                datos.setearParametro("@producto", producto);
                datos.setearParametro("@cantidad", cantidad);
                datos.setearParametro("@PrecioUnitario", precioUnitario); // Nuevo
                datos.setearParametro("@Importe", Importe);

                datos.EjecutarAccionNUEVO();
            }
        }

        public List<Venta_Por_Producto> ObtenerDetallePorId(int idVenta)
        {
            AccesoDATOS datos = new AccesoDATOS();
            List<Venta_Por_Producto> productos = new List<Venta_Por_Producto>();

            try
            {
                // 1. QUERY CON JOIN: el recargo de las líneas sale del pago de la venta. Con un solo medio es el porcentaje de ese
                //    medio (el de la venta histórica es el que tiene hoy el método, como siempre); con varios medios el recargo
                //    no se puede repartir por producto (cada medio recarga solo su parte), así que las líneas se muestran
                //    sin recargo y los recargos están en los pagos de la venta.
                datos.SetearConsulta(@"
    SELECT
        VP.Id, VP.Fecha, VP.IdVenta, VP.IdArticulo, VP.Producto, VP.Cantidad,
        VP.PrecioUnitario, VP.ImporteLinea,
        CASE WHEN PV.Partes > 1 THEN CAST(0 AS decimal(5,2)) ELSE ISNULL(PV.Porcentaje, 0) END AS PorcentajeRecargo -- <--- ESTE NOMBRE ES CLAVE
    FROM Venta_Por_Producto VP
    INNER JOIN Ventas V ON VP.IdVenta = V.Id
    LEFT JOIN (SELECT IdVenta, COUNT(*) AS Partes, MAX(Porcentaje) AS Porcentaje
               FROM vw_PagosVenta WHERE IdVenta = @id GROUP BY IdVenta) PV ON PV.IdVenta = VP.IdVenta
    WHERE VP.IdVenta = @id");

                datos.setearParametro("@id", idVenta);
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {
                    Venta_Por_Producto aux = new Venta_Por_Producto();

                    // Mapeos básicos - Usamos nombres directos para evitar errores de Ordinal
                    aux.Id = (int)datos.Lector["Id"];
                    aux.IdVenta = (int)datos.Lector["IdVenta"];
                    aux.Producto = datos.Lector["Producto"].ToString();
                    aux.Cantidad = (int)datos.Lector["Cantidad"];
                    aux.Fecha = (DateTime)datos.Lector["Fecha"];

                    // --- LÓGICA DE RECARGO ---
                    // Leemos los valores base
                    decimal porcentaje = Convert.ToDecimal(datos.Lector["PorcentajeRecargo"]);
                    decimal precioBase = Convert.ToDecimal(datos.Lector["PrecioUnitario"]);
                    decimal importeBase = Convert.ToDecimal(datos.Lector["ImporteLinea"]);

                    // ASIGNACIÓN AL OBJETO (Asegurate que estos nombres coincidan con tu clase Dominio)
                    aux.Recargo = CalculadoraVenta.RecargoDeLinea(importeBase, porcentaje);
                    aux.PrecioUnitario = Math.Round(precioBase, 2, MidpointRounding.AwayFromZero);
                    aux.ImporteLinea = CalculadoraVenta.ImporteDeLineaConRecargo(importeBase, porcentaje);

                    // UN SOLO ADD
                    productos.Add(aux);
                }

                datos.Lector.Close();
                return productos;
            }
            catch (Exception ex)
            {
                // Si el problema persiste, es un error de lectura de NULLs (DBNull).
                // Si las columnas FK (IdVenta, IdArticulo) aceptan NULLs en la BD, se necesita un check de IsDBNull.
                throw new Exception("Error al obtener detalle de venta: " + ex.Message, ex);
            }
            finally
            {
                datos.CerrarConexion();
            }
        }

        public TICKET FinalizarVentaYPrepararImpresion(int id_venta, DateTime fecha, List<Venta_Por_Producto> productos, decimal total, string impuesto, decimal TotalFinal,
                                                       List<PagoVenta> pagos = null)
        {
            TICKET ticket = new TICKET();

            ticket.IdVenta = id_venta;
            ticket.fechaVenta = fecha;
            ticket.venta_Por_Productos = productos;
            ticket.total = total;
            ticket.impuestos = impuesto;
            ticket.TotalFinal = TotalFinal;
            ticket.Pagos = pagos ?? new List<PagoVenta>();

            return ticket;
        }

        // Los pagos de una venta, parte por parte (una por medio). Las ventas anteriores a los pagos mixtos devuelven una sola
        // parte derivada de la venta (EsHistorica = true).
        public List<PagoVenta> ObtenerPagosDeVenta(int idVenta)
        {
            AccesoDATOS datos = new AccesoDATOS();
            var pagos = new List<PagoVenta>();

            try
            {
                datos.SetearConsulta(@"
    SELECT P.Orden, P.id_metodo, M.metodo_pago, P.MontoBase, P.Porcentaje, P.Recargo, P.Total, P.EsHistorica
    FROM vw_PagosVenta P
    LEFT JOIN metodos_de_pago M ON M.id_metodo = P.id_metodo
    WHERE P.IdVenta = @id
    ORDER BY P.Orden");
                datos.setearParametro("@id", idVenta);
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {
                    decimal total = Convert.ToDecimal(datos.Lector["Total"]);
                    pagos.Add(new PagoVenta
                    {
                        Orden = Convert.ToInt32(datos.Lector["Orden"]),
                        IdMetodo = Convert.ToInt32(datos.Lector["id_metodo"]),
                        Metodo = datos.Lector["metodo_pago"] as string,
                        MontoBase = datos.Lector["MontoBase"] == DBNull.Value ? total : Convert.ToDecimal(datos.Lector["MontoBase"]),
                        Porcentaje = datos.Lector["Porcentaje"] == DBNull.Value ? 0m : Convert.ToDecimal(datos.Lector["Porcentaje"]),
                        Recargo = datos.Lector["Recargo"] == DBNull.Value ? 0m : Convert.ToDecimal(datos.Lector["Recargo"]),
                        Total = total,
                        EsHistorica = Convert.ToBoolean(datos.Lector["EsHistorica"])
                    });
                }

                return pagos;
            }
            finally
            {
                datos.CerrarConexion();
            }
        }

        // ... dentro de tu clase o evento (ej: un clic de botón)

        public DataTable CargarVentasEnDataGridView(string IdArticulo, DateTime FechaInicio, DateTime FechaFinal)
        {
            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                // Solo cuántas unidades salieron físicamente del negocio, con cualquier medio de pago (las fiadas también).
                // Cada unidad está en una sola línea de una sola venta, así que no se cuenta dos veces. La plata cobrada
                // por cada medio está en el historial de ventas y en el cierre de caja.
                // 1. Unimos Venta_Por_Producto con ARTICULOS para filtrar por Código de Barras
                // 2. Unimos con Ventas para las fechas
                datos.SetearConsulta(@"
            SELECT
                ISNULL(SUM(VP.Cantidad), 0) AS UnidadesVendidas
            FROM Venta_Por_Producto VP
            INNER JOIN Ventas V ON VP.IdVenta = V.Id
            INNER JOIN ARTICULOS A ON VP.IdArticulo = A.Id
            WHERE A.Codigo = @codigoBarra
              AND V.Fecha >= @fechainicio
              AND V.Fecha <= @fechafinal ");

                datos.setearParametro("@codigoBarra", IdArticulo);
                datos.setearParametro("@fechainicio", FechaInicio);
                datos.setearParametro("@fechafinal", FechaFinal);

                return datos.EjecutarLecturanuevo();
            }
            catch (Exception ex)
            {
                throw new Exception("Error al buscar por código de barras: " + ex.Message);
            }
            finally
            {
                datos.CerrarConexion();
            }
        }

        public InformeCaja ObtenerResumenInforme(DateTime inicio, DateTime fin)
        {
            InformeCaja informe = new InformeCaja();
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                // =============================================
                // QUERY 1: TOTALES PRINCIPALES (EFECTIVO)
                // =============================================
                datos.SetearConsulta(@"
SELECT 
    -- EFECTIVO ENTRANTE (la parte en efectivo de cada venta, aunque se haya pagado en mixto + Cobros deudores en efectivo)
    ((SELECT ISNULL(SUM(PV.Total), 0) FROM vw_PagosVenta PV
      INNER JOIN metodos_de_pago M ON PV.id_metodo = M.id_metodo
      WHERE M.metodo_pago = 'Efectivo' AND PV.Fecha BETWEEN @inicio AND @fin)
    +
    (SELECT ISNULL(SUM(P.Monto), 0) FROM PAGOS_DEUDORES P
      INNER JOIN metodos_de_pago M ON P.IdMetodoPago = M.id_metodo
      WHERE M.metodo_pago = 'Efectivo' AND P.Fecha BETWEEN @inicio AND @fin)) as TotalEntradaEfectivo,

    -- SALIDA EFECTIVO: Proveedores
    (SELECT ISNULL(SUM(PAG.Monto), 0) 
     FROM PAGOS_PROVEEDORES PAG
     INNER JOIN metodos_de_pago M ON PAG.IdMetodoPago = M.id_metodo
     WHERE M.metodo_pago = 'Efectivo' AND PAG.Fecha BETWEEN @inicio AND @fin) as PagosProveedoresEfectivo,

    -- SALIDA EFECTIVO: Gastos Varios
    (SELECT ISNULL(SUM(PV.Monto), 0) 
     FROM PAGOS_VARIOS PV
     INNER JOIN metodos_de_pago M ON PV.IdMetodoPago = M.id_metodo
     WHERE M.metodo_pago = 'Efectivo' AND PV.Fecha BETWEEN @inicio AND @fin) as GastosVariosEfectivo,

    -- COBROS DE DEUDAS (todos los métodos). No incluye lo entregado al fiar (""PAGA AHORA""): eso no es deuda vieja,
    -- se descuenta del fiado nuevo. La plata igual está en el efectivo y en cada medio (consultas de arriba y de abajo).
    (SELECT ISNULL(SUM(P.Monto), 0) FROM PAGOS_DEUDORES P
     WHERE P.Fecha BETWEEN @inicio AND @fin
       AND NOT EXISTS (SELECT 1 FROM Ventas VF
                       WHERE VF.IdCliente = P.IdCliente AND VF.Fecha = P.Fecha
                         AND VF.id_metodo IN (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'FIADO'))) as CobrosTotales,

    -- VENTAS FIADAS (total de las compras fiadas, con lo que se entregó al fiarlas)
    (SELECT ISNULL(SUM(V.Total), 0) FROM Ventas V
     INNER JOIN metodos_de_pago M ON V.id_metodo = M.id_metodo
     WHERE M.metodo_pago = 'FIADO' AND V.Fecha BETWEEN @inicio AND @fin) as FiadoBruto,

    -- ENTREGADO AL FIAR (""PAGA AHORA""): el cobro con el mismo cliente y la misma hora que su venta fiada
    -- (si la venta está en el período, el cobro también). Ya está sumado al efectivo y a cada medio.
    (SELECT ISNULL(SUM(P.Monto), 0) FROM PAGOS_DEUDORES P
     WHERE P.Fecha BETWEEN @inicio AND @fin
       AND EXISTS (SELECT 1 FROM Ventas VF
                   WHERE VF.IdCliente = P.IdCliente AND VF.Fecha = P.Fecha
                     AND VF.id_metodo IN (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'FIADO'))) as EntregadoAlFiar,

    -- VENTAS PAGADAS CON MAS DE UN MEDIO (sus partes ya están sumadas a cada medio)
    (SELECT COUNT(*) FROM (SELECT PV.IdVenta FROM vw_PagosVenta PV
                           WHERE PV.Fecha BETWEEN @inicio AND @fin
                           GROUP BY PV.IdVenta HAVING COUNT(*) > 1) X) as VentasMixtas,

    -- SALDO HISTÓRICO REAL
    (SELECT ISNULL(SUM(SubSaldos.SaldoIndividual), 0)
     FROM (
        SELECT 
            (SELECT ISNULL(SUM(Total), 0) FROM VENTAS WHERE IdCliente = C.Id AND id_metodo IN (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'FIADO')) -
            (SELECT ISNULL(SUM(Monto), 0) FROM PAGOS_DEUDORES WHERE IdCliente = C.Id) as SaldoIndividual
        FROM Clientes C 
        WHERE C.Estado = 1
     ) as SubSaldos) as SaldoTotalReal
");
                datos.setearParametro("@inicio", inicio);
                datos.setearParametro("@fin", fin);
                datos.EjecutarLectura();

                if (datos.Lector.Read())
                {
                    decimal entradasEfectivo = (decimal)datos.Lector["TotalEntradaEfectivo"];
                    informe.PagosAProveedores = (decimal)datos.Lector["PagosProveedoresEfectivo"];
                    informe.GastosVariosEfectivo = (decimal)datos.Lector["GastosVariosEfectivo"];

                    // Neto efectivo = Entradas - Proveedores - Gastos Varios
                    informe.EfectivoVentas = ConciliacionCaja.EfectivoNeto(entradasEfectivo, informe.PagosAProveedores, informe.GastosVariosEfectivo);
                    informe.CobroDeudores = (decimal)datos.Lector["CobrosTotales"];
                    // Lo que quedó fiado = las compras fiadas - lo que entregaron al fiarlas.
                    informe.EntregadoAlFiar = (decimal)datos.Lector["EntregadoAlFiar"];
                    informe.VentasFiadasNuevas = (decimal)datos.Lector["FiadoBruto"] - informe.EntregadoAlFiar;
                    informe.VentasConPagoMixto = Convert.ToInt32(datos.Lector["VentasMixtas"]);
                    informe.SaldoHistorico = (decimal)datos.Lector["SaldoTotalReal"];
                }
                datos.Lector.Close();
                datos.CerrarConexion();

                // =============================================
                // QUERY 2: DESGLOSE MÉTODOS DIGITALES
                // Incluye: ventas + cobros deudores - proveedores - gastos varios
                // =============================================
                datos.LimpiarParametros();
                datos.SetearConsulta(@"
SELECT 
    M.metodo_pago,
    M.fondo_inicial,

    -- Entradas: la parte de cada venta que se pagó con este medio (sola o junto a otros medios)
    ISNULL((SELECT SUM(PV.Total) FROM vw_PagosVenta PV
            WHERE PV.id_metodo = M.id_metodo
            AND PV.Fecha BETWEEN @inicio AND @fin), 0) as TotalVentas,

    -- Entradas: Cobros deudores digitales
    ISNULL((SELECT SUM(P.Monto) FROM PAGOS_DEUDORES P 
            WHERE P.IdMetodoPago = M.id_metodo 
            AND P.Fecha BETWEEN @inicio AND @fin), 0) as TotalCobros,

    -- Salidas: Pagos proveedores con este método
    ISNULL((SELECT SUM(PAG.Monto) FROM PAGOS_PROVEEDORES PAG 
            WHERE PAG.IdMetodoPago = M.id_metodo 
            AND PAG.Fecha BETWEEN @inicio AND @fin), 0) as TotalProveedores,

    -- Salidas: Gastos varios con este método
    ISNULL((SELECT SUM(PV.Monto) FROM PAGOS_VARIOS PV 
            WHERE PV.IdMetodoPago = M.id_metodo 
            AND PV.Fecha BETWEEN @inicio AND @fin), 0) as TotalGastosVarios

FROM metodos_de_pago M
WHERE M.metodo_pago NOT IN ('Efectivo', 'FIADO')
AND (
    EXISTS(SELECT 1 FROM vw_PagosVenta PV WHERE PV.id_metodo = M.id_metodo AND PV.Fecha BETWEEN @inicio AND @fin)
    OR EXISTS(SELECT 1 FROM PAGOS_DEUDORES P WHERE P.IdMetodoPago = M.id_metodo AND P.Fecha BETWEEN @inicio AND @fin)
    OR EXISTS(SELECT 1 FROM PAGOS_PROVEEDORES PAG WHERE PAG.IdMetodoPago = M.id_metodo AND PAG.Fecha BETWEEN @inicio AND @fin)
    OR EXISTS(SELECT 1 FROM PAGOS_VARIOS PV WHERE PV.IdMetodoPago = M.id_metodo AND PV.Fecha BETWEEN @inicio AND @fin)
    OR M.fondo_inicial <> 0
)
");
                datos.setearParametro("@inicio", inicio);
                datos.setearParametro("@fin", fin);
                datos.EjecutarLectura();

                informe.DesgloseMetodos.Clear();
                while (datos.Lector.Read())
                {
                    decimal ventas = (decimal)datos.Lector["TotalVentas"];
                    decimal cobros = (decimal)datos.Lector["TotalCobros"];
                    decimal proveedores = (decimal)datos.Lector["TotalProveedores"];
                    decimal gastos = (decimal)datos.Lector["TotalGastosVarios"];
                    decimal fondo = (decimal)datos.Lector["fondo_inicial"];

                    informe.DesgloseMetodos.Add(new MetodoResumen
                    {
                        Nombre = datos.Lector["metodo_pago"].ToString(),
                        Total = ConciliacionCaja.NetoMetodo(ventas, cobros, proveedores, gastos),  // Neto
                        PagosProveedores = proveedores,
                        GastosVarios = gastos,
                        FondoInicial = fondo
                    });
                }

                datos.Lector.Close();
                datos.CerrarConexion();

                // Traer fondo inicial del efectivo
                datos.LimpiarParametros();
                datos.SetearConsulta("SELECT fondo_inicial FROM metodos_de_pago WHERE metodo_pago = 'Efectivo'");
                datos.EjecutarLectura();
                if (datos.Lector.Read())
                    informe.FondoInicialEfectivo = (decimal)datos.Lector["fondo_inicial"];
                datos.Lector.Close();
                datos.CerrarConexion();

                // El total general recaudado lo calcula InformeCaja.TotalGeneralRecaudado (propiedad de solo lectura).

                return informe;
            }
            catch (Exception)
            {
                throw;
            }
            finally
            {
                datos.CerrarConexion();
            }
        }
    }
}





