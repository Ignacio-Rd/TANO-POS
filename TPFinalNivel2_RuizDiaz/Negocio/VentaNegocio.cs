using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Dominio;
using Negocios;
using System.Data.SqlClient;


namespace Negocio_
{
    public partial class VentaNegocio
    {

        public List<Ventas> Listar_ventas()
        {
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                // Ventas + cobros de deudores, igual que el historial filtrado: sin los cobros, la lista inicial
                // no mostraba los pagos de deuda (ni lo entregado con "PAGA AHORA" al fiar).
                datos.SetearConsulta(ColumnasDeVentaConPagos + @"
            FROM Ventas V
            INNER JOIN vw_PagosVenta PV ON PV.IdVenta = V.Id
            INNER JOIN metodos_de_pago M ON M.id_metodo = PV.id_metodo

            UNION ALL
" + ColumnasDeCobroDeudor + @"
            FROM PAGOS_DEUDORES P
            INNER JOIN metodos_de_pago M ON P.IdMetodoPago = M.id_metodo

            ORDER BY Fecha DESC, EsCobro, Id DESC, Orden;");
                datos.EjecutarLectura();

                return LeerVentasConPagos(datos.Lector);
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

        // Una fila por PARTE DE PAGO (una venta pagada con dos medios ocupa dos filas): ventas y cobros de deudores
        // comparten las mismas columnas para poder unirse. Las ventas históricas tienen una sola parte, derivada de Ventas.
        private const string ColumnasDeVentaConPagos = @"
            SELECT V.Id, V.Fecha, V.Total, V.IdCliente, V.id_metodo, CAST(0 AS bit) AS EsCobro,
                   PV.Orden, PV.id_metodo AS IdMetodoPago, M.metodo_pago AS MetodoPago,
                   PV.MontoBase, PV.Porcentaje, PV.Recargo, PV.Total AS TotalPago, PV.EsHistorica,
                   (SELECT CL.Nombre FROM Clientes CL WHERE CL.Id = V.IdCliente) AS NombreCliente,
                   " + PagadoAlFiarDeLaVentaV + @" AS PagadoAlFiar,
                   CAST(0 AS bit) AS EsEntregadoAlFiar";

        // Lo que se entregó al fiar la venta V ("PAGA AHORA"): el cobro se guarda con el mismo cliente y la misma fecha y hora
        // exactas que la venta fiada (ver RegistrarVentaCompleta). 0 en las ventas que no son fiadas.
        private const string PagadoAlFiarDeLaVentaV = @"ISNULL((SELECT SUM(PAF.Monto) FROM PAGOS_DEUDORES PAF
                     WHERE V.IdCliente IS NOT NULL AND PAF.IdCliente = V.IdCliente AND PAF.Fecha = V.Fecha
                       AND V.id_metodo IN (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'FIADO')), 0)";

        private const string ColumnasDeCobroDeudor = @"
            SELECT P.Id, P.Fecha, P.Monto AS Total, P.IdCliente, P.IdMetodoPago AS id_metodo, CAST(1 AS bit) AS EsCobro,
                   1 AS Orden, P.IdMetodoPago, M.metodo_pago AS MetodoPago,
                   CAST(NULL AS decimal(18,2)) AS MontoBase, CAST(NULL AS decimal(5,2)) AS Porcentaje, CAST(NULL AS decimal(18,2)) AS Recargo,
                   P.Monto AS TotalPago, CAST(1 AS bit) AS EsHistorica,
                   (SELECT CL.Nombre FROM Clientes CL WHERE CL.Id = P.IdCliente) AS NombreCliente,
                   CAST(0 AS decimal(18,2)) AS PagadoAlFiar,
                   -- Lo entregado al fiar: el cobro tiene el mismo cliente y la misma hora que una venta fiada.
                   CAST(CASE WHEN EXISTS (SELECT 1 FROM Ventas VF
                                          WHERE VF.IdCliente = P.IdCliente AND VF.Fecha = P.Fecha
                                            AND VF.id_metodo IN (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'FIADO'))
                             THEN 1 ELSE 0 END AS bit) AS EsEntregadoAlFiar";

