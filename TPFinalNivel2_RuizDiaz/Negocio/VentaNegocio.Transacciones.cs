using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using Dominio;
using Negocio_.Calculos;
using Negocios;

namespace Negocio_
{
    // Métodos de pago que el programa necesita reconocer. El id NO se supone: se busca en la base por nombre
    // (como ya hacen las consultas del cierre de caja), así funciona en cualquier base aunque el id de FIADO sea otro.
    public static class IdsMetodoPago
    {
        public const string NombreFiado = "FIADO";

        private static int _fiado;

        // Id del método FIADO, o 0 si todavía no existe en la base (0 no coincide con ningún método real).
        // Solo se recuerda el valor encontrado: si falta, vuelve a buscarlo la próxima vez.
        public static int Fiado
        {
            get
            {
                if (_fiado != 0)
                    return _fiado;

                using (var conexion = new SqlConnection(ConexionConfig.Cadena))
                using (var cmd = new SqlCommand(
                    "SELECT TOP 1 id_metodo FROM metodos_de_pago WHERE metodo_pago = @nombre ORDER BY id_metodo", conexion))
                {
                    cmd.Parameters.AddWithValue("@nombre", NombreFiado);
                    conexion.Open();
                    object id = cmd.ExecuteScalar();
                    if (id == null || id == DBNull.Value)
                        return 0;

                    _fiado = Convert.ToInt32(id);
                    return _fiado;
                }
            }
        }
    }

    public class ResultadoVenta
    {
        public int IdVenta { get; set; }

        // Listo para imprimir. Se arma con lo mismo que se guardó, sin volver a consultar la base.
        public TICKET Ticket { get; set; }

        // Solo en un fiado donde el cliente paga una parte en el momento: la venta aparte de lo que pagó.
        public int? IdVentaPagoInmediato { get; set; }
        public TICKET TicketPagoInmediato { get; set; }

        // Avisos que NO frenan la venta (por ejemplo: "no había stock suficiente"). También quedan en log_errores.txt.
        public List<string> Advertencias { get; } = new List<string>();
    }

    // Lo que el cliente paga en el momento cuando fía solo una parte de lo que se lleva.
    public class PagoInmediato
    {
        public int IdMetodo { get; set; }
        public string NombreMetodo { get; set; }
        public decimal SubtotalSinRecargo { get; set; }
        public decimal Total { get; set; }
    }

    // Lo que el cliente entrega en el momento al fiar (ej.: se lleva $ 2.400, paga $ 1.000 y fía el resto).
    // Toda la compra queda fiada y esto se registra como un cobro de su deuda (PAGOS_DEUDORES), en la misma transacción:
    // la deuda sube solo por la diferencia y la plata entra a la caja como cobro de deudores, con este método.
    public class PagoACuenta
    {
        public int IdMetodo { get; set; }
        public string NombreMetodo { get; set; }
        public decimal Monto { get; set; }
    }

    // Un producto del carrito para el que no alcanza el stock registrado (se usa para avisar ANTES de cobrar).
    public class StockFaltante
    {
        public int IdArticulo { get; set; }
        public string Codigo { get; set; }
        public string Nombre { get; set; }
        public int Pedido { get; set; }
        public int Disponible { get; set; }
    }

    public class ResultadoEliminacion
    {
        public int IdAuditoria { get; set; }
        public int IdVenta { get; set; }
        public int UnidadesRepuestas { get; set; }

        // Lo que el cliente entregó al fiar esta venta ("PAGA AHORA") y se anuló junto con ella: hay que devolvérselo.
        public decimal EntregadoAlFiarAnulado { get; set; }
        public string MediosEntregadoAlFiar { get; set; }
    }

    // Operaciones de venta que tocan VARIAS tablas: se ejecutan dentro de UNA transacción de SQL Server.
    // Si algo falla, se deshace todo y la base queda exactamente como estaba (no quedan ventas a medias).
    public partial class VentaNegocio
    {
        private const int LargoMinimoMotivo = 3;

        // En VENTAS_ELIMINADAS_PAGOS, las filas desde este Orden no son partes de la venta: son lo que el cliente entregó al
        // fiarla ("PAGA AHORA"), que se anuló con ella. Así no hace falta otra tabla (la app no puede crear tablas).
        public const int OrdenEntregadoAlFiar = 100;
        public const string PrefijoEntregadoAlFiar = "Entregado al fiar: ";
        private const int LargoMinimoResponsable = 2;

        // Un nombre real de quien elimina: al menos 2 caracteres y alguna letra (no valen "..", "12" ni solo espacios).
        // La usa tanto la pantalla como este negocio, para que no se pueda esquivar.
        public static bool NombreResponsableEsValido(string nombre)
        {
            string limpio = (nombre ?? string.Empty).Trim();
            return limpio.Length >= LargoMinimoResponsable && limpio.Any(char.IsLetter);
        }

        // Las bases creadas antes de pedir el nombre de quien elimina no tienen la columna: se agrega sola (es solo metadato,
        // no toca los datos; las eliminaciones viejas quedan con el nombre vacío). El script de BaseDeDatos también la crea.
        private static void AsegurarColumnaResponsable(SqlConnection conexion)
        {
            try
            {
                using (var cmd = new SqlCommand(
                    "IF OBJECT_ID(N'dbo.VENTAS_ELIMINADAS', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.VENTAS_ELIMINADAS', N'Responsable') IS NULL " +
                    "EXEC(N'ALTER TABLE dbo.VENTAS_ELIMINADAS ADD Responsable NVARCHAR(100) NULL')", conexion))
                {
                    cmd.ExecuteNonQuery();
                }
            }
            catch (SqlException)
            {
                // Sin permiso para alterar la tabla: el INSERT siguiente falla con un mensaje claro y no se borra nada.
            }
        }

