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
    }

    // Operaciones de venta que tocan VARIAS tablas: se ejecutan dentro de UNA transacción de SQL Server.
    // Si algo falla, se deshace todo y la base queda exactamente como estaba (no quedan ventas a medias).
    public partial class VentaNegocio
    {
        private const int LargoMinimoMotivo = 3;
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
        public ResultadoVenta RegistrarVentaCompleta(List<Articulos> carrito, int idMetodo, string nombreMetodo,
                                                     decimal subtotalSinRecargo, decimal totalConRecargo, int? idCliente = null,
                                                     IDictionary<int, int> cantidadesAFiar = null, PagoInmediato pagoInmediato = null)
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

            var resultado = new ResultadoVenta();
            DateTime fecha = DateTime.Now;

            using (var conexion = new SqlConnection(ConexionConfig.Cadena))
            {
                conexion.Open();
                SqlTransaction transaccion = conexion.BeginTransaction();

                try
                {
                    VentaGuardada principal = GuardarVentaEnTransaccion(conexion, transaccion, unidadesFiadas, idMetodo,
                                                                        totalConRecargo, idCliente, esFiado, fecha, resultado);

                    VentaGuardada pagada = null;
                    if (pagoInmediato != null)
                        pagada = GuardarVentaEnTransaccion(conexion, transaccion, unidadesPagadas, pagoInmediato.IdMetodo,
                                                           pagoInmediato.Total, null, false, fecha, resultado);

                    transaccion.Commit();

                    var armadorDeTickets = new Venta_Por_Producto_Negocio();
                    resultado.IdVenta = principal.IdVenta;
                    resultado.Ticket = armadorDeTickets.FinalizarVentaYPrepararImpresion(
                        principal.IdVenta, fecha, principal.Lineas, subtotalSinRecargo, nombreMetodo, totalConRecargo);

                    if (pagada != null)
                    {
                        resultado.IdVentaPagoInmediato = pagada.IdVenta;
                        resultado.TicketPagoInmediato = armadorDeTickets.FinalizarVentaYPrepararImpresion(
                            pagada.IdVenta, fecha, pagada.Lineas, pagoInmediato.SubtotalSinRecargo, pagoInmediato.NombreMetodo, pagoInmediato.Total);
                    }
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

        private class VentaGuardada
        {
            public int IdVenta;
            public List<Venta_Por_Producto> Lineas = new List<Venta_Por_Producto>();
        }

        // Guarda UNA venta (encabezado, líneas, stock y, si es fiado, el detalle del deudor) dentro de la transacción recibida.
        // No hace commit: lo hace quien la llama, para que varias ventas queden todas o ninguna.
        private VentaGuardada GuardarVentaEnTransaccion(SqlConnection conexion, SqlTransaction transaccion, List<Articulos> unidades,
                                                        int idMetodo, decimal total, int? idCliente, bool guardarDetalleFiado,
                                                        DateTime fecha, ResultadoVenta resultado)
        {
            var grupos = unidades.GroupBy(a => a.Id).Select(g => new { IdArticulo = g.Key, Cantidad = g.Count() }).ToList();

            // 1) Método de pago (de acá sale el recargo que se muestra en el ticket)
            object porcentajeBd = Escalar(conexion, transaccion,
                "SELECT porcentaje FROM metodos_de_pago WHERE id_metodo = @idMetodo",
                new SqlParameter("@idMetodo", idMetodo));
            if (porcentajeBd == null || porcentajeBd == DBNull.Value)
                throw new InvalidOperationException("El método de pago " + idMetodo + " no existe; no se guardó la venta.");
            decimal porcentaje = Convert.ToDecimal(porcentajeBd);

            // 2) Encabezado de la venta (acá queda registrado el pago: total y método)
            object idNuevo = Escalar(conexion, transaccion,
                "INSERT INTO Ventas (Fecha, Total, id_metodo, IdCliente) VALUES (@fecha, @total, @idMetodo, @idCliente); " +
                "SELECT CAST(SCOPE_IDENTITY() AS int);",
                new SqlParameter("@fecha", fecha),
                new SqlParameter("@total", total),
                new SqlParameter("@idMetodo", idMetodo),
                new SqlParameter("@idCliente", (object)idCliente ?? DBNull.Value));
            int idVenta = Convert.ToInt32(idNuevo);

            var guardada = new VentaGuardada { IdVenta = idVenta };

            foreach (var grupo in grupos)
            {
                // 3) Datos actuales del artículo
                string codigo, nombre;
                decimal precio, costo;
                using (var cmd = Comando(conexion, transaccion,
                    "SELECT Codigo, Nombre, Precio, PrecioCosto FROM ARTICULOS WHERE Id = @id",
                    new SqlParameter("@id", grupo.IdArticulo)))
                using (var lector = cmd.ExecuteReader())
                {
                    if (!lector.Read())
                        throw new InvalidOperationException("El artículo " + grupo.IdArticulo + " ya no existe; no se guardó la venta.");

                    codigo = lector["Codigo"] as string ?? string.Empty;
                    nombre = lector["Nombre"] as string ?? string.Empty;
                    precio = Convert.ToDecimal(lector["Precio"]);
                    costo = Convert.ToDecimal(lector["PrecioCosto"]);
                }

                // Lo que SQL Server va a guardar (redondea a 2 decimales): el ticket se arma con esos mismos valores.
                decimal precioGuardado = Math.Round(precio, 2, MidpointRounding.AwayFromZero);
                decimal importeBase = Math.Round(precio * grupo.Cantidad, 2, MidpointRounding.AwayFromZero);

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
