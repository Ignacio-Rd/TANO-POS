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
                datos.SetearConsulta(ColumnasDeVentaConPagos + @"
            FROM Ventas V
            INNER JOIN vw_PagosVenta PV ON PV.IdVenta = V.Id
            INNER JOIN metodos_de_pago M ON M.id_metodo = PV.id_metodo
            ORDER BY V.Fecha DESC, V.Id DESC, PV.Orden;");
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
                   PV.MontoBase, PV.Porcentaje, PV.Recargo, PV.Total AS TotalPago, PV.EsHistorica";

        private const string ColumnasDeCobroDeudor = @"
            SELECT P.Id, P.Fecha, P.Monto AS Total, P.IdCliente, P.IdMetodoPago AS id_metodo, CAST(1 AS bit) AS EsCobro,
                   1 AS Orden, P.IdMetodoPago, M.metodo_pago AS MetodoPago,
                   CAST(NULL AS decimal(18,2)) AS MontoBase, CAST(NULL AS decimal(5,2)) AS Porcentaje, CAST(NULL AS decimal(18,2)) AS Recargo,
                   P.Monto AS TotalPago, CAST(1 AS bit) AS EsHistorica";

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




        


       