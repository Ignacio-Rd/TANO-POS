using Dominio;

namespace Negocio_
{
    // Operaciones de turnos de caja que usa la pantalla principal (TurnoCajaNegocio las hace contra la base;
    // las pruebas unitarias las reemplazan con Moq).
    public interface ITurnosCaja
    {
        TurnoCaja ObtenerTurnoAbierto();
        TurnoCaja IniciarTurno(int idEmpleado);
        TurnoCaja SumarCajero(int idTurno, int idEmpleado);
        TurnoCaja CerrarTurno(int idTurno);
        TurnoCaja CerrarEIniciar(int idTurnoActual, int idEmpleadoNuevo);
    }
}
