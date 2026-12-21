using System;
using System.Data;
using System.Data.SqlClient;
using Dominio;
using Negocio_.Calculos;
using Negocios;

namespace Negocio_
{
    // Turnos de caja: inicio (al confirmar el primer cajero), cajeros que se suman (hasta 3) y cierre ("Cerrar caja").
    // Las fechas las pone SQL Server (GETDATE()), así todas las cajas usan el mismo reloj que las ventas.
    //
    // Cada operación corre en una transacción y bloquea con UPDLOCK/HOLDLOCK lo que revisa: aunque dos cajas confirmen
    // a la vez, nunca quedan dos turnos abiertos ni un cuarto cajero en el mismo turno.
    // Los errores de regla se lanzan como InvalidOperationException con un mensaje para mostrar tal cual.
    public class TurnoCajaNegocio : ITurnosCaja
    {
        // El turno abierto (con sus cajeros en el orden en que entraron), o null si la caja está cerrada.
        public TurnoCaja ObtenerTurnoAbierto()
        {
            using (var conexion = new SqlConnection(ConexionConfig.Cadena))
            {
                conexion.Open();
                int? id = IdTurnoAbierto(conexion, null, false);
                return id.HasValue ? LeerTurno(conexion, null, id.Value) : null;
            }
        }

        public TurnoCaja ObtenerTurno(int idTurno)
        {
            using (var conexion = new SqlConnection(ConexionConfig.Cadena))
            {
                conexion.Open();
                return LeerTurno(conexion, null, idTurno);
            }
        }

        // Abre la caja con este empleado (FechaHoraInicio = GETDATE()). Falla si ya hay un turno abierto.
        public TurnoCaja IniciarTurno(int idEmpleado)
        {
            return EnTransaccion((conexion, tx) =>
            {
                if (IdTurnoAbierto(conexion, tx, true).HasValue)
                    throw new InvalidOperationException("Ya hay una caja abierta. Cerrala antes de iniciar otro turno.");

                int idTurno = CrearTurno(conexion, tx, null, idEmpleado);
                return LeerTurno(conexion, tx, idTurno);
            });
        }

        // Suma un cajero al turno abierto, sin cerrarlo (máximo 3, sin repetir).
        public TurnoCaja SumarCajero(int idTurno, int idEmpleado)
        {
            return EnTransaccion((conexion, tx) =>
            {
                int? abierto = IdTurnoAbierto(conexion, tx, true);
                if (abierto != idTurno)
                    throw new InvalidOperationException("Ese turno ya no está abierto. Actualizá la pantalla.");

                VerificarEmpleadoActivo(conexion, tx, idEmpleado);

                TurnoCaja turno = LeerTurno(conexion, tx, idTurno);
                Empleado empleado = new Empleado { Id = idEmpleado, Nombre = NombreEmpleado(conexion, tx, idEmpleado) };
                string error = ReglasTurno.ValidarSumarCajero(turno, empleado);
                if (error != null)
                    throw new InvalidOperationException(error);

                AgregarCajero(conexion, tx, idTurno, idEmpleado);
                return LeerTurno(conexion, tx, idTurno);
            });
        }

        // "Cerrar caja": FechaHoraCierre = GETDATE(). Devuelve el turno cerrado (con inicio, cierre y cajeros) para el informe.
        public TurnoCaja CerrarTurno(int idTurno)
        {
            return EnTransaccion((conexion, tx) =>
            {
                Cerrar(conexion, tx, idTurno);
                return LeerTurno(conexion, tx, idTurno);
            });
        }

        // Cambio de cajero con la caja abierta: cierra el turno vigente y abre otro con el empleado nuevo, todo junto.
        // El nuevo turno empieza en el instante siguiente al cierre (el próximo valor de DATETIME, 3 ms después): no queda
        // ningún momento sin turno y una venta nunca cae en los dos informes (el rango del informe incluye los extremos).
        // Devuelve el turno cerrado; el nuevo se consulta con ObtenerTurnoAbierto.
        public TurnoCaja CerrarEIniciar(int idTurnoActual, int idEmpleadoNuevo)
        {
            return EnTransaccion((conexion, tx) =>
            {
                VerificarEmpleadoActivo(conexion, tx, idEmpleadoNuevo);   // antes de cerrar: si no puede, no se toca nada
                DateTime cierre = Cerrar(conexion, tx, idTurnoActual);
                CrearTurno(conexion, tx, cierre, idEmpleadoNuevo);
                return LeerTurno(conexion, tx, idTurnoActual);
            });
        }

        // ---------- Piezas ----------

        // Si ya hay una transacción de System.Transactions (un TransactionScope de quien llama, como las pruebas con rollback),
        // la conexión se suma a esa y no se abre otra local: si no, lo hecho acá quedaría fuera de la transacción de afuera.
        private static T EnTransaccion<T>(Func<SqlConnection, SqlTransaction, T> operacion)
        {
            using (var conexion = new SqlConnection(ConexionConfig.Cadena))
            {
                conexion.Open();
                if (System.Transactions.Transaction.Current != null)
                    return operacion(conexion, null);

                using (SqlTransaction tx = conexion.BeginTransaction())
                {
                    T resultado = operacion(conexion, tx);
                    tx.Commit();
                    return resultado;
                }
            }
        }

        private static SqlCommand Comando(SqlConnection conexion, SqlTransaction tx, string sql)
        {
            return new SqlCommand(sql, conexion, tx);
        }

