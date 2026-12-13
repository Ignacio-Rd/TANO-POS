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
            List<Ventas> lista = new List<Ventas>();

            AccesoDATOS datos = new AccesoDATOS();

            try
            {

                datos.SetearConsulta("select V.Id, Fecha, Total, M.metodo_pago as MetodoPago, V.id_metodo AS IdMetodo from Ventas V,  metodos_de_pago M where V.id_metodo = M.id_metodo ORDER BY V.Fecha DESC;" +
                    " ");
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {

                    Ventas aux = new Ventas();
                    aux.Id = (int)datos.Lector["Id"];
                    aux.Fecha = (DateTime)datos.Lector["Fecha"];
                    aux.Total = (decimal)datos.Lector["Total"];
                    aux.Id_metodo = (int)datos.Lector["Idmetodo"];
                    aux.metododepago = new Metodo_de_pago();
                    aux.metododepago.MetodoPago = (string)datos.Lector["Metodopago"];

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
            List<Ventas> lista = new List<Ventas>();
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                // Usamos UNION ALL para juntar Ventas Reales + Cobros de Deudores
                string consulta = @"
            -- 1. Traer Ventas que NO sean FIADO
            SELECT V.Id, V.Fecha, V.Total, V.id_metodo, M.metodo_pago AS Metodopago, CAST(0 AS bit) AS EsCobro 
            FROM Ventas V 
            INNER JOIN metodos_de_pago M ON V.id_metodo = M.id_metodo 
            WHERE CONVERT(date, V.Fecha) = @fecha 
            

            UNION ALL

            -- 2. Traer Cobros de Deudores (como si fueran una venta más de ingreso)
            SELECT P.Id, P.Fecha, P.Monto as Total, P.IdMetodoPago, M.metodo_pago AS Metodopago, CAST(1 AS bit) AS EsCobro
            FROM PAGOS_DEUDORES P
            INNER JOIN metodos_de_pago M ON P.IdMetodoPago = M.id_metodo
            WHERE CONVERT(date, P.Fecha) = @fecha
            
            ORDER BY Fecha DESC;";

                datos.SetearConsulta(consulta);
                datos.setearParametro("@fecha", fecha.Date);
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {
                    Ventas aux = new Ventas();
                    aux.Id = (int)datos.Lector["Id"];
                    aux.Fecha = (DateTime)datos.Lector["Fecha"];
                    aux.Total = (decimal)datos.Lector["Total"];
                    aux.Id_metodo = (int)datos.Lector["id_metodo"];
                    aux.metododepago = new Metodo_de_pago();
                    aux.metododepago.MetodoPago = (string)datos.Lector["Metodopago"];
                    aux.EsCobroDeuda = (bool)datos.Lector["EsCobro"];

                    // Opcional: Podés marcar los cobros de deuda con un texto especial si querés
                    // if (datos.Lector["Metodopago"].ToString() == "Efectivo") { ... }

                    lista.Add(aux);
                }

                // Según tu reporte de cierre de caja, el saldo real es la diferencia histórica
               

                return lista;
            }


            catch (Exception) { throw; }
            finally { datos.CerrarConexion(); }
        }
        


        public List<Ventas> ConsultaRango(DateTime horainicio, DateTime horafin, out decimal deudaHistorica)
        {
            List<Ventas> lista = new List<Ventas>();
            AccesoDATOS datos = new AccesoDATOS();
            deudaHistorica = 0;

            try
            {
                // Usamos UNION ALL para juntar Ventas Reales + Cobros de Deudores en el rango horario
                string consulta = @"
            -- 1. Traer Ventas del rango
            SELECT V.Id, V.Fecha, V.Total, V.id_metodo, M.metodo_pago AS Metodopago, CAST(0 AS bit) AS EsCobro 
            FROM Ventas V 
            INNER JOIN metodos_de_pago M ON V.id_metodo = M.id_metodo 
            WHERE V.Fecha BETWEEN @HoraInicio AND @HoraFin

            UNION ALL

            -- 2. Traer Cobros de Deudores del rango
            SELECT P.Id, P.Fecha, P.Monto as Total, P.IdMetodoPago, M.metodo_pago AS Metodopago, CAST(1 AS bit) AS EsCobro
            FROM PAGOS_DEUDORES P
            INNER JOIN metodos_de_pago M ON P.IdMetodoPago = M.id_metodo
            WHERE P.Fecha BETWEEN @HoraInicio AND @HoraFin
            
            ORDER BY Fecha DESC;";

                datos.SetearConsulta(consulta);
                datos.setearParametro("@HoraInicio", horainicio);
                datos.setearParametro("@HoraFin", horafin);
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {
                    Ventas aux = new Ventas();
                    aux.Id = (int)datos.Lector["Id"];
                    aux.Fecha = (DateTime)datos.Lector["Fecha"];
                    aux.Total = (decimal)datos.Lector["Total"];
                    aux.Id_metodo = (int)datos.Lector["id_metodo"];
                    aux.metododepago = new Metodo_de_pago { MetodoPago = (string)datos.Lector["Metodopago"] };
                    aux.EsCobroDeuda = (bool)datos.Lector["EsCobro"];
                    lista.Add(aux);
                }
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
                      ISNULL((SELECT SUM(V.Total)
                              FROM Ventas V
                              INNER JOIN metodos_de_pago M ON V.id_metodo = M.id_metodo
                              WHERE V.Fecha >= @inicio AND V.Fecha < @fin AND M.metodo_pago <> 'FIADO'), 0)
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




        


       