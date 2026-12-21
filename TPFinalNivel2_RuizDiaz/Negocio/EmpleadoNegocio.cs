using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using Dominio;
using Negocio_.Calculos;
using Negocios;

namespace Negocio_
{
    // Alta, edición y baja lógica (Activo) de los cajeros. Todo con SQL parametrizado.
    // Los errores de validación se lanzan como InvalidOperationException con un mensaje para mostrar tal cual.
    public class EmpleadoNegocio
    {
        // Errores de SQL Server por clave/índice único repetido.
        private const int ErrorIndiceUnico = 2601;
        private const int ErrorClaveUnica = 2627;

        // Ordenados alfabéticamente. soloActivos = true para el desplegable de la pantalla principal.
        public List<Empleado> Listar(bool soloActivos)
        {
            var lista = new List<Empleado>();
            string sql = "SELECT Id, Nombre, Activo FROM dbo.Empleados" +
                         (soloActivos ? " WHERE Activo = 1" : string.Empty) +
                         " ORDER BY Nombre";

            using (var conexion = new SqlConnection(ConexionConfig.Cadena))
            using (var comando = new SqlCommand(sql, conexion))
            {
                conexion.Open();
                using (SqlDataReader lector = comando.ExecuteReader())
                {
                    while (lector.Read())
                    {
                        lista.Add(new Empleado
                        {
                            Id = (int)lector["Id"],
                            Nombre = (string)lector["Nombre"],
                            Activo = (bool)lector["Activo"]
                        });
                    }
                }
            }

            return lista;
        }

        // Devuelve el Id del empleado nuevo (queda activo).
        public int Agregar(string nombre)
        {
            string limpio = Validar(nombre, 0);

            try
            {
                using (var conexion = new SqlConnection(ConexionConfig.Cadena))
                using (var comando = new SqlCommand(
                    "INSERT INTO dbo.Empleados (Nombre, Activo) VALUES (@nombre, 1); SELECT CAST(SCOPE_IDENTITY() AS int);", conexion))
                {
                    comando.Parameters.Add("@nombre", SqlDbType.NVarChar, ReglasTurno.LargoMaximoNombre).Value = limpio;
                    conexion.Open();
                    return (int)comando.ExecuteScalar();
                }
            }
            catch (SqlException ex) when (ex.Number == ErrorIndiceUnico || ex.Number == ErrorClaveUnica)
            {
                throw NombreRepetido(limpio, ex);
            }
        }

        public void Modificar(int id, string nombre)
        {
            string limpio = Validar(nombre, id);

            try
            {
                using (var conexion = new SqlConnection(ConexionConfig.Cadena))
                using (var comando = new SqlCommand("UPDATE dbo.Empleados SET Nombre = @nombre WHERE Id = @id", conexion))
                {
                    comando.Parameters.Add("@nombre", SqlDbType.NVarChar, ReglasTurno.LargoMaximoNombre).Value = limpio;
                    comando.Parameters.Add("@id", SqlDbType.Int).Value = id;
                    conexion.Open();
                    if (comando.ExecuteNonQuery() == 0)
                        throw new InvalidOperationException("El empleado ya no existe. Actualizá la lista.");
                }
            }
            catch (SqlException ex) when (ex.Number == ErrorIndiceUnico || ex.Number == ErrorClaveUnica)
            {
                throw NombreRepetido(limpio, ex);
            }
        }

        // Baja lógica (activo = false) o reactivación. No se puede dar de baja a quien está atendiendo en la caja abierta.
        public void CambiarEstado(int id, bool activo)
        {
            using (var conexion = new SqlConnection(ConexionConfig.Cadena))
            using (var comando = new SqlCommand(@"
IF @activo = 0 AND EXISTS (SELECT 1 FROM dbo.TurnosCajaEmpleados TE
                           INNER JOIN dbo.TurnosCaja T ON T.Id = TE.IdTurno
                           WHERE TE.IdEmpleado = @id AND T.FechaHoraCierre IS NULL)
    SELECT -1;
ELSE
BEGIN
    UPDATE dbo.Empleados SET Activo = @activo WHERE Id = @id;
    SELECT @@ROWCOUNT;
END", conexion))
            {
                comando.Parameters.Add("@id", SqlDbType.Int).Value = id;
                comando.Parameters.Add("@activo", SqlDbType.Bit).Value = activo;
                conexion.Open();
                int resultado = Convert.ToInt32(comando.ExecuteScalar());

                if (resultado == -1)
                    throw new InvalidOperationException(
                        "No se puede desactivar a un empleado que está atendiendo en la caja abierta. Primero cerrá la caja.");
                if (resultado == 0)
                    throw new InvalidOperationException("El empleado ya no existe. Actualizá la lista.");
            }
        }

        private string Validar(string nombre, int idPropio)
        {
            string error = ReglasTurno.ValidarNombre(nombre, Listar(false), idPropio);
            if (error != null)
                throw new InvalidOperationException(error);

            return ReglasTurno.NormalizarNombre(nombre);
        }

        private static InvalidOperationException NombreRepetido(string nombre, Exception interna)
        {
            return new InvalidOperationException("Ya existe un empleado llamado \"" + nombre + "\".", interna);
        }
    }
}