        // bloquear = true: además deja tomada la "caja" hasta el fin de la transacción (nadie más abre ni cierra mientras tanto).
        private static int? IdTurnoAbierto(SqlConnection conexion, SqlTransaction tx, bool bloquear)
        {
            string sql = "SELECT TOP 1 Id FROM dbo.TurnosCaja" + (bloquear ? " WITH (UPDLOCK, HOLDLOCK)" : string.Empty) +
                         " WHERE FechaHoraCierre IS NULL ORDER BY Id DESC";
            using (SqlCommand cmd = Comando(conexion, tx, sql))
            {
                object id = cmd.ExecuteScalar();
                return id == null || id == DBNull.Value ? (int?)null : (int)id;
            }
        }

        // inicio = null: GETDATE(). Si no, el instante siguiente a ese (para encadenar con el turno que se cerró).
        private static int CrearTurno(SqlConnection conexion, SqlTransaction tx, DateTime? cierreAnterior, int idEmpleado)
        {
            VerificarEmpleadoActivo(conexion, tx, idEmpleado);

            int idTurno;
            using (SqlCommand cmd = Comando(conexion, tx, @"
INSERT INTO dbo.TurnosCaja (FechaHoraInicio)
VALUES (CASE WHEN @cierreAnterior IS NULL THEN GETDATE() ELSE DATEADD(MILLISECOND, 3, @cierreAnterior) END);
SELECT CAST(SCOPE_IDENTITY() AS int);"))
            {
                cmd.Parameters.Add("@cierreAnterior", SqlDbType.DateTime).Value = (object)cierreAnterior ?? DBNull.Value;
                idTurno = (int)cmd.ExecuteScalar();
            }

            AgregarCajero(conexion, tx, idTurno, idEmpleado);
            return idTurno;
        }

        private static void AgregarCajero(SqlConnection conexion, SqlTransaction tx, int idTurno, int idEmpleado)
        {
            using (SqlCommand cmd = Comando(conexion, tx,
                "INSERT INTO dbo.TurnosCajaEmpleados (IdTurno, IdEmpleado) VALUES (@turno, @empleado)"))
            {
                cmd.Parameters.Add("@turno", SqlDbType.Int).Value = idTurno;
                cmd.Parameters.Add("@empleado", SqlDbType.Int).Value = idEmpleado;
                cmd.ExecuteNonQuery();
            }
        }

        // Devuelve la hora de cierre que quedó grabada.
        private static DateTime Cerrar(SqlConnection conexion, SqlTransaction tx, int idTurno)
        {
            using (SqlCommand cmd = Comando(conexion, tx, @"
UPDATE dbo.TurnosCaja SET FechaHoraCierre = GETDATE()
OUTPUT inserted.FechaHoraCierre
WHERE Id = @id AND FechaHoraCierre IS NULL"))
            {
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = idTurno;
                object cierre = cmd.ExecuteScalar();
                if (cierre == null || cierre == DBNull.Value)
                    throw new InvalidOperationException("La caja ya estaba cerrada (puede que la hayan cerrado desde otra computadora).");

                return (DateTime)cierre;
            }
        }

        private static void VerificarEmpleadoActivo(SqlConnection conexion, SqlTransaction tx, int idEmpleado)
        {
            using (SqlCommand cmd = Comando(conexion, tx, "SELECT Activo FROM dbo.Empleados WHERE Id = @id"))
            {
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = idEmpleado;
                object activo = cmd.ExecuteScalar();
                if (activo == null || activo == DBNull.Value)
                    throw new InvalidOperationException("El empleado elegido ya no existe. Actualizá la lista.");
                if (!(bool)activo)
                    throw new InvalidOperationException("El empleado elegido está desactivado.");
            }
        }

        private static string NombreEmpleado(SqlConnection conexion, SqlTransaction tx, int idEmpleado)
        {
            using (SqlCommand cmd = Comando(conexion, tx, "SELECT Nombre FROM dbo.Empleados WHERE Id = @id"))
            {
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = idEmpleado;
                return cmd.ExecuteScalar() as string;
            }
        }

        private static TurnoCaja LeerTurno(SqlConnection conexion, SqlTransaction tx, int idTurno)
        {
            TurnoCaja turno = null;

            using (SqlCommand cmd = Comando(conexion, tx,
                "SELECT Id, FechaHoraInicio, FechaHoraCierre FROM dbo.TurnosCaja WHERE Id = @id"))
            {
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = idTurno;
                using (SqlDataReader lector = cmd.ExecuteReader())
                {
                    if (lector.Read())
                    {
                        turno = new TurnoCaja
                        {
                            Id = (int)lector["Id"],
                            FechaHoraInicio = (DateTime)lector["FechaHoraInicio"],
                            FechaHoraCierre = lector["FechaHoraCierre"] == DBNull.Value ? (DateTime?)null : (DateTime)lector["FechaHoraCierre"]
                        };
                    }
                }
            }

            if (turno == null)
                return null;

            using (SqlCommand cmd = Comando(conexion, tx, @"
SELECT E.Id, E.Nombre, E.Activo
FROM dbo.TurnosCajaEmpleados TE
INNER JOIN dbo.Empleados E ON E.Id = TE.IdEmpleado
WHERE TE.IdTurno = @id
ORDER BY TE.FechaHoraIngreso, E.Nombre"))
            {
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = idTurno;
                using (SqlDataReader lector = cmd.ExecuteReader())
                {
                    while (lector.Read())
                    {
                        turno.Cajeros.Add(new Empleado
                        {
                            Id = (int)lector["Id"],
                            Nombre = (string)lector["Nombre"],
                            Activo = (bool)lector["Activo"]
                        });
                    }
                }
            }

            return turno;
        }
    }
}
