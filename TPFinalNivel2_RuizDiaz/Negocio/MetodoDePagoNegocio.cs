using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Dominio;
using Negocios;
using Negocio_.Calculos;


namespace Negocio_
{
    public class MetodoDePagoNegocio : IPorcentajeMetodoPago
    {

        public List<Metodo_de_pago> Listametodo()
        {
            List<Metodo_de_pago> lista = new List<Metodo_de_pago>();

            AccesoDATOS datos = new AccesoDATOS();

            try
            {

                datos.SetearConsulta("select id_metodo, metodo_pago, porcentaje, ISNULL(fondo_inicial, 0) as fondo_inicial from metodos_de_pago WHERE metodo_pago <> 'FIADO'");
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {
                    Metodo_de_pago aux = new Metodo_de_pago();
                    aux.id = (int)datos.Lector["id_metodo"];
                    aux.MetodoPago = (string)datos.Lector["metodo_pago"];
                    aux.porcentaje = (decimal)datos.Lector["porcentaje"];
                    aux.FondoInicial = (decimal)datos.Lector["fondo_inicial"];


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

        // Dos métodos con el mismo nombre confunden al sistema (los ids se buscan por nombre en ventas, caja y fiados):
        // se compara sin importar mayúsculas ni espacios de los costados.
        private static string NombreLimpio(string nombre)
        {
            string limpio = (nombre ?? string.Empty).Trim();
            if (limpio.Length == 0)
                throw new InvalidOperationException("El método de pago necesita un nombre.");
            return limpio;
        }

        private bool ExisteOtroConEseNombre(string nombre, int idExcluido)
        {
            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                datos.SetearConsulta("SELECT COUNT(*) FROM metodos_de_pago WHERE UPPER(LTRIM(RTRIM(metodo_pago))) = UPPER(@nombre) AND id_metodo <> @id");
                datos.setearParametro("@nombre", nombre);
                datos.setearParametro("@id", idExcluido);
                datos.EjecutarLectura();

                return datos.Lector.Read() && Convert.ToInt32(datos.Lector[0]) > 0;
            }
            finally
            {
                datos.CerrarConexion();
            }
        }

        private void ValidarNombreNoRepetido(string nombre, int idExcluido)
        {
            if (ExisteOtroConEseNombre(nombre, idExcluido))
                throw new InvalidOperationException("Ya existe un método de pago llamado \"" + nombre + "\". Usá otro nombre o modificá el que ya existe.");
        }

        public void modificarMetodoPago(int id_metodo, string metodo_pago, decimal porcentaje, decimal fondo_inicial)
        {
            metodo_pago = NombreLimpio(metodo_pago);
            ValidarNombreNoRepetido(metodo_pago, id_metodo);

            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                string query = "UPDATE metodos_de_pago SET metodo_pago = @metodo_pago, porcentaje = @porcentaje, fondo_inicial = @fondo_inicial WHERE id_metodo = @id_metodo";

                datos.SetearConsulta(query);
                datos.setearParametro("@fondo_inicial", fondo_inicial);
                datos.setearParametro("@porcentaje", porcentaje);
                datos.setearParametro("@metodo_pago", metodo_pago);
                datos.setearParametro("@id_metodo", id_metodo);

                datos.EjecutarAccion();

            }
            catch (Exception)
            {

                throw;
            }

           
        }

        public void agregarMetodopago(Metodo_de_pago nuevo)
        {
            string nombre = NombreLimpio(nuevo.MetodoPago);
            ValidarNombreNoRepetido(nombre, 0);

            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                datos.SetearConsulta("INSERT INTO metodos_de_pago (metodo_pago, porcentaje, fondo_inicial) VALUES (@metodo_pago, @porcentaje, @fondo_inicial)");
                datos.setearParametro("@metodo_pago", nombre);
                datos.setearParametro("@porcentaje", nuevo.porcentaje);
                datos.setearParametro("@fondo_inicial", nuevo.FondoInicial);
                

                datos.EjecutarAccion();

            }
            catch (Exception)
            {

                throw;
            }

        }

        // Efectivo es el método base de la caja (el cierre, el fondo inicial y el tablero lo buscan por nombre): no se elimina nunca.
        public const string MetodoEfectivo = "Efectivo";

        public void EliminarMetodoPago(int id)
        {
            if (NombreDelMetodo(id) == MetodoEfectivo)
                throw new InvalidOperationException("El método de pago Efectivo no se puede eliminar.");

            try
            {
                AccesoDATOS datos = new AccesoDATOS();
                datos.SetearConsulta("delete from metodos_de_pago where id_metodo = @id");
                datos.setearParametro("@id", id);

                datos.EjecutarAccion();
            }
            catch (Exception)
            {

                throw;
            }
        }

        private string NombreDelMetodo(int id)
        {
            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                datos.SetearConsulta("select metodo_pago from metodos_de_pago where id_metodo = @id");
                datos.setearParametro("@id", id);
                datos.EjecutarLectura();

                return datos.Lector.Read() ? datos.Lector["metodo_pago"].ToString() : null;
            }
            finally
            {
                datos.CerrarConexion();
            }
        }

        public decimal ObtenerPorcentaje(string metodo)
        {
            AccesoDATOS datos = new AccesoDATOS();
            // 1. Inicializamos con un valor por defecto
            decimal porcentaje = 0;

            try
            {
                datos.SetearConsulta("select porcentaje from metodos_de_pago where metodo_pago = @metodo");
                datos.setearParametro("@metodo", metodo);
                datos.EjecutarLectura();

                if (datos.Lector.Read())
                {
                    // Verificamos que no sea nulo en la DB antes de convertir
                    if (!(datos.Lector["porcentaje"] is DBNull))
                        porcentaje = (decimal)datos.Lector["porcentaje"];
                }

                return porcentaje;
            }
            catch (Exception)
            {
                // Se relanza sin perder el lugar original del error.
                throw;
            }
            finally
            {
                // 2. IMPORTANTE: Siempre cerrar la conexión
                datos.CerrarConexion();
            }
        }


        public decimal Elegir_metodopago(decimal precio, string metodo)
        {
            // El porcentaje se lee de la base (ObtenerPorcentaje) y la cuenta vive en ServicioCobro.
            return new ServicioCobro(this).AplicarRecargo(precio, metodo);
        }



        public int IdDelMetodo(string metodo)
        {
            int metodoDePago;

            if (!string.IsNullOrEmpty(metodo))  //este condicional me dice que va a pasar la barrera del if si no es nulo o vacío
            {

                AccesoDATOS datos = new AccesoDATOS(); // inicio una instancia de mi acceso a datos

                try
                {

                    datos.SetearConsulta("select id_metodo from metodos_de_pago where metodo_pago = @metodo"); //Hago la consulta a mi base de datos con la funcion setear consulta
                    datos.setearParametro("@metodo", metodo); //seteo el parametro
                    datos.EjecutarLectura();

                    if (datos.Lector.Read())
                    {
                        metodoDePago = (int)datos.Lector["id_metodo"]; //agrego a mi variable metodo de pago el id del metodo de pago que me arroja mi consulta sql

                        return metodoDePago; //devuelvo el metodo de pago
                    }

                    else
                    {

                        return -1;
                    }



                }
                catch (Exception)
                {

                    return - 1;
                }
                finally
                {
                    datos.CerrarConexion();
                }



            }

            return -1;

        }

    }
    }
