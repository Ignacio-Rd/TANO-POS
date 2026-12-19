using System;
using Dominio;
using Negocio_;
using Negocio_.Calculos;

namespace TPFinalNivel2_RuizDiaz.Caja
{
    public enum EstadoOperacionTurno
    {
        TurnoIniciado,      // no había caja abierta: se abrió con el empleado elegido
        CajeroSumado,       // se agregó un cajero al turno abierto
        CerradoYCambiado,   // se cerró la caja del cajero vigente y se abrió otra con el elegido
        CajaCerrada,        // "Cerrar caja"
        SinCambios,         // el elegido ya estaba atendiendo: no hay nada que hacer
        Cancelado,          // el usuario respondió "No": la pantalla vuelve al cajero vigente, la base no se tocó
        Rechazado           // no se puede (sin caja abierta, cuarto cajero, repetido...): Mensaje dice por qué
    }

    public class ResultadoTurno
    {
        public EstadoOperacionTurno Estado { get; set; }
        public string Mensaje { get; set; }

        // El turno que se cerró en esta operación (para imprimir su informe), si hubo cierre.
        public TurnoCaja TurnoCerrado { get; set; }

        // true si la pantalla tiene que volver a mostrar al cajero vigente en el desplegable.
        public bool HayQueRestaurarSeleccion
        {
            get { return Estado == EstadoOperacionTurno.Cancelado || Estado == EstadoOperacionTurno.Rechazado; }
        }
    }

    // Lógica de la tarjeta "Turno de caja" de la pantalla principal, sin controles de Windows (se prueba con Moq):
    // qué pasa al elegir un cajero, al sumar uno y al cerrar la caja. Las preguntas al usuario llegan por 'confirmar',
    // que devuelve true si respondió "Sí". No imprime: devuelve el turno cerrado y la pantalla manda el informe.
    public class ControladorTurno
    {
        private readonly ITurnosCaja _turnos;
        private readonly Func<string, bool> _confirmar;

        public ControladorTurno(ITurnosCaja turnos, Func<string, bool> confirmar)
        {
            if (turnos == null) throw new ArgumentNullException(nameof(turnos));
            if (confirmar == null) throw new ArgumentNullException(nameof(confirmar));

            _turnos = turnos;
            _confirmar = confirmar;
        }

        // El turno abierto según la última consulta (null = caja cerrada).
        public TurnoCaja TurnoAbierto { get; private set; }

        // El cajero que muestra el desplegable: el primero que abrió el turno.
        public Empleado CajeroVigente
        {
            get { return TurnoAbierto != null && TurnoAbierto.Cajeros.Count > 0 ? TurnoAbierto.Cajeros[0] : null; }
        }

        public TurnoCaja Refrescar()
        {
            TurnoAbierto = _turnos.ObtenerTurnoAbierto();
            return TurnoAbierto;
        }

        // El usuario eligió y confirmó un empleado en el desplegable.
        public ResultadoTurno ElegirCajero(Empleado empleado)
        {
            if (empleado == null)
                return Rechazo("Elegí un empleado de la lista.");

            switch (ReglasTurno.DecidirAlElegir(TurnoAbierto, empleado.Id))
            {
                case AccionAlElegirCajero.YaEstaEnElTurno:
                    return new ResultadoTurno { Estado = EstadoOperacionTurno.SinCambios };

                case AccionAlElegirCajero.IniciarTurno:
                    TurnoAbierto = _turnos.IniciarTurno(empleado.Id);
                    return new ResultadoTurno { Estado = EstadoOperacionTurno.TurnoIniciado };

                default:
                    string pregunta = "La caja está abierta con " + TurnoAbierto.NombresCajeros + "." + Environment.NewLine + Environment.NewLine +
                                      "¿Querés cerrar la caja de " + TurnoAbierto.NombresCajeros + " para que atienda " + empleado.Nombre + "?" +
                                      Environment.NewLine + Environment.NewLine +
                                      "Se imprime el informe de fondos del turno y empieza un turno nuevo.";
                    if (!_confirmar(pregunta))
                        return new ResultadoTurno { Estado = EstadoOperacionTurno.Cancelado };

                    TurnoCaja cerrado = _turnos.CerrarEIniciar(TurnoAbierto.Id, empleado.Id);
                    Refrescar();
                    return new ResultadoTurno { Estado = EstadoOperacionTurno.CerradoYCambiado, TurnoCerrado = cerrado };
            }
        }

        // "+ Sumar al turno": otro cajero atiende en el mismo turno, sin cerrar la caja (hasta 3).
        public ResultadoTurno SumarCajero(Empleado empleado)
        {
            string error = ReglasTurno.ValidarSumarCajero(TurnoAbierto, empleado);
            if (error != null)
                return Rechazo(error);

            TurnoAbierto = _turnos.SumarCajero(TurnoAbierto.Id, empleado.Id);
            return new ResultadoTurno { Estado = EstadoOperacionTurno.CajeroSumado };
        }

        // "Cerrar caja": pide confirmación y registra la hora de cierre.
        public ResultadoTurno CerrarCaja()
        {
            if (TurnoAbierto == null)
                return Rechazo("No hay una caja abierta.");

            string pregunta = "¿Cerrar la caja de " + TurnoAbierto.NombresCajeros + "?" + Environment.NewLine + Environment.NewLine +
                              "Turno iniciado el " + TurnoAbierto.FechaHoraInicio.ToString("dd/MM/yyyy 'a las' HH:mm") + ". " +
                              "Se imprime el informe de fondos del turno.";
            if (!_confirmar(pregunta))
                return new ResultadoTurno { Estado = EstadoOperacionTurno.Cancelado };

            TurnoCaja cerrado = _turnos.CerrarTurno(TurnoAbierto.Id);
            TurnoAbierto = null;
            return new ResultadoTurno { Estado = EstadoOperacionTurno.CajaCerrada, TurnoCerrado = cerrado };
        }

        private static ResultadoTurno Rechazo(string mensaje)
        {
            return new ResultadoTurno { Estado = EstadoOperacionTurno.Rechazado, Mensaje = mensaje };
        }
    }
}