        // Arma las ventas (con sus pagos) a partir de las filas por parte de pago, que llegan juntas y ordenadas.
        // El medio de la venta es el principal (Ventas.id_metodo); si hay varios, el nombre los lista a todos.
        private static List<Ventas> LeerVentasConPagos(SqlDataReader lector)
        {
            var lista = new List<Ventas>();
            Ventas actual = null;

            while (lector.Read())
            {
                int id = (int)lector["Id"];
                bool esCobro = (bool)lector["EsCobro"];

                if (actual == null || actual.Id != id || actual.EsCobroDeuda != esCobro)
                {
                    actual = new Ventas
                    {
                        Id = id,
                        Fecha = (DateTime)lector["Fecha"],
                        Total = (decimal)lector["Total"],
                        Id_metodo = (int)lector["id_metodo"],
                        IdCliente = lector["IdCliente"] == DBNull.Value ? (int?)null : Convert.ToInt32(lector["IdCliente"]),
                        EsCobroDeuda = esCobro,
                        Cliente = lector["NombreCliente"] == DBNull.Value ? string.Empty : (string)lector["NombreCliente"],
                        PagadoAlFiar = Convert.ToDecimal(lector["PagadoAlFiar"]),
                        EsEntregadoAlFiar = (bool)lector["EsEntregadoAlFiar"],
                        metododepago = new Metodo_de_pago()
                    };
                    lista.Add(actual);
                }

                decimal totalParte = (decimal)lector["TotalPago"];
                actual.Pagos.Add(new PagoVenta
                {
                    Orden = Convert.ToInt32(lector["Orden"]),
                    IdMetodo = Convert.ToInt32(lector["IdMetodoPago"]),
                    Metodo = (string)lector["MetodoPago"],
                    MontoBase = lector["MontoBase"] == DBNull.Value ? totalParte : (decimal)lector["MontoBase"],
                    Porcentaje = lector["Porcentaje"] == DBNull.Value ? 0m : (decimal)lector["Porcentaje"],
                    Recargo = lector["Recargo"] == DBNull.Value ? 0m : (decimal)lector["Recargo"],
                    Total = totalParte,
                    EsHistorica = (bool)lector["EsHistorica"]
                });
            }

            foreach (Ventas venta in lista)
                venta.metododepago.MetodoPago = PagoVenta.NombresDeMedios(venta.Pagos);

            return lista;
        }



        // Detalle de un cobro de deuda (fila "Cobro de deuda" del historial). Los cobros están en PAGOS_DEUDORES, con su propia
        // numeración: NUNCA se buscan en Ventas (antes el detalle tomaba la venta que tuviera el mismo número). null si no existe.
        public DetalleCobroDeuda ObtenerDetalleCobro(int idCobro)
        {
            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                // Deuda antes = fiados del cliente hasta ese momento - cobros anteriores (por fecha, y por número si es la misma).
                // Venta fiada asociada = la fiada del mismo cliente en el mismo instante (el "PAGA AHORA" de Fiar venta).
                datos.SetearConsulta(@"
                    SELECT P.Id, P.Fecha, P.Monto, P.IdCliente, C.Nombre AS Cliente, M.metodo_pago AS MetodoPago,
                           ISNULL((SELECT SUM(V.Total) FROM Ventas V
                                   WHERE V.IdCliente = P.IdCliente AND V.Fecha <= P.Fecha
                                     AND V.id_metodo IN (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'FIADO')), 0)
                         - ISNULL((SELECT SUM(P2.Monto) FROM PAGOS_DEUDORES P2
                                   WHERE P2.IdCliente = P.IdCliente
                                     AND (P2.Fecha < P.Fecha OR (P2.Fecha = P.Fecha AND P2.Id < P.Id))), 0) AS DeudaAntes,
                           (SELECT TOP 1 V.Id FROM Ventas V
                             WHERE V.IdCliente = P.IdCliente AND V.Fecha = P.Fecha
                               AND V.id_metodo IN (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'FIADO')
                             ORDER BY V.Id DESC) AS IdVentaFiada
                    FROM PAGOS_DEUDORES P
                    LEFT JOIN Clientes C ON C.Id = P.IdCliente
                    LEFT JOIN metodos_de_pago M ON M.id_metodo = P.IdMetodoPago
                    WHERE P.Id = @id");
                datos.setearParametro("@id", idCobro);
                datos.EjecutarLectura();

                if (!datos.Lector.Read())
                    return null;

                var l = datos.Lector;
                return new DetalleCobroDeuda
                {
                    IdCobro = (int)l["Id"],
                    Fecha = (DateTime)l["Fecha"],
                    Monto = (decimal)l["Monto"],
                    IdCliente = Convert.ToInt32(l["IdCliente"]),
                    Cliente = l["Cliente"] == DBNull.Value ? "(cliente borrado)" : (string)l["Cliente"],
                    MetodoPago = l["MetodoPago"] == DBNull.Value ? "(sin método)" : (string)l["MetodoPago"],
                    DeudaAntes = (decimal)l["DeudaAntes"],
                    IdVentaFiada = l["IdVentaFiada"] == DBNull.Value ? (int?)null : Convert.ToInt32(l["IdVentaFiada"])
                };
            }
            finally
            {
                datos.CerrarConexion();
            }
        }

        // Detalle de una venta fiada (fila "Venta fiada" del historial): si fió toda la compra o si pagó una parte en el momento.
        // - Pago a cuenta ("PAGA AHORA"): cobro del mismo cliente en el mismo instante (se guardan juntos, con la misma fecha).
        // - Fiado parcial anterior: venta sin cliente y no fiada en el mismo instante (también se guardaban juntas).
        // Deuda antes = fiados anteriores del cliente (por fecha, y por número si es la misma) - cobros anteriores a la venta.
        // null si no existe o si no es una venta fiada.
        public DetalleVentaFiada ObtenerDetalleVentaFiada(int idVenta)
        {
            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                datos.SetearConsulta(@"
                    SELECT V.Id, V.Fecha, V.Total, V.IdCliente, C.Nombre AS Cliente,
                           PC.Id AS IdCobro, PC.Monto AS PagoMonto, MP.metodo_pago AS PagoMetodo,
                           VA.Id AS IdAparte, VA.Total AS AparteTotal, MA.metodo_pago AS AparteMetodo,
                           ISNULL((SELECT SUM(V2.Total) FROM Ventas V2
                                   WHERE V2.IdCliente = V.IdCliente
                                     AND (V2.Fecha < V.Fecha OR (V2.Fecha = V.Fecha AND V2.Id < V.Id))
                                     AND V2.id_metodo IN (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'FIADO')), 0)
                         - ISNULL((SELECT SUM(P2.Monto) FROM PAGOS_DEUDORES P2
                                   WHERE P2.IdCliente = V.IdCliente AND P2.Fecha < V.Fecha), 0) AS DeudaAntes
                    FROM Ventas V
                    LEFT JOIN Clientes C ON C.Id = V.IdCliente
                    OUTER APPLY (SELECT TOP 1 P.Id, P.Monto, P.IdMetodoPago FROM PAGOS_DEUDORES P
                                 WHERE P.IdCliente = V.IdCliente AND P.Fecha = V.Fecha ORDER BY P.Id) PC
                    LEFT JOIN metodos_de_pago MP ON MP.id_metodo = PC.IdMetodoPago
                    OUTER APPLY (SELECT TOP 1 V3.Id, V3.Total, V3.id_metodo FROM Ventas V3
                                 WHERE V3.Fecha = V.Fecha AND V3.Id <> V.Id AND V3.IdCliente IS NULL
                                   AND V3.id_metodo NOT IN (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'FIADO')
                                 ORDER BY V3.Id) VA
                    LEFT JOIN metodos_de_pago MA ON MA.id_metodo = VA.id_metodo
                    WHERE V.Id = @id AND V.IdCliente IS NOT NULL
                      AND V.id_metodo IN (SELECT id_metodo FROM metodos_de_pago WHERE metodo_pago = 'FIADO')");
                datos.setearParametro("@id", idVenta);
                datos.EjecutarLectura();

                if (!datos.Lector.Read())
                    return null;

                var l = datos.Lector;
                bool conCobro = l["IdCobro"] != DBNull.Value;
                bool conAparte = l["IdAparte"] != DBNull.Value;
                return new DetalleVentaFiada
                {
                    IdVenta = (int)l["Id"],
                    Fecha = (DateTime)l["Fecha"],
                    Total = (decimal)l["Total"],
                    IdCliente = Convert.ToInt32(l["IdCliente"]),
                    Cliente = l["Cliente"] == DBNull.Value ? "(cliente borrado)" : (string)l["Cliente"],
                    IdCobro = conCobro ? Convert.ToInt32(l["IdCobro"]) : (int?)null,
                    PagoEnElMomento = conCobro ? (decimal)l["PagoMonto"] : 0m,
                    MetodoPagoEnElMomento = !conCobro ? null : l["PagoMetodo"] == DBNull.Value ? "(sin método)" : (string)l["PagoMetodo"],
                    IdVentaPagadaAparte = conAparte ? Convert.ToInt32(l["IdAparte"]) : (int?)null,
                    TotalPagadoAparte = conAparte ? (decimal)l["AparteTotal"] : 0m,
                    MetodoPagadoAparte = !conAparte ? null : l["AparteMetodo"] == DBNull.Value ? "(sin método)" : (string)l["AparteMetodo"],
                    DeudaAntes = (decimal)l["DeudaAntes"]
                };
            }
            finally
            {
                datos.CerrarConexion();
            }
        }

        // EN VentaNegocio.cs

        // El método cambia de void a int
        public int Agregar_venta(DateTime fecha, decimal Total, int id_metodo)
        {
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                // La consulta debe incluir SELECT SCOPE_IDENTITY()
                datos.SetearConsulta("insert into Ventas(Fecha, Total, id_metodo) values (@fecha, @total, @idmetodo); SELECT SCOPE_IDENTITY();");

                datos.setearParametro("@fecha", fecha);
                datos.setearParametro("@total", Total);
                datos.setearParametro("@idmetodo", id_metodo);

                // 🚨 REEMPLAZO: En lugar de datos.EjecutarAccion(), usa EjecutarScalar()
                object resultado = datos.EjecutarScalar();

                if (resultado != null && resultado != DBNull.Value)
                {
                    // Convertimos el resultado de la base de datos (generalmente un decimal) a int
                    return Convert.ToInt32(resultado);
                }

                return 0; // Retorna 0 si no se pudo obtener el ID
            }
            catch (Exception)
            {
                throw;
            }
            // El 'finally' ya no es necesario aquí si EjecutarScalar lo maneja internamente.
        }


        public void Agregar(Ventas nueva)
        {
            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                // Asegúrate de que los nombres de las columnas coincidan con tu DB
                datos.SetearConsulta("INSERT INTO VENTAS (Fecha, Total, Id_metodo, IdCliente) VALUES (@fecha, @total, @idmetodo, @idcliente)");

                datos.setearParametro("@fecha", nueva.Fecha);
                datos.setearParametro("@total", nueva.Total);
                datos.setearParametro("@idmetodo", nueva.Id_metodo);

                // Si la venta tiene un cliente (es fiada), mandamos el ID, sino mandamos NULL
                if (nueva.IdCliente != null)
                    datos.setearParametro("@idcliente", nueva.IdCliente);
                else
                    datos.setearParametro("@idcliente", DBNull.Value);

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

        public decimal deuda()
        {

            AccesoDATOS datos = new AccesoDATOS();
            decimal deudaHistorica = 0;

            datos.SetearConsulta(@"
            SELECT 
            (ISNULL((SELECT SUM(Total) FROM Ventas V INNER JOIN metodos_de_pago M ON V.id_metodo = M.id_metodo WHERE M.metodo_pago = 'FIADO'), 0) - 
             ISNULL((SELECT SUM(Monto) FROM PAGOS_DEUDORES), 0)) as SaldoHistorico");

            try
            {
                datos.EjecutarLectura();
                if (datos.Lector.Read())
                {
                    deudaHistorica = (decimal)datos.Lector["SaldoHistorico"];
                }

                return deudaHistorica;
            }
            finally
            {
                datos.CerrarConexion();
            }


        }

        public List<Ventas> FiltrarFecha(DateTime fecha)
        {
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                // Usamos UNION ALL para juntar Ventas Reales (una fila por parte de pago) + Cobros de Deudores
                string consulta = @"
            -- 1. Traer las ventas del día (incluye el FIADO, que el desglose separa)" + ColumnasDeVentaConPagos + @"
            FROM Ventas V
            INNER JOIN vw_PagosVenta PV ON PV.IdVenta = V.Id
            INNER JOIN metodos_de_pago M ON M.id_metodo = PV.id_metodo
            WHERE CONVERT(date, V.Fecha) = @fecha

            UNION ALL

            -- 2. Traer Cobros de Deudores (como si fueran una venta más de ingreso)" + ColumnasDeCobroDeudor + @"
            FROM PAGOS_DEUDORES P
            INNER JOIN metodos_de_pago M ON P.IdMetodoPago = M.id_metodo
            WHERE CONVERT(date, P.Fecha) = @fecha

            ORDER BY Fecha DESC, EsCobro, Id DESC, Orden;";

                datos.SetearConsulta(consulta);
                datos.setearParametro("@fecha", fecha.Date);
                datos.EjecutarLectura();

                return LeerVentasConPagos(datos.Lector);
            }


            catch (Exception) { throw; }
            finally { datos.CerrarConexion(); }
        }
        


        public List<Ventas> ConsultaRango(DateTime horainicio, DateTime horafin, out decimal deudaHistorica)
        {
            List<Ventas> lista;
            AccesoDATOS datos = new AccesoDATOS();
            deudaHistorica = 0;

            try
            {
                // Usamos UNION ALL para juntar Ventas Reales (una fila por parte de pago) + Cobros de Deudores en el rango horario
                string consulta = @"
            -- 1. Traer Ventas del rango" + ColumnasDeVentaConPagos + @"
            FROM Ventas V
            INNER JOIN vw_PagosVenta PV ON PV.IdVenta = V.Id
            INNER JOIN metodos_de_pago M ON M.id_metodo = PV.id_metodo
            WHERE V.Fecha BETWEEN @HoraInicio AND @HoraFin

            UNION ALL

            -- 2. Traer Cobros de Deudores del rango" + ColumnasDeCobroDeudor + @"
            FROM PAGOS_DEUDORES P
            INNER JOIN metodos_de_pago M ON P.IdMetodoPago = M.id_metodo
            WHERE P.Fecha BETWEEN @HoraInicio AND @HoraFin

            ORDER BY Fecha DESC, EsCobro, Id DESC, Orden;";

                datos.SetearConsulta(consulta);
                datos.setearParametro("@HoraInicio", horainicio);
                datos.setearParametro("@HoraFin", horafin);
                datos.EjecutarLectura();

                lista = LeerVentasConPagos(datos.Lector);
                datos.Lector.Close();
                datos.CerrarConexion(); // <--- HAY QUE CERRARLA PARA PODER VOLVER A ABRIRLA ABAJO
                                        // -----------------------

                // 2. QUERY DE DEUDA HISTÓRICA
                datos.LimpiarParametros(); // Limpiamos por seguridad
                // 3. Obtener la Deuda Histórica Total (Saldo real acumulado)
                datos.SetearConsulta(@"
            SELECT 
            (ISNULL((SELECT SUM(Total) FROM Ventas V INNER JOIN metodos_de_pago M ON V.id_metodo = M.id_metodo WHERE M.metodo_pago = 'FIADO'), 0) - 
             ISNULL((SELECT SUM(Monto) FROM PAGOS_DEUDORES), 0)) as SaldoHistorico");

                datos.EjecutarLectura();
                if (datos.Lector.Read())
                {
                    deudaHistorica = (decimal)datos.Lector["SaldoHistorico"];
                }

                return lista;
            }
            catch (Exception) { throw; }
            finally { datos.CerrarConexion(); }
        }
        // Lo realmente cobrado en el día: ventas que NO son fiado + cobros de deudas. Es el mismo criterio del historial de
        // ventas y del cierre de caja (una venta fiada todavía no es plata en la caja: entra recién cuando el cliente la paga).
        public decimal TotalDia(DateTime Fecha)
        {
            DateTime inicio = Fecha.Date;
            return TotalCobrado(inicio, inicio.AddDays(1));
        }

        // Mismo criterio que TotalDia, entre dos momentos (incluye 'hasta' hasta el último segundo indicado).
        public decimal TotalPorRango(DateTime desde, DateTime hasta)
        {
            return TotalCobrado(desde, hasta.AddSeconds(1));
        }

        // Suma lo cobrado en [inicio, finExclusivo).
        private decimal TotalCobrado(DateTime inicio, DateTime finExclusivo)
        {
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                datos.SetearConsulta(@"
                    SELECT
                      ISNULL((SELECT SUM(PV.Total)
                              FROM vw_PagosVenta PV
                              INNER JOIN metodos_de_pago M ON PV.id_metodo = M.id_metodo
                              WHERE PV.Fecha >= @inicio AND PV.Fecha < @fin AND M.metodo_pago <> 'FIADO'), 0)
                      +
                      ISNULL((SELECT SUM(P.Monto)
                              FROM PAGOS_DEUDORES P
                              WHERE P.Fecha >= @inicio AND P.Fecha < @fin), 0) AS TotalRecaudado");
                datos.setearParametro("@inicio", inicio);
                datos.setearParametro("@fin", finExclusivo);
                datos.EjecutarLectura();

                if (datos.Lector.Read() && datos.Lector["TotalRecaudado"] != DBNull.Value)
                    return Convert.ToDecimal(datos.Lector["TotalRecaudado"]);

                return 0;
            }
            finally
            {
                datos.CerrarConexion();
            }
        }
    }
}




        


       