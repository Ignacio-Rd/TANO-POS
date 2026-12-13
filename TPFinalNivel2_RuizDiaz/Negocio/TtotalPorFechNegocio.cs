using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Negocios;
using Dominio;

namespace Negocio_
{
    public class TtotalPorFechNegocio
    {
        public List<TotalPorFecha> listarFecha()
        {
            List<TotalPorFecha> lista = new List<TotalPorFecha>();

            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                datos.SetearConsulta("select Fecha, Total from GananciasDiarias");
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {
                    TotalPorFecha aux = new TotalPorFecha();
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


       public List<TotalPorFecha> TotalPorFechas (DateTime fecha)
        {

            List<TotalPorFecha> lista = new List<TotalPorFecha>();
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                string consulta = "SELECT Fecha, Total FROM GananciasDiarias WHERE CONVERT(date, Fecha) = @fecha";

                datos.SetearConsulta(consulta);
                datos.setearParametro("@fecha", fecha.Date);
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {
                    TotalPorFecha aux = new TotalPorFecha();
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


    }
}