        // Productos del carrito (una entrada por unidad) cuyo stock registrado no alcanza para lo que se quiere vender.
        // No bloquea nada: sirve para avisarle al cajero antes de cobrar. La lista vacía significa que alcanza para todo.
        public List<StockFaltante> ControlarStock(IEnumerable<Articulos> carrito)
        {
            var faltantes = new List<StockFaltante>();
            if (carrito == null)
                return faltantes;

            var grupos = carrito.Where(a => a != null && a.Id > 0)
                                .GroupBy(a => a.Id)
                                .Select(g => new { IdArticulo = g.Key, Cantidad = g.Count() })
                                .ToList();
            if (grupos.Count == 0)
                return faltantes;

            using (var conexion = new SqlConnection(ConexionConfig.Cadena))
            {
                conexion.Open();
                foreach (var grupo in grupos)
                {
                    using (var cmd = new SqlCommand("SELECT Codigo, Nombre, Stock FROM ARTICULOS WHERE Id = @id", conexion))
                    {
                        cmd.Parameters.AddWithValue("@id", grupo.IdArticulo);
                        using (var lector = cmd.ExecuteReader())
                        {
                            if (!lector.Read())
                                continue;

                            int disponible = lector["Stock"] == DBNull.Value ? 0 : Convert.ToInt32(lector["Stock"]);
                            if (grupo.Cantidad > disponible)
                            {
                                faltantes.Add(new StockFaltante
                                {
                                    IdArticulo = grupo.IdArticulo,
                                    Codigo = lector["Codigo"] as string ?? string.Empty,
                                    Nombre = lector["Nombre"] as string ?? string.Empty,
                                    Pedido = grupo.Cantidad,
                                    Disponible = disponible
                                });
                            }
                        }
                    }
                }
            }
            return faltantes;
        }

        // Guarda la venta completa: encabezado, líneas, descuento de stock, método de pago y (si es fiado) el detalle del deudor.
        // Todo o nada. Reemplaza a la secuencia Agregar_venta + Descontar_Stock + Agregar_Venta_Producto (+ GuardarDetalleFiado),
        // que eran pasos separados y podían dejar una venta guardada sin sus líneas o sin descontar el stock.
        //
        // - 'carrito' tiene una entrada por unidad escaneada (igual que en la registradora).
        // - El precio de cada artículo se lee de la base DENTRO de la transacción.
        // - Si falta stock, la venta se registra igual (la mercadería ya está en la mano del cliente): el stock no se deja
        //   en negativo, se marca la línea para no devolverlo si después se borra la venta y se avisa en Advertencias.
        // - 'cantidadesAFiar' (solo en un fiado): cuántas unidades de cada artículo (Id -> cantidad) quedan en la cuenta del
        //   deudor. Sirve cuando el cliente se lleva varias cosas pero paga una parte (se lleva una gaseosa y papas, paga la
        //   gaseosa y fía las papas). Si es null se fía todo lo que se lleva.
        // - 'pagoInmediato': lo que NO se fía se guarda como una venta aparte, con el método con que el cliente paga ahora
        //   (así esa plata entra a la caja y a los informes). Es obligatorio si quedan unidades sin fiar y no se admite si no las hay.
        //   Las dos ventas se guardan en la misma transacción: o quedan las dos o ninguna.
        // - 'pagoACuenta' (solo en un fiado, y no junto con un fiado parcial): lo que el cliente entrega en el momento.
        //   Se fía toda la compra y se registra el pago a cuenta en la misma transacción; tiene que ser menor que el total.
        public ResultadoVenta RegistrarVentaCompleta(List<Articulos> carrito, int idMetodo, string nombreMetodo,
                                                     decimal subtotalSinRecargo, decimal totalConRecargo, int? idCliente = null,
                                                     IDictionary<int, int> cantidadesAFiar = null, PagoInmediato pagoInmediato = null,
                                                     PagoACuenta pagoACuenta = null)
        {
            if (carrito == null)
                throw new ArgumentNullException(nameof(carrito));

            List<Articulos> unidades = carrito.Where(a => a != null).ToList();
            if (unidades.Count == 0)
                throw new ArgumentException("La venta no tiene productos.", nameof(carrito));
            if (unidades.Any(a => a.Id <= 0))
                throw new ArgumentException("Hay productos sin identificar en la venta; no se guardó nada.", nameof(carrito));

            bool esFiado = idMetodo == IdsMetodoPago.Fiado;
            if (esFiado && !idCliente.HasValue)
                throw new ArgumentException("Una venta fiada necesita un cliente.", nameof(idCliente));
            if (!esFiado && idCliente.HasValue)
                throw new ArgumentException("Solo las ventas fiadas llevan cliente.", nameof(idCliente));

            var grupos = unidades.GroupBy(a => a.Id).Select(g => new { IdArticulo = g.Key, Cantidad = g.Count() }).ToList();

            // Se reparten las unidades: las que quedan fiadas y las que el cliente paga en el momento.
            List<Articulos> unidadesFiadas = unidades;
            var unidadesPagadas = new List<Articulos>();

            if (cantidadesAFiar != null)
            {
                if (!esFiado)
                    throw new ArgumentException("Solo las ventas fiadas indican qué unidades se fían.", nameof(cantidadesAFiar));

                foreach (var par in cantidadesAFiar)
                {
                    var grupo = grupos.FirstOrDefault(g => g.IdArticulo == par.Key);
                    if (grupo == null)
                        throw new ArgumentException("Se quiere fiar un producto que no está en la venta (id " + par.Key + "); no se guardó nada.", nameof(cantidadesAFiar));
                    if (par.Value < 0 || par.Value > grupo.Cantidad)
                        throw new ArgumentException("No se pueden fiar " + par.Value + " unidades de un producto del que se lleva " + grupo.Cantidad + "; no se guardó nada.", nameof(cantidadesAFiar));
                }

                if (cantidadesAFiar.Values.Sum() == 0)
                    throw new ArgumentException("No hay ningún producto para fiar; no se guardó nada.", nameof(cantidadesAFiar));

                unidadesFiadas = new List<Articulos>();
                var yaFiadas = new Dictionary<int, int>();
                foreach (Articulos unidad in unidades)
                {
                    int tope, usadas;
                    cantidadesAFiar.TryGetValue(unidad.Id, out tope);
                    yaFiadas.TryGetValue(unidad.Id, out usadas);

                    if (usadas < tope)
                    {
                        unidadesFiadas.Add(unidad);
                        yaFiadas[unidad.Id] = usadas + 1;
                    }
                    else
                    {
                        unidadesPagadas.Add(unidad);
                    }
                }
            }

            if (unidadesPagadas.Count > 0 && pagoInmediato == null)
                throw new ArgumentException("Hay productos que no se fían: hay que indicar con qué método se pagan; no se guardó nada.", nameof(pagoInmediato));
            if (unidadesPagadas.Count == 0 && pagoInmediato != null)
                throw new ArgumentException("No hay productos que se paguen en el momento; no se guardó nada.", nameof(pagoInmediato));
            if (pagoInmediato != null)
            {
                if (pagoInmediato.IdMetodo == IdsMetodoPago.Fiado)
                    throw new ArgumentException("Lo que se paga en el momento no puede ser con el método FIADO.", nameof(pagoInmediato));
                if (pagoInmediato.Total < 0)
                    throw new ArgumentException("El importe que se paga en el momento no puede ser negativo.", nameof(pagoInmediato));
            }
            if (pagoACuenta != null)
            {
                if (!esFiado)
                    throw new ArgumentException("Solo al fiar se registra un pago a cuenta; no se guardó nada.", nameof(pagoACuenta));
                if (cantidadesAFiar != null || pagoInmediato != null)
                    throw new ArgumentException("El pago a cuenta no se combina con fiar solo algunas unidades; no se guardó nada.", nameof(pagoACuenta));
                if (pagoACuenta.IdMetodo == IdsMetodoPago.Fiado)
                    throw new ArgumentException("Lo que se paga en el momento no puede ser con el método FIADO.", nameof(pagoACuenta));
                if (pagoACuenta.Monto <= 0)
                    throw new ArgumentException("Lo que paga en el momento tiene que ser mayor a 0.", nameof(pagoACuenta));
                if (pagoACuenta.Monto != Math.Round(pagoACuenta.Monto, 2))
                    throw new ArgumentException("Lo que paga en el momento admite hasta 2 decimales.", nameof(pagoACuenta));
                if (pagoACuenta.Monto >= totalConRecargo)
                    throw new ArgumentException("Si paga toda la compra no hay nada para fiar: cobrala como una venta común; no se guardó nada.", nameof(pagoACuenta));
            }

            var resultado = new ResultadoVenta();
            DateTime fecha = DateTime.Now;

            using (var conexion = new SqlConnection(ConexionConfig.Cadena))
            {
                conexion.Open();
                SqlTransaction transaccion = conexion.BeginTransaction();

                try
                {
                    VentaGuardada principal = GuardarVentaEnTransaccion(conexion, transaccion, unidadesFiadas,
                        (conn, tx, subtotalLineas) => PlanDeUnSoloMedio(conn, tx, idMetodo, subtotalSinRecargo, totalConRecargo),
                        idCliente, esFiado, fecha, resultado);

                    VentaGuardada pagada = null;
                    if (pagoInmediato != null)
                        pagada = GuardarVentaEnTransaccion(conexion, transaccion, unidadesPagadas,
                            (conn, tx, subtotalLineas) => PlanDeUnSoloMedio(conn, tx, pagoInmediato.IdMetodo, pagoInmediato.SubtotalSinRecargo, pagoInmediato.Total),
                            null, false, fecha, resultado);

                    if (pagoACuenta != null)
                        GuardarPagoACuentaEnTransaccion(conexion, transaccion, idCliente.Value, pagoACuenta, fecha);

                    transaccion.Commit();

                    var armadorDeTickets = new Venta_Por_Producto_Negocio();
                    resultado.IdVenta = principal.IdVenta;
                    resultado.Ticket = armadorDeTickets.FinalizarVentaYPrepararImpresion(
                        principal.IdVenta, fecha, principal.Lineas, subtotalSinRecargo, nombreMetodo, totalConRecargo, principal.Pagos);

                    if (pagada != null)
                    {
                        resultado.IdVentaPagoInmediato = pagada.IdVenta;
                        resultado.TicketPagoInmediato = armadorDeTickets.FinalizarVentaYPrepararImpresion(
                            pagada.IdVenta, fecha, pagada.Lineas, pagoInmediato.SubtotalSinRecargo, pagoInmediato.NombreMetodo, pagoInmediato.Total, pagada.Pagos);
                    }
                }
                catch (SqlException ex) when (EsFaltaDeTablaDePagos(ex))
                {
                    Deshacer(transaccion);
                    throw new InvalidOperationException(MensajeBaseSinPagos, ex);
                }
                catch
                {
                    Deshacer(transaccion);
                    throw;
                }
            }

            // Fuera de la transacción: el aviso nunca puede deshacer ni frenar una venta ya guardada.
            foreach (string advertencia in resultado.Advertencias)
                RegistroErrores.Registrar(advertencia, "Descuento de stock");

            return resultado;
        }

        // El pago a cuenta que acompaña a un fiado: un cobro más de la deuda del cliente (igual que los de la pantalla de
        // deudores). Si el método no existe no se inserta nada y la excepción deshace también la venta fiada.
        private static void GuardarPagoACuentaEnTransaccion(SqlConnection conexion, SqlTransaction transaccion, int idCliente,
                                                            PagoACuenta pago, DateTime fecha)
        {
            using (var cmd = new SqlCommand(@"
                INSERT INTO PAGOS_DEUDORES (IdCliente, Fecha, Monto, IdMetodoPago)
                SELECT @idCliente, @fecha, @monto, @idMetodo
                WHERE EXISTS (SELECT 1 FROM metodos_de_pago WHERE id_metodo = @idMetodo)", conexion, transaccion))
            {
                cmd.Parameters.AddWithValue("@idCliente", idCliente);
                cmd.Parameters.AddWithValue("@fecha", fecha);
                cmd.Parameters.Add("@monto", System.Data.SqlDbType.Decimal).Value = pago.Monto;
                cmd.Parameters["@monto"].Precision = 18;
                cmd.Parameters["@monto"].Scale = 2;
                cmd.Parameters.AddWithValue("@idMetodo", pago.IdMetodo);

                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("El método con que paga no existe (id " + pago.IdMetodo + "); no se guardó nada.");
            }
        }

        // Cobra una venta repartida entre uno o varios medios de pago (pago mixto). Cada parte se expresa como porción del
        // subtotal de productos (sin recargos); las porciones tienen que sumar exactamente ese subtotal. El recargo o descuento
        // de cada medio se aplica solo sobre su porción. La venta, sus líneas, el stock y los pagos se guardan en UNA
        // sola transacción: o queda todo o no queda nada.
        //
        // Ventas.Total = suma de lo cobrado por cada medio; Ventas.id_metodo queda con el medio de mayor importe.
        // No admite FIADO como parte del pago (fiar sigue siendo su propio flujo, RegistrarVentaCompleta).
        public ResultadoVenta RegistrarVentaMixta(List<Articulos> carrito, IList<PagoSolicitado> pagos)
        {
            if (carrito == null)
                throw new ArgumentNullException(nameof(carrito));
            if (pagos == null)
                throw new ArgumentNullException(nameof(pagos));

            List<Articulos> unidades = carrito.Where(a => a != null).ToList();
            if (unidades.Count == 0)
                throw new ArgumentException("La venta no tiene productos.", nameof(carrito));
            if (unidades.Any(a => a.Id <= 0))
                throw new ArgumentException("Hay productos sin identificar en la venta; no se guardó nada.", nameof(carrito));
            if (pagos.Count == 0)
                throw new ArgumentException("Hay que indicar con qué medio de pago se cobra; no se guardó nada.", nameof(pagos));

            int idFiado = IdsMetodoPago.Fiado;
            if (pagos.Any(p => p == null || p.IdMetodo == idFiado))
                throw new ArgumentException("Un pago mixto no puede incluir FIADO: para fiar usá el flujo de fiado; no se guardó nada.", nameof(pagos));

            var resultado = new ResultadoVenta();
            DateTime fecha = DateTime.Now;

            using (var conexion = new SqlConnection(ConexionConfig.Cadena))
            {
                conexion.Open();
                SqlTransaction transaccion = conexion.BeginTransaction();

                try
                {
                    VentaGuardada guardada = GuardarVentaEnTransaccion(conexion, transaccion, unidades,
                        (conn, tx, subtotalLineas) => PlanDeVariosMedios(conn, tx, subtotalLineas, pagos),
                        null, false, fecha, resultado);

                    transaccion.Commit();

                    resultado.IdVenta = guardada.IdVenta;
                    resultado.Ticket = new Venta_Por_Producto_Negocio().FinalizarVentaYPrepararImpresion(
                        guardada.IdVenta, fecha, guardada.Lineas, guardada.Plan.Subtotal,
                        PagoVenta.NombresDeMedios(guardada.Plan.Pagos), guardada.Plan.Total, guardada.Pagos);
                }
                catch (SqlException ex) when (EsFaltaDeTablaDePagos(ex))
                {
                    Deshacer(transaccion);
                    throw new InvalidOperationException(MensajeBaseSinPagos, ex);
                }
                catch
                {
                    Deshacer(transaccion);
                    throw;
                }
            }

            foreach (string advertencia in resultado.Advertencias)
                RegistroErrores.Registrar(advertencia, "Descuento de stock");

            return resultado;
        }

        private const string MensajeBaseSinPagos =
            "La base de datos todavía no tiene la tabla de pagos de ventas (PagosVenta). " +
            "Ejecutá el instalador (INSTALAR.bat) o el script BaseDeDatos\\CATALOGO_DB_RECUPERADA.sql y probá de nuevo. No se guardó nada.";

        // 207/208: columna u objeto inexistente en lo que toca los pagos (la base es de una versión anterior).
        private static bool EsFaltaDeTablaDePagos(SqlException ex)
        {
            return (ex.Number == 207 || ex.Number == 208) &&
                   ex.Message.IndexOf("PagosVenta", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Cómo se paga una venta: las partes ya calculadas, el total y el medio principal.
        private class PlanDePago
        {
            public List<PagoVenta> Pagos;
            public decimal Subtotal;
            public decimal Total;
            public int IdMetodoPrincipal;
        }

        private static void LeerMetodo(SqlConnection conexion, SqlTransaction transaccion, int idMetodo, out string nombre, out decimal porcentaje)
        {
            using (var cmd = Comando(conexion, transaccion,
                "SELECT metodo_pago, porcentaje FROM metodos_de_pago WHERE id_metodo = @idMetodo",
                new SqlParameter("@idMetodo", idMetodo)))
            using (var lector = cmd.ExecuteReader())
            {
                if (!lector.Read())
                    throw new InvalidOperationException("El método de pago " + idMetodo + " no existe; no se guardó la venta.");

                nombre = Convert.ToString(lector["metodo_pago"]);
                porcentaje = lector["porcentaje"] == DBNull.Value ? 0m : Convert.ToDecimal(lector["porcentaje"]);
            }
        }

        // Las ventas de siempre: un medio, con el subtotal y el total que ya calculó quien llama.
        private static PlanDePago PlanDeUnSoloMedio(SqlConnection conexion, SqlTransaction transaccion, int idMetodo,
                                                    decimal subtotalSinRecargo, decimal totalConRecargo)
        {
            string nombre;
            decimal porcentaje;
            LeerMetodo(conexion, transaccion, idMetodo, out nombre, out porcentaje);

            PagoVenta parte = CalculadoraPagos.ParteUnica(idMetodo, nombre, porcentaje, subtotalSinRecargo, totalConRecargo);
            return new PlanDePago
            {
                Pagos = new List<PagoVenta> { parte },
                Subtotal = parte.MontoBase,
                Total = parte.Total,
                IdMetodoPrincipal = idMetodo
            };
        }

        // Pago mixto: el recargo de cada medio sale de la base (dentro de la transacción) y se aplica solo sobre su porción.
        private static PlanDePago PlanDeVariosMedios(SqlConnection conexion, SqlTransaction transaccion, decimal subtotalDeLasLineas,
                                                     IList<PagoSolicitado> pagos)
        {
            var solicitados = new List<PagoSolicitado>();
            foreach (PagoSolicitado pedido in pagos)
            {
                string nombre;
                decimal porcentaje;
                LeerMetodo(conexion, transaccion, pedido.IdMetodo, out nombre, out porcentaje);

                if (string.Equals(nombre, IdsMetodoPago.NombreFiado, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Un pago mixto no puede incluir FIADO; no se guardó nada.", nameof(pagos));

                solicitados.Add(new PagoSolicitado { IdMetodo = pedido.IdMetodo, Metodo = nombre, Porcentaje = porcentaje, MontoBase = pedido.MontoBase });
            }

            ResultadoPagos calculo;
            try
            {
                calculo = CalculadoraPagos.Calcular(subtotalDeLasLineas, solicitados);
            }
            catch (ArgumentException ex)
            {
                throw new InvalidOperationException(
                    "Los importes de los medios de pago no coinciden con el subtotal de la venta (¿cambió algún precio mientras se cobraba?): " +
                    ex.Message + " No se guardó nada.", ex);
            }

            return new PlanDePago
            {
                Pagos = calculo.Pagos,
                Subtotal = calculo.Subtotal,
                Total = calculo.Total,
                IdMetodoPrincipal = calculo.IdMetodoPrincipal
            };
        }

        private class VentaGuardada
        {
            public int IdVenta;
            public PlanDePago Plan;
            public List<PagoVenta> Pagos;
            public List<Venta_Por_Producto> Lineas = new List<Venta_Por_Producto>();
        }

        private class ArticuloLeido
        {
            public int IdArticulo;
            public int Cantidad;
            public string Codigo;
            public string Nombre;
            public decimal Precio;
            public decimal Costo;
            public decimal PrecioGuardado;
            public decimal ImporteBase;
        }

        // Guarda UNA venta (encabezado, líneas, stock, pagos y, si es fiado, el detalle del deudor) dentro de la transacción recibida.
        // No hace commit: lo hace quien la llama, para que varias ventas queden todas o ninguna.
        // 'armarPlan' decide cómo se paga a partir del subtotal que SALE DE LOS PRECIOS DE LA BASE (así el pago nunca queda
        // desfasado de las líneas guardadas).
        private VentaGuardada GuardarVentaEnTransaccion(SqlConnection conexion, SqlTransaction transaccion, List<Articulos> unidades,
                                                        Func<SqlConnection, SqlTransaction, decimal, PlanDePago> armarPlan,
                                                        int? idCliente, bool guardarDetalleFiado,
                                                        DateTime fecha, ResultadoVenta resultado)
        {
            var grupos = unidades.GroupBy(a => a.Id).Select(g => new { IdArticulo = g.Key, Cantidad = g.Count() }).ToList();

            // 1) Datos actuales de cada artículo (precio de la base, no el de la pantalla)
            var articulos = new List<ArticuloLeido>();
            foreach (var grupo in grupos)
            {
                using (var cmd = Comando(conexion, transaccion,
                    "SELECT Codigo, Nombre, Precio, PrecioCosto FROM ARTICULOS WHERE Id = @id",
                    new SqlParameter("@id", grupo.IdArticulo)))
                using (var lector = cmd.ExecuteReader())
                {
                    if (!lector.Read())
                        throw new InvalidOperationException("El artículo " + grupo.IdArticulo + " ya no existe; no se guardó la venta.");

                    decimal precio = Convert.ToDecimal(lector["Precio"]);
                    articulos.Add(new ArticuloLeido
                    {
                        IdArticulo = grupo.IdArticulo,
                        Cantidad = grupo.Cantidad,
                        Codigo = lector["Codigo"] as string ?? string.Empty,
                        Nombre = lector["Nombre"] as string ?? string.Empty,
                        Precio = precio,
                        Costo = Convert.ToDecimal(lector["PrecioCosto"]),
                        // Lo que SQL Server va a guardar (redondea a 2 decimales): el ticket se arma con esos mismos valores.
                        PrecioGuardado = Math.Round(precio, 2, MidpointRounding.AwayFromZero),
                        ImporteBase = Math.Round(precio * grupo.Cantidad, 2, MidpointRounding.AwayFromZero)
                    });
                }
            }

            // 2) Cómo se paga (de acá salen el total, el medio principal y el recargo que se muestra en el ticket)
            PlanDePago plan = armarPlan(conexion, transaccion, articulos.Sum(a => a.ImporteBase));

            // 3) Encabezado de la venta (acá queda registrado el pago: total y medio principal)
            object idNuevo = Escalar(conexion, transaccion,
                "INSERT INTO Ventas (Fecha, Total, id_metodo, IdCliente) VALUES (@fecha, @total, @idMetodo, @idCliente); " +
                "SELECT CAST(SCOPE_IDENTITY() AS int);",
                new SqlParameter("@fecha", fecha),
                new SqlParameter("@total", plan.Total),
                new SqlParameter("@idMetodo", plan.IdMetodoPrincipal),
                new SqlParameter("@idCliente", (object)idCliente ?? DBNull.Value));
            int idVenta = Convert.ToInt32(idNuevo);

            var guardada = new VentaGuardada { IdVenta = idVenta, Plan = plan };

            // 3b) Una fila por medio de pago
            guardada.Pagos = new List<PagoVenta>();
            foreach (PagoVenta parte in plan.Pagos)
            {
                Ejecutar(conexion, transaccion,
                    "INSERT INTO PagosVenta (IdVenta, Orden, id_metodo, MontoBase, Porcentaje, Recargo, Total) " +
                    "VALUES (@idVenta, @orden, @idMetodo, @montoBase, @porcentaje, @recargo, @total)",
                    new SqlParameter("@idVenta", idVenta),
                    new SqlParameter("@orden", (byte)parte.Orden),
                    new SqlParameter("@idMetodo", parte.IdMetodo),
                    new SqlParameter("@montoBase", parte.MontoBase),
                    new SqlParameter("@porcentaje", parte.Porcentaje),
                    new SqlParameter("@recargo", parte.Recargo),
                    new SqlParameter("@total", parte.Total));

                guardada.Pagos.Add(parte);
            }

            // El recargo por línea del ticket solo tiene sentido con un único medio; con varios, el recargo va en cada pago.
            decimal porcentajeDeLinea = plan.Pagos.Count == 1 ? plan.Pagos[0].Porcentaje : 0m;

            foreach (ArticuloLeido art in articulos)
            {
                var grupo = new { art.IdArticulo, art.Cantidad };
                string codigo = art.Codigo, nombre = art.Nombre;
                decimal precio = art.Precio, costo = art.Costo;
                decimal precioGuardado = art.PrecioGuardado, importeBase = art.ImporteBase;
                decimal porcentaje = porcentajeDeLinea;

                // 4) Línea de la venta
                int idLinea = Convert.ToInt32(Escalar(conexion, transaccion,
                    "INSERT INTO Venta_Por_Producto (IdVenta, IdArticulo, Fecha, Producto, Cantidad, PrecioUnitario, ImporteLinea) " +
                    "VALUES (@idVenta, @idArticulo, @fecha, @producto, @cantidad, @precio, @importe); " +
                    "SELECT CAST(SCOPE_IDENTITY() AS int);",
                    new SqlParameter("@idVenta", idVenta),
                    new SqlParameter("@idArticulo", grupo.IdArticulo),
                    new SqlParameter("@fecha", fecha),
                    new SqlParameter("@producto", nombre),
                    new SqlParameter("@cantidad", grupo.Cantidad),
                    new SqlParameter("@precio", precio),
                    new SqlParameter("@importe", importeBase)));

                // 5) Stock: la condición Stock >= cantidad evita dejarlo en negativo y es segura aunque
                //    otra caja venda lo mismo al mismo tiempo.
                int descontadas = Ejecutar(conexion, transaccion,
                    "UPDATE ARTICULOS SET Stock = Stock - @cantidad WHERE Id = @id AND Stock >= @cantidad",
                    new SqlParameter("@cantidad", grupo.Cantidad),
                    new SqlParameter("@id", grupo.IdArticulo));

                if (descontadas == 0)
                {
                    resultado.Advertencias.Add("Stock insuficiente: se vendieron " + grupo.Cantidad + " unidad(es) de '" + nombre +
                        "' (código '" + codigo + "', venta " + idVenta + ") y no se descontó nada del stock.");

                    // Se anota en la línea para no "devolver" después un stock que nunca se descontó.
                    // (Condicional: sigue funcionando en una base que todavía no tiene la columna.)
                    Ejecutar(conexion, transaccion,
                        "IF COL_LENGTH('dbo.Venta_Por_Producto', 'StockDescontado') IS NOT NULL " +
                        "BEGIN " +
                        "DECLARE @orden nvarchar(200) = N'UPDATE dbo.Venta_Por_Producto SET StockDescontado = 0 WHERE Id = ' + CAST(@idLinea AS nvarchar(20)); " +
                        "EXEC (@orden); " +
                        "END",
                        new SqlParameter("@idLinea", idLinea));
                }

                // 6) Fiado: detalle de lo que quedó a nombre del deudor
                if (guardarDetalleFiado)
                {
                    Ejecutar(conexion, transaccion,
                        "INSERT INTO DETALLE_COMPRAS_FIADO (IdVenta, IdProducto, Cantidad, PrecioCostoUnitario, PrecioVentaUnitario) " +
                        "VALUES (@idVenta, @codigo, @cantidad, @costo, @precio)",
                        new SqlParameter("@idVenta", idVenta),
                        new SqlParameter("@codigo", codigo),
                        new SqlParameter("@cantidad", grupo.Cantidad),
                        new SqlParameter("@costo", costo),
                        new SqlParameter("@precio", precio));
                }

                guardada.Lineas.Add(new Venta_Por_Producto
                {
                    Id = idLinea,
                    IdVenta = idVenta,
                    Fecha = fecha,
                    Producto = nombre,
                    Cantidad = grupo.Cantidad,
                    PrecioUnitario = precioGuardado,
                    Recargo = CalculadoraVenta.RecargoDeLinea(importeBase, porcentaje),
                    ImporteLinea = CalculadoraVenta.ImporteDeLineaConRecargo(importeBase, porcentaje)
                });
            }

            return guardada;
        }

        // Borra una venta dejando constancia: QUIÉN, CUÁNDO y POR QUÉ, con una copia de la venta y de sus líneas.
        // Devuelve el stock de las líneas que lo habían descontado. Todo en una sola transacción.
        // "responsable" es el nombre de la persona que elimina (lo escribe ella en la pantalla): obligatorio.
        // "usuario" y "equipo" son el usuario de Windows y la PC, que se toman solos.
        public ResultadoEliminacion EliminarVentaConAuditoria(int idVenta, string motivo, string responsable, string usuario = null, string equipo = null)
        {
            string motivoLimpio = (motivo ?? string.Empty).Trim();
            if (motivoLimpio.Length < LargoMinimoMotivo)
                throw new ArgumentException("Hay que indicar el motivo por el que se elimina la venta.", nameof(motivo));
            if (motivoLimpio.Length > 300)
                motivoLimpio = motivoLimpio.Substring(0, 300);

            string responsableLimpio = (responsable ?? string.Empty).Trim();
            if (!NombreResponsableEsValido(responsableLimpio))
                throw new ArgumentException("Hay que indicar el nombre de quien elimina la venta.", nameof(responsable));
            if (responsableLimpio.Length > 100)
                responsableLimpio = responsableLimpio.Substring(0, 100);

            if (string.IsNullOrWhiteSpace(usuario))
                usuario = Environment.UserDomainName + "\\" + Environment.UserName;
            if (string.IsNullOrWhiteSpace(equipo))
                equipo = Environment.MachineName;

            var resultado = new ResultadoEliminacion { IdVenta = idVenta };

            using (var conexion = new SqlConnection(ConexionConfig.Cadena))
            {
                conexion.Open();
                AsegurarColumnaResponsable(conexion);
                SqlTransaction transaccion = conexion.BeginTransaction();

                try
                {
                    // 1) La venta (bloqueada hasta el final: si dos personas la borran a la vez, la segunda no la encuentra)
                    DateTime fechaVenta;
                    decimal total;
                    object idMetodo, metodoPago, idCliente;
                    using (var cmd = Comando(conexion, transaccion,
                        "SELECT V.Fecha, V.Total, V.id_metodo, M.metodo_pago, V.IdCliente " +
                        "FROM Ventas V WITH (UPDLOCK, HOLDLOCK) LEFT JOIN metodos_de_pago M ON M.id_metodo = V.id_metodo " +
                        "WHERE V.Id = @id",
                        new SqlParameter("@id", idVenta)))
                    using (var lector = cmd.ExecuteReader())
                    {
                        if (!lector.Read())
                            throw new InvalidOperationException("La venta " + idVenta + " no existe (puede que ya haya sido eliminada).");

                        fechaVenta = (DateTime)lector["Fecha"];
                        total = Convert.ToDecimal(lector["Total"]);
                        idMetodo = lector["id_metodo"];
                        metodoPago = lector["metodo_pago"];
                        idCliente = lector["IdCliente"];
                    }

                    // 2) Sus líneas
                    var lineas = new List<LineaAEliminar>();
                    using (var cmd = Comando(conexion, transaccion,
                        "SELECT IdArticulo, Producto, Cantidad, PrecioUnitario, ImporteLinea, StockDescontado " +
                        "FROM Venta_Por_Producto WHERE IdVenta = @id",
                        new SqlParameter("@id", idVenta)))
                    using (var lector = cmd.ExecuteReader())
                    {
                        while (lector.Read())
                        {
                            lineas.Add(new LineaAEliminar
                            {
                                IdArticulo = lector["IdArticulo"] == DBNull.Value ? (int?)null : Convert.ToInt32(lector["IdArticulo"]),
                                Producto = lector["Producto"] as string ?? string.Empty,
                                Cantidad = Convert.ToInt32(lector["Cantidad"]),
                                PrecioUnitario = Convert.ToDecimal(lector["PrecioUnitario"]),
                                ImporteLinea = lector["ImporteLinea"] == DBNull.Value ? (decimal?)null : Convert.ToDecimal(lector["ImporteLinea"]),
                                StockDescontado = Convert.ToBoolean(lector["StockDescontado"])
                            });
                        }
                    }

                    // 2b) Sus pagos (una parte por medio; las ventas históricas tienen una sola, derivada de la venta)
                    var pagosDeLaVenta = new List<PagoVenta>();
                    using (var cmd = Comando(conexion, transaccion,
                        "SELECT P.Orden, P.id_metodo, M.metodo_pago, P.MontoBase, P.Porcentaje, P.Recargo, P.Total, P.EsHistorica " +
                        "FROM vw_PagosVenta P LEFT JOIN metodos_de_pago M ON M.id_metodo = P.id_metodo " +
                        "WHERE P.IdVenta = @id ORDER BY P.Orden",
                        new SqlParameter("@id", idVenta)))
                    using (var lector = cmd.ExecuteReader())
                    {
                        while (lector.Read())
                        {
                            bool historica = Convert.ToBoolean(lector["EsHistorica"]);
                            decimal totalParte = Convert.ToDecimal(lector["Total"]);
                            pagosDeLaVenta.Add(new PagoVenta
                            {
                                Orden = Convert.ToInt32(lector["Orden"]),
                                IdMetodo = lector["id_metodo"] == DBNull.Value ? 0 : Convert.ToInt32(lector["id_metodo"]),
                                Metodo = lector["metodo_pago"] as string,
                                MontoBase = lector["MontoBase"] == DBNull.Value ? totalParte : Convert.ToDecimal(lector["MontoBase"]),
                                Porcentaje = lector["Porcentaje"] == DBNull.Value ? 0m : Convert.ToDecimal(lector["Porcentaje"]),
                                Recargo = lector["Recargo"] == DBNull.Value ? 0m : Convert.ToDecimal(lector["Recargo"]),
                                Total = totalParte,
                                EsHistorica = historica
                            });
                        }
                    }

                    // En un pago mixto la constancia nombra todos los medios (el detalle de cada uno queda en VENTAS_ELIMINADAS_PAGOS).
                    if (pagosDeLaVenta.Count > 1)
                    {
                        string nombres = PagoVenta.NombresDeMedios(pagosDeLaVenta);
                        metodoPago = nombres.Length > 100 ? nombres.Substring(0, 100) : nombres;
                    }

                    // 3) Constancia: encabezado
                    resultado.IdAuditoria = Convert.ToInt32(Escalar(conexion, transaccion,
                        "INSERT INTO VENTAS_ELIMINADAS (IdVenta, FechaVenta, Total, IdMetodo, MetodoPago, IdCliente, Usuario, Equipo, Motivo, Responsable) " +
                        "VALUES (@idVenta, @fecha, @total, @idMetodo, @metodo, @idCliente, @usuario, @equipo, @motivo, @responsable); " +
                        "SELECT CAST(SCOPE_IDENTITY() AS int);",
                        new SqlParameter("@idVenta", idVenta),
                        new SqlParameter("@fecha", fechaVenta),
                        new SqlParameter("@total", total),
                        new SqlParameter("@idMetodo", idMetodo),
                        new SqlParameter("@metodo", metodoPago),
                        new SqlParameter("@idCliente", idCliente),
                        new SqlParameter("@usuario", usuario),
                        new SqlParameter("@equipo", equipo),
                        new SqlParameter("@motivo", motivoLimpio),
                        new SqlParameter("@responsable", responsableLimpio)));

                    // 3b) Constancia: pagos
                    foreach (PagoVenta parte in pagosDeLaVenta)
                    {
                        Ejecutar(conexion, transaccion,
                            "INSERT INTO VENTAS_ELIMINADAS_PAGOS (IdAuditoria, Orden, IdMetodo, MetodoPago, MontoBase, Porcentaje, Recargo, Total) " +
                            "VALUES (@auditoria, @orden, @idMetodo, @metodo, @montoBase, @porcentaje, @recargo, @total)",
                            new SqlParameter("@auditoria", resultado.IdAuditoria),
                            new SqlParameter("@orden", parte.Orden),
                            new SqlParameter("@idMetodo", parte.IdMetodo == 0 ? (object)DBNull.Value : parte.IdMetodo),
                            new SqlParameter("@metodo", (object)parte.Metodo ?? DBNull.Value),
                            new SqlParameter("@montoBase", parte.EsHistorica ? (object)DBNull.Value : parte.MontoBase),
                            new SqlParameter("@porcentaje", parte.EsHistorica ? (object)DBNull.Value : parte.Porcentaje),
                            new SqlParameter("@recargo", parte.EsHistorica ? (object)DBNull.Value : parte.Recargo),
                            new SqlParameter("@total", parte.Total));
                    }

                    // 3c) Lo entregado al fiar ("PAGA AHORA"): el cobro del mismo cliente con la misma fecha que esta venta fiada.
                    //     Era parte de esta compra, así que se anula con ella (si quedara, figuraría como un pago de deuda y le
                    //     bajaría la deuda al cliente por una compra que ya no existe). Queda en la constancia, como un pago más.
                    if (idCliente != DBNull.Value && string.Equals(metodoPago as string, "FIADO", StringComparison.OrdinalIgnoreCase))
                    {
                        var entregados = new List<Tuple<int, decimal, object, string>>();
                        using (var cmd = Comando(conexion, transaccion,
                            "SELECT P.Id, P.Monto, P.IdMetodoPago, M.metodo_pago " +
                            "FROM PAGOS_DEUDORES P WITH (UPDLOCK, HOLDLOCK) LEFT JOIN metodos_de_pago M ON M.id_metodo = P.IdMetodoPago " +
                            "WHERE P.IdCliente = @cliente AND P.Fecha = @fecha ORDER BY P.Id",
                            new SqlParameter("@cliente", idCliente),
                            new SqlParameter("@fecha", fechaVenta)))
                        using (var lector = cmd.ExecuteReader())
                        {
                            while (lector.Read())
                                entregados.Add(Tuple.Create(Convert.ToInt32(lector["Id"]), Convert.ToDecimal(lector["Monto"]),
                                                            lector["IdMetodoPago"], lector["metodo_pago"] as string ?? "(sin método)"));
                        }

                        int orden = OrdenEntregadoAlFiar;
                        foreach (var entregado in entregados)
                        {
                            string nombre = PrefijoEntregadoAlFiar + entregado.Item4;
                            Ejecutar(conexion, transaccion,
                                "INSERT INTO VENTAS_ELIMINADAS_PAGOS (IdAuditoria, Orden, IdMetodo, MetodoPago, MontoBase, Porcentaje, Recargo, Total) " +
                                "VALUES (@auditoria, @orden, @idMetodo, @metodo, NULL, NULL, NULL, @total)",
                                new SqlParameter("@auditoria", resultado.IdAuditoria),
                                new SqlParameter("@orden", orden++),
                                new SqlParameter("@idMetodo", entregado.Item3),
                                new SqlParameter("@metodo", nombre.Length > 100 ? nombre.Substring(0, 100) : nombre),
                                new SqlParameter("@total", entregado.Item2));
                            Ejecutar(conexion, transaccion, "DELETE FROM PAGOS_DEUDORES WHERE Id = @id", new SqlParameter("@id", entregado.Item1));
                            resultado.EntregadoAlFiarAnulado += entregado.Item2;
                        }
                        if (entregados.Count > 0)
                            resultado.MediosEntregadoAlFiar = string.Join(" + ", entregados.Select(x => x.Item4).Distinct());
                    }

                    // 4) Constancia: líneas, y devolución del stock
                    foreach (LineaAEliminar linea in lineas)
                    {
                        bool repuesto = false;
                        if (linea.IdArticulo.HasValue && linea.StockDescontado)
                        {
                            repuesto = Ejecutar(conexion, transaccion,
                                "UPDATE ARTICULOS SET Stock = Stock + @cantidad WHERE Id = @id",
                                new SqlParameter("@cantidad", linea.Cantidad),
                                new SqlParameter("@id", linea.IdArticulo.Value)) > 0;
                        }

                        if (repuesto)
                            resultado.UnidadesRepuestas += linea.Cantidad;

                        Ejecutar(conexion, transaccion,
                            "INSERT INTO VENTAS_ELIMINADAS_DETALLE (IdAuditoria, IdArticulo, Producto, Cantidad, PrecioUnitario, ImporteLinea, StockRepuesto) " +
                            "VALUES (@auditoria, @idArticulo, @producto, @cantidad, @precio, @importe, @repuesto)",
                            new SqlParameter("@auditoria", resultado.IdAuditoria),
                            new SqlParameter("@idArticulo", (object)linea.IdArticulo ?? DBNull.Value),
                            new SqlParameter("@producto", linea.Producto),
                            new SqlParameter("@cantidad", linea.Cantidad),
                            new SqlParameter("@precio", linea.PrecioUnitario),
                            new SqlParameter("@importe", (object)linea.ImporteLinea ?? DBNull.Value),
                            new SqlParameter("@repuesto", repuesto));
                    }

                    // 5) Recién ahora se borra la venta
                    Ejecutar(conexion, transaccion, "DELETE FROM DETALLE_COMPRAS_FIADO WHERE IdVenta = @id", new SqlParameter("@id", idVenta));
                    Ejecutar(conexion, transaccion, "DELETE FROM Venta_Por_Producto WHERE IdVenta = @id", new SqlParameter("@id", idVenta));
                    int borradas = Ejecutar(conexion, transaccion, "DELETE FROM Ventas WHERE Id = @id", new SqlParameter("@id", idVenta));
                    if (borradas != 1)
                        throw new InvalidOperationException("No se pudo eliminar la venta " + idVenta + ".");

                    transaccion.Commit();
                }
                catch (SqlException ex) when (ex.Number == 207 || ex.Number == 208)
                {
                    // 207/208: columna u objeto inexistente => la base es de una versión anterior.
                    Deshacer(transaccion);
                    throw new InvalidOperationException(
                        "La base de datos todavía no tiene las tablas de auditoría de ventas. " +
                        "Ejecutá el instalador (INSTALAR.bat) o el script BaseDeDatos\\CATALOGO_DB_RECUPERADA.sql y probá de nuevo.", ex);
                }
                catch
                {
                    Deshacer(transaccion);
                    throw;
                }
            }

            return resultado;
        }

        // Las ventas eliminadas, de la más reciente a la más vieja (para la pantalla de auditoría).
        public System.Data.DataTable ListarVentasEliminadas(int maximo = 500)
        {
            using (var cn = new SqlConnection(ConexionConfig.Cadena))
            {
                try { cn.Open(); AsegurarColumnaResponsable(cn); } catch (SqlException) { /* la consulta de abajo informa el problema */ }
            }

            var datos = new AccesoDATOS();
            try
            {
                datos.SetearConsulta(
                    "SELECT TOP (@maximo) E.FechaEliminacion, E.Responsable, E.Usuario, E.Equipo, E.IdVenta, E.FechaVenta, E.Total, E.MetodoPago, E.Motivo, " +
                    "  ISNULL((SELECT SUM(D.Cantidad) FROM VENTAS_ELIMINADAS_DETALLE D WHERE D.IdAuditoria = E.IdAuditoria AND D.StockRepuesto = 1), 0) AS UnidadesRepuestas, " +
                    "  ISNULL((SELECT SUM(EP.Total) FROM VENTAS_ELIMINADAS_PAGOS EP WHERE EP.IdAuditoria = E.IdAuditoria AND EP.Orden >= " + OrdenEntregadoAlFiar + "), 0) AS EntregadoAlFiar, " +
                    "  STUFF((SELECT ', ' + CAST(D2.Cantidad AS varchar(10)) + ' x ' + D2.Producto " +
                    "         FROM VENTAS_ELIMINADAS_DETALLE D2 WHERE D2.IdAuditoria = E.IdAuditoria " +
                    "         FOR XML PATH(''), TYPE).value('.', 'nvarchar(max)'), 1, 2, '') AS Productos " +
                    "FROM VENTAS_ELIMINADAS E ORDER BY E.FechaEliminacion DESC, E.IdAuditoria DESC");
                datos.setearParametro("@maximo", maximo);
                return datos.EjecutarLecturanuevo();
            }
            catch (Exception ex)
            {
                SqlException sql = ex.InnerException as SqlException;
                if (sql != null && (sql.Number == 207 || sql.Number == 208))
                    throw new InvalidOperationException(
                        "La base de datos todavía no tiene las tablas de auditoría de ventas. " +
                        "Ejecutá el instalador (INSTALAR.bat) o el script BaseDeDatos\\CATALOGO_DB_RECUPERADA.sql y probá de nuevo.", ex);
                throw;
            }
            finally
            {
                datos.CerrarConexion();
            }
        }

        private class LineaAEliminar
        {
            public int? IdArticulo;
            public string Producto;
            public int Cantidad;
            public decimal PrecioUnitario;
            public decimal? ImporteLinea;
            public bool StockDescontado;
        }

        // ---------- Ayudas para trabajar sobre la conexión/transacción abierta ----------

        private static SqlCommand Comando(SqlConnection conexion, SqlTransaction transaccion, string sql, params SqlParameter[] parametros)
        {
            var cmd = new SqlCommand(sql, conexion, transaccion);
            foreach (SqlParameter p in parametros)
            {
                if (p.Value == null)
                    p.Value = DBNull.Value;
                cmd.Parameters.Add(p);
            }
            return cmd;
        }

        private static object Escalar(SqlConnection conexion, SqlTransaction transaccion, string sql, params SqlParameter[] parametros)
        {
            using (SqlCommand cmd = Comando(conexion, transaccion, sql, parametros))
                return cmd.ExecuteScalar();
        }

        private static int Ejecutar(SqlConnection conexion, SqlTransaction transaccion, string sql, params SqlParameter[] parametros)
        {
            using (SqlCommand cmd = Comando(conexion, transaccion, sql, parametros))
                return cmd.ExecuteNonQuery();
        }

        // Si el rollback también falla (conexión cortada), SQL Server igual deshace la transacción al cerrarse la conexión.
        private static void Deshacer(SqlTransaction transaccion)
        {
            try { transaccion.Rollback(); }
            catch { }
        }
    }
}
