using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Dominio;
using Negocios;
using Negocio_;

namespace Negocio_
{
    public class ProveedorNegocio
    {


        public List<Proveedor> listar()
        {
            List<Proveedor> lista = new List<Proveedor>();
            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                datos.SetearConsulta("SELECT Id, Nombre, Cuit, Telefono, Estado FROM PROVEEDORES WHERE Estado = 1");
                datos.EjecutarLectura();

                while (datos.Lector.Read())
                {
                    Proveedor aux = new Proveedor();
                    aux.Id = (int)datos.Lector["Id"];
                    aux.Nombre = (string)datos.Lector["Nombre"];

                    // Manejo de nulos por si Cuit o Telefono están vacíos
                    aux.Cuit = datos.Lector["Cuit"] is DBNull ? "" : (string)datos.Lector["Cuit"];
                    aux.Telefono = datos.Lector["Telefono"] is DBNull ? "" : (string)datos.Lector["Telefono"];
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



        // True si ya hay un proveedor con ese nombre (sin distinguir mayúsculas ni espacios de los costados).
        public bool ExisteNombre(string nombre)
        {
            AccesoDATOS datos = new AccesoDATOS();
            try
            {
                datos.SetearConsulta("SELECT COUNT(*) FROM PROVEEDORES WHERE LTRIM(RTRIM(Nombre)) = @nombre");
                datos.setearParametro("@nombre", (nombre ?? string.Empty).Trim());
                return Convert.ToInt32(datos.EjecutarScalar()) > 0;
            }
            finally
            {
                datos.CerrarConexion();
            }
        }

        public void agregar(Proveedor nuevo)
        {
            // Dos proveedores con el mismo nombre se confunden en las pantallas; se evita desde el alta.
            string nombre = (nuevo.Nombre ?? string.Empty).Trim();
            if (nombre.Length == 0)
                throw new ArgumentException("El nombre del proveedor no puede estar vacío.");
            if (ExisteNombre(nombre))
                throw new InvalidOperationException("Ya existe un proveedor llamado '" + nombre + "'.");

            AccesoDATOS datos = new AccesoDATOS();

            try
            {
                datos.SetearConsulta("INSERT INTO PROVEEDORES (Nombre, Cuit, Telefono, Estado) VALUES (@nombre, @cuit, @tel, 1)");
                datos.setearParametro("@nombre", nombre);

                // Esto evita el error de la captura 442
                datos.setearParametro("@cuit", (object)nuevo.Cuit ?? DBNull.Value);
                datos.setearParametro("@tel", (object)nuevo.Telefono ?? DBNull.Value);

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


       

      


    }

}
