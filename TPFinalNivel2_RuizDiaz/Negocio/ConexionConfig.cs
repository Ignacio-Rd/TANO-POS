using System;
using System.Configuration;

namespace Negocios
{
    // Único lugar donde se obtiene la cadena de conexión a la base.
    // Se lee del App.config de la aplicación: <connectionStrings> con name="CatalogoDB".
    //
    // Antes, si el archivo no traía la cadena, se usaba una escrita en el código (.\SQLEXPRESS / CATALOGO_DB_RECUPERADA):
    // un programa mal configurado (o una prueba sin su config) se conectaba en silencio a la base de producción.
    // Ahora falta de configuración = error claro. El instalador siempre deja la cadena en el .config.
    internal static class ConexionConfig
    {
        internal const string NombreConexion = "CatalogoDB";

        public static string Cadena
        {
            get { return Resolver(ConfigurationManager.ConnectionStrings[NombreConexion]); }
        }

        internal static string Resolver(ConnectionStringSettings configurada)
        {
            if (configurada == null || string.IsNullOrWhiteSpace(configurada.ConnectionString))
                throw new InvalidOperationException(
                    "No se encontró la conexión a la base de datos ('" + NombreConexion + "') en el archivo de configuración del programa " +
                    "(Punto De Venta.exe.config). Revisá la sección <connectionStrings> o volvé a ejecutar el instalador.");

            return configurada.ConnectionString;
        }
    }
}
