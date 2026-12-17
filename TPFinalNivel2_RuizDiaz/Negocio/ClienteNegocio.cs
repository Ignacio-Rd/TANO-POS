using System;
using System.Collections.Generic;
using System.Linq;
using System.Data.SqlClient;
using System.Text;
using System.Threading.Tasks;
using Dominio;
using Negocios;
using Negocio_;

namespace Negocio_
{
    public class ClienteNegocio
    {

        // Método para listar TODOS los clientes (útil para una grilla de administración)
        public List<Cliente> listar()
        {
            List<Cliente> lista = new List<Cliente>();
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                // Usamos los nombres exactos de tu tabla (Captura 281)
                datos.SetearConsulta("SELECT Id, Nombre, NumeroID, Estado FROM Clientes ORDER BY Nombre ASC");
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {
                    Cliente aux = new Cliente();
                    aux.Id = (int)datos.Lector["Id"];
                    aux.Nombre = (string)datos.Lector["Nombre"];

                    // Manejo de nulos para NumeroID ya que en DB permite NULL
                    if (!(datos.Lector["NumeroID"] is DBNull))
                        aux.NumeroID = (string)datos.Lector["NumeroID"];

                    aux.Estado = (bool)datos.Lector["Estado"];

                    lista.Add(aux);
                }

                return lista;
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

        // Método para listar solo Clientes Activos (útil para el ComboBox de Ventas)
        public List<Cliente> listarActivos()
        {
            // Podemos reutilizar el método listar y filtrar con LINQ para ahorrar código
            return listar().FindAll(x => x.Estado == true);
        }

        public decimal ObtenerDeudaActual(int idCliente)
        {
            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                // La magia está aquí: Suma de Ventas Fiadas (método FIADO, buscado por nombre) MENOS Suma de Pagos
                datos.SetearConsulta(@"
            SELECT
                (SELECT ISNULL(SUM(Total), 0) FROM VENTAS WHERE IdCliente = @id AND id_metodo IN (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'FIADO')) -
                (SELECT ISNULL(SUM(Monto), 0) FROM PAGOS_DEUDORES WHERE IdCliente = @id) 
            AS SaldoReal");

                datos.setearParametro("@id", idCliente);
                object resultado = datos.EjecutarScalar();

                return resultado != null && resultado != DBNull.Value ? Convert.ToDecimal(resultado) : 0;
            }
            catch (Exception) { throw; }
            finally { datos.CerrarConexion(); }
        }

        // Historial de un deudor, del movimiento más nuevo al más viejo: sus compras fiadas y sus pagos, con el saldo que le
        // quedó después de cada uno.
        // En cada compra fiada se ve el pago parcial y lo que realmente quedó fiado:
        //  - "PAGA AHORA" al fiar: se fía toda la compra y lo entregado se guarda como cobro del mismo cliente con la misma
        //    fecha y hora. Ese cobro se muestra en la fila de la compra (Pagó) y no como un pago aparte.
        //  - Fiado parcial anterior (fiar solo algunas unidades): lo pagado quedó como otra venta, sin cliente, a la misma hora.
        // Son los mismos criterios del detalle de venta fiada del historial de ventas y del cierre de caja.
        public List<MovimientoCuenta> ListarHistorialMantenimiento(int idCliente)
        {
            List<MovimientoCuenta> lista = new List<MovimientoCuenta>();
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                datos.SetearConsulta(@"
    SELECT V.Id AS IdVenta, CAST(NULL AS int) AS IdCobro, V.Fecha, V.Total,
           ISNULL(PC.Monto, 0) AS PagoAlFiar, ISNULL(VA.Total, 0) AS PagadoAparte
    FROM Ventas V
    OUTER APPLY (SELECT SUM(P.Monto) AS Monto FROM PAGOS_DEUDORES P
                 WHERE P.IdCliente = V.IdCliente AND P.Fecha = V.Fecha) PC
    OUTER APPLY (SELECT TOP 1 V3.Total FROM Ventas V3
                 WHERE V3.Fecha = V.Fecha AND V3.Id <> V.Id AND V3.IdCliente IS NULL
                   AND V3.id_metodo NOT IN (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'FIADO')
                 ORDER BY V3.Id) VA
    WHERE V.IdCliente = @id
      AND V.id_metodo IN (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'FIADO')

    UNION ALL

    SELECT NULL, P.Id, P.Fecha, P.Monto, 0, 0
    FROM PAGOS_DEUDORES P
    WHERE P.IdCliente = @id
      AND NOT EXISTS (SELECT 1 FROM Ventas VF
                      WHERE VF.IdCliente = P.IdCliente AND VF.Fecha = P.Fecha
                        AND VF.id_metodo IN (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'FIADO'))");

                datos.setearParametro("@id", idCliente);
                datos.EjecutarLectura();

                var orden = new List<Tuple<MovimientoCuenta, int>>();
                while (datos.Lector.Read())
                {
                    var l = datos.Lector;
                    DateTime fecha = (DateTime)l["Fecha"];
                    decimal total = Convert.ToDecimal(l["Total"]);

                    if (l["IdVenta"] != DBNull.Value)
                    {
                        int idVenta = Convert.ToInt32(l["IdVenta"]);
                        orden.Add(Tuple.Create(MovimientoFiado(fecha, idVenta, total, Convert.ToDecimal(l["PagoAlFiar"]),
                                                               Convert.ToDecimal(l["PagadoAparte"])), idVenta));
                    }
                    else
                    {
                        orden.Add(Tuple.Create(new MovimientoCuenta { Fecha = fecha, Tipo = MovimientoCuenta.TipoPago, Pago = total },
                                               Convert.ToInt32(l["IdCobro"])));
                    }
                }

                // Del más viejo al más nuevo para ir sumando el saldo (a igual hora: primero lo fiado, después los pagos).
                lista = orden.OrderBy(x => x.Item1.Fecha).ThenBy(x => x.Item1.EsFiado ? 0 : 1).ThenBy(x => x.Item2)
                             .Select(x => x.Item1).ToList();
                CalcularSaldos(lista);
                lista.Reverse();
                return lista;
            }
            finally
            {
                datos.CerrarConexion();
            }
        }

        // Una compra fiada. 'total' es lo que se fió en la venta; 'pagoAlFiar' lo entregado en el momento ("PAGA AHORA",
        // ya incluido en el total); 'pagadoAparte' lo pagado en la venta aparte de un fiado parcial anterior (no incluido).
        internal static MovimientoCuenta MovimientoFiado(DateTime fecha, int idVenta, decimal total, decimal pagoAlFiar, decimal pagadoAparte)
        {
            decimal pagado = pagoAlFiar + pagadoAparte;
            return new MovimientoCuenta
            {
                Fecha = fecha,
                IdVenta = idVenta,
                Tipo = pagado > 0 ? MovimientoCuenta.TipoFioConPagoParcial : MovimientoCuenta.TipoFio,
                Compra = total + pagadoAparte,
                Pago = pagado > 0 ? pagado : (decimal?)null,
                Fio = total - pagoAlFiar
            };
        }

        // Saldo después de cada movimiento; la lista tiene que venir del más viejo al más nuevo.
        internal static void CalcularSaldos(IList<MovimientoCuenta> movimientos)
        {
            decimal saldo = 0m;
            foreach (MovimientoCuenta m in movimientos)
            {
                saldo += m.CambioDeuda;
                m.Saldo = saldo;
            }
        }

        public void RegistrarPago(int idCliente, decimal monto, int idMetodoPago)
        {
            if (monto <= 0)
                throw new ArgumentException("El monto del cobro debe ser mayor a 0.");

            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                // El cobro solo se inserta si no supera la deuda actual (ventas FIADO menos lo ya cobrado). La condición va en el
                // mismo INSERT, así no puede colarse un cobro de más aunque otra caja cobre al mismo tiempo.
                datos.SetearConsulta(@"
                    INSERT INTO PAGOS_DEUDORES (IdCliente, Fecha, Monto, IdMetodoPago)
                    SELECT @idCliente, @fecha, @monto, @idMetodo
                    WHERE @monto <=
                        (SELECT ISNULL(SUM(Total), 0) FROM VENTAS WHERE IdCliente = @idCliente AND id_metodo IN (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'FIADO'))
                      - (SELECT ISNULL(SUM(Monto), 0) FROM PAGOS_DEUDORES WHERE IdCliente = @idCliente)");

                datos.setearParametro("@idCliente", idCliente);
                datos.setearParametro("@fecha", DateTime.Now);
                datos.setearParametro("@monto", monto);
                datos.setearParametro("@idMetodo", idMetodoPago);

                if (datos.EjecutarAccion() != 1)
                    throw new InvalidOperationException("El monto del cobro es mayor a lo que el cliente debe. No se registró nada.");
            }
            catch (Exception) { throw; }
            finally { datos.CerrarConexion(); }
        }

        public void AgregarNuevo(string nombre)
        {
            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                // Insertamos el nombre, dejamos NumeroID como NULL y Estado como 1 (Activo)
                datos.SetearConsulta("INSERT INTO Clientes (Nombre, NumeroID, Estado) VALUES (@nombre, NULL, 1)");
                datos.setearParametro("@nombre", nombre);

                datos.EjecutarAccion();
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

        public List<VentaDetalle> ListarHistorial(int idCliente)
        {
            List<VentaDetalle> lista = new List<VentaDetalle>();
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                // Traemos la fecha y el monto de las ventas fiadas
                datos.SetearConsulta("SELECT Fecha, Total FROM VENTAS WHERE IdCliente = @id AND id_metodo IN (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'FIADO') ORDER BY Fecha DESC");
                datos.setearParametro("@id", idCliente);
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {
                    VentaDetalle aux = new VentaDetalle();
                    aux.Fecha = (DateTime)datos.Lector["Fecha"];
                    aux.Total = (decimal)datos.Lector["Total"];
                    lista.Add(aux);
                }

                return lista;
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

        public List<DetalleFiado> ObtenerDetalleFiadoPorIdVenta(int idVenta)
        {
            List<DetalleFiado> lista = new List<DetalleFiado>();
            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                datos.SetearConsulta(@"
            SELECT DF.Id, DF.IdVenta, DF.IdProducto, DF.Cantidad, 
                   DF.PrecioCostoUnitario, DF.PrecioVentaUnitario,
                   A.Nombre AS NombreProducto
            FROM DETALLE_COMPRAS_FIADO DF
            LEFT JOIN ARTICULOS A ON DF.IdProducto = A.Codigo
            WHERE DF.IdVenta = @idVenta");

                datos.setearParametro("@idVenta", idVenta);
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {
                    DetalleFiado aux = new DetalleFiado();
                    aux.Id = (int)datos.Lector["Id"];
                    aux.IdVenta = (int)datos.Lector["IdVenta"];
                    aux.IdProducto = datos.Lector["IdProducto"].ToString();
                    aux.Cantidad = (int)datos.Lector["Cantidad"];
                    aux.PrecioCostoUnitario = (decimal)datos.Lector["PrecioCostoUnitario"];
                    aux.PrecioVentaUnitario = (decimal)datos.Lector["PrecioVentaUnitario"];
                    aux.Articulo = new Articulos();
                    aux.NombreProducto = datos.Lector["NombreProducto"].ToString();
                    lista.Add(aux);
                }
                return lista;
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

        // Guarda la compra de mercadería completa: encabezado, detalle, stock (y precios nuevos si el ítem los trae) y el pago al proveedor.
        // Todo o nada: si algo falla se deshace todo y la base queda como estaba (no quedan compras sin pago ni stock a medias).
        // idMetodoPago es obligatorio cuando se paga algo, para que el pago se descuente del método correcto en el cierre de caja.
        public int GuardarCompraFinal(int idProveedor, List<DetalleCompra> lista, decimal DineroAProveedor, decimal TotalCompra, int? idMetodoPago = null)
        {
            if (lista == null || lista.Count == 0)
                throw new ArgumentException("La compra no tiene productos.", nameof(lista));
            if (lista.Any(i => i == null || string.IsNullOrWhiteSpace(i.IdProducto) || i.Cantidad <= 0))
                throw new ArgumentException("Hay productos sin código o con cantidad inválida; no se guardó nada.", nameof(lista));
            if (DineroAProveedor < 0)
                throw new ArgumentException("El pago al proveedor no puede ser negativo.", nameof(DineroAProveedor));
            if (DineroAProveedor > 0 && !idMetodoPago.HasValue)
                throw new ArgumentException("Elegí con qué método se le paga al proveedor.", nameof(idMetodoPago));

            using (var conexion = new SqlConnection(ConexionConfig.Cadena))
            {
                conexion.Open();
                SqlTransaction transaccion = conexion.BeginTransaction();

                try
                {
                    // 1) Encabezado de la compra
                    int idCompra = Convert.ToInt32(EscalarTx(conexion, transaccion,
                        "INSERT INTO COMPRAS (IdProveedor, Fecha, TotalCompra) VALUES (@idProv, GETDATE(), @total); " +
                        "SELECT CAST(SCOPE_IDENTITY() AS int);",
                        new SqlParameter("@idProv", idProveedor),
                        new SqlParameter("@total", Math.Round(TotalCompra, 2, MidpointRounding.AwayFromZero))));

                    foreach (DetalleCompra item in lista)
                    {
                        string codigo = item.IdProducto.Trim();

                        // 2) Detalle
                        EjecutarTx(conexion, transaccion,
                            "INSERT INTO DETALLE_COMPRAS (IdCompra, IdProducto, Cantidad, PrecioCostoUnitario) VALUES (@idC, @idP, @cant, @precio)",
                            new SqlParameter("@idC", idCompra),
                            new SqlParameter("@idP", codigo),
                            new SqlParameter("@cant", item.Cantidad),
                            new SqlParameter("@precio", Math.Round(item.PrecioCosto, 2, MidpointRounding.AwayFromZero)));

                        // 3) Stock (y precios, si el ítem los trae). Es el único lugar donde se suma el stock de la compra.
                        int modificados;
                        if (item.ActualizaPrecios)
                        {
                            modificados = EjecutarTx(conexion, transaccion,
                                "UPDATE ARTICULOS SET Stock = Stock + @cant, PrecioCosto = @costo, Precio = @venta WHERE Codigo = @codigo",
                                new SqlParameter("@cant", item.Cantidad),
                                new SqlParameter("@costo", Math.Round(item.PrecioCosto, 2, MidpointRounding.AwayFromZero)),
                                new SqlParameter("@venta", Math.Round(item.PrecioVenta, 2, MidpointRounding.AwayFromZero)),
                                new SqlParameter("@codigo", codigo));
                        }
                        else
                        {
                            modificados = EjecutarTx(conexion, transaccion,
                                "UPDATE ARTICULOS SET Stock = Stock + @cant WHERE Codigo = @codigo",
                                new SqlParameter("@cant", item.Cantidad),
                                new SqlParameter("@codigo", codigo));
                        }

                        // Antes, un código inexistente se ignoraba en silencio y la compra quedaba guardada sin sumar stock.
                        if (modificados != 1)
                            throw new InvalidOperationException("El artículo con código '" + codigo + "' no existe (o está repetido); no se guardó la compra.");
                    }

                    // 4) Pago al proveedor, con su método (el cierre de caja lo descuenta de ese método).
                    //    Se guarda aunque sea 0: la pantalla de proveedores arma el listado de compras a partir de esta tabla.
                    EjecutarTx(conexion, transaccion,
                        "INSERT INTO PAGOS_PROVEEDORES (IdProveedor, IdCompra, Monto, Fecha, IdMetodoPago) VALUES (@proveedor, @compra, @monto, GETDATE(), @metodo)",
                        new SqlParameter("@proveedor", idProveedor),
                        new SqlParameter("@compra", idCompra),
                        new SqlParameter("@monto", Math.Round(DineroAProveedor, 2, MidpointRounding.AwayFromZero)),
                        new SqlParameter("@metodo", (object)idMetodoPago ?? DBNull.Value));

                    transaccion.Commit();
                    return idCompra;
                }
                catch
                {
                    // Si el rollback también falla (conexión cortada), SQL Server deshace la transacción al cerrarse la conexión.
                    try { transaccion.Rollback(); } catch { }
                    throw;
                }
            }
        }

        private static object EscalarTx(SqlConnection conexion, SqlTransaction transaccion, string sql, params SqlParameter[] parametros)
        {
            using (var cmd = new SqlCommand(sql, conexion, transaccion))
            {
                cmd.Parameters.AddRange(parametros);
                return cmd.ExecuteScalar();
            }
        }

        private static int EjecutarTx(SqlConnection conexion, SqlTransaction transaccion, string sql, params SqlParameter[] parametros)
        {
            using (var cmd = new SqlCommand(sql, conexion, transaccion))
            {
                cmd.Parameters.AddRange(parametros);
                return cmd.ExecuteNonQuery();
            }
        }

    }
}

