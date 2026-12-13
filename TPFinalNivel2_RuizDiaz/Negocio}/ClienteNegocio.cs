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
            catch (Exception ex)
            {
                throw ex;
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
            catch (Exception ex) { throw ex; }
            finally { datos.CerrarConexion(); }
        }

        public List<MovimientoCuenta> ListarHistorialMantenimiento(int idCliente)
        {
            List<MovimientoCuenta> lista = new List<MovimientoCuenta>();
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                datos.SetearConsulta(@"
    SELECT V.Id AS IdVenta, V.Fecha, V.Total AS Monto, 'FIÓ' AS Tipo 
    FROM VENTAS V
    INNER JOIN metodos_de_pago M ON V.id_metodo = M.id_metodo
    WHERE V.IdCliente = @idV AND M.metodo_pago = 'FIADO'
    
    UNION ALL
    
    SELECT NULL AS IdVenta, Fecha, Monto, 'PAGÓ' AS Tipo 
    FROM PAGOS_DEUDORES 
    WHERE IdCliente = @idP
    
    ORDER BY Fecha DESC");

                datos.setearParametro("@idV", idCliente);
                datos.setearParametro("@idP", idCliente);

                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {
                    MovimientoCuenta aux = new MovimientoCuenta();
                    aux.Fecha = (DateTime)datos.Lector["Fecha"];
                    aux.Monto = (decimal)datos.Lector["Monto"];
                    aux.Tipo = (string)datos.Lector["Tipo"];
                    aux.IdVenta = datos.Lector["IdVenta"] != DBNull.Value
                    ? (int)datos.Lector["IdVenta"]
                    : 0; // 0 significa que es un pago, no una venta

                    lista.Add(aux);
                }

                return lista;
            }
            catch (Exception ex)
            {
                throw ex;
            }
            finally
            {
                datos.CerrarConexion();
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
            catch (Exception ex) { throw ex; }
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
            catch (Exception ex)
            {
                throw ex;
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
            catch (Exception ex)
            {
                throw ex;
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
            LEFT JOIN ARTICULOS A ON CAST(DF.IdProducto AS VARCHAR) = CAST(A.Codigo AS VARCHAR)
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
            catch (Exception ex)
            {
                throw ex;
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

        public int ObtenerIdCompra() {

            AccesoDATOS datos = new AccesoDATOS();
            int idCompraGenerada = Convert.ToInt32(datos.EjecutarScalar());
            return idCompraGenerada;
        }

        public void ActualizarTotalCompra(int idCompra, decimal nuevoTotal)
        {
            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                datos.SetearConsulta("UPDATE COMPRAS SET TotalCompra = @total WHERE Id = @id");
                datos.setearParametro("@total", nuevoTotal);
                datos.setearParametro("@id", idCompra);
                datos.EjecutarAccion();
            }
            catch (Exception ex) { throw ex; }
            finally { datos.CerrarConexion(); }
        }
    }
}

