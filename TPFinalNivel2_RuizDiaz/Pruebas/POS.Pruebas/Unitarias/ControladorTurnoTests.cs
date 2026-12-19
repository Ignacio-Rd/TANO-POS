using System;
using System.Collections.Generic;
using System.Linq;
using Dominio;
using Moq;
using Negocio_;
using NUnit.Framework;
using TPFinalNivel2_RuizDiaz.Caja;

namespace POS.Pruebas.Unitarias
{
    // Tarjeta "Turno de caja" de la pantalla principal: inicio, cambio de cajero con la caja abierta, sumar y cerrar.
    // La base se reemplaza con Moq; las preguntas al usuario, con una función que responde Sí o No.
    [TestFixture]
    [Category("Unitaria")]
    public class ControladorTurnoTests
    {
        private static readonly DateTime Inicio = new DateTime(2026, 12, 19, 8, 0, 0);
        private static readonly Empleado Ana = new Empleado { Id = 1, Nombre = "Ana" };
        private static readonly Empleado Luis = new Empleado { Id = 2, Nombre = "Luis" };
        private static readonly Empleado Marta = new Empleado { Id = 3, Nombre = "Marta" };
        private static readonly Empleado Pedro = new Empleado { Id = 4, Nombre = "Pedro" };

        private Mock<ITurnosCaja> _turnos;
        private List<string> _preguntas;
        private bool _respuesta;

        [SetUp]
        public void Preparar()
        {
            _turnos = new Mock<ITurnosCaja>(MockBehavior.Strict);
            _preguntas = new List<string>();
            _respuesta = false;
        }

        private ControladorTurno Controlador(TurnoCaja abierto)
        {
            _turnos.Setup(t => t.ObtenerTurnoAbierto()).Returns(abierto);
            var controlador = new ControladorTurno(_turnos.Object, p => { _preguntas.Add(p); return _respuesta; });
            controlador.Refrescar();
            return controlador;
        }

        private static TurnoCaja Turno(int id, params Empleado[] cajeros)
        {
            return new TurnoCaja { Id = id, FechaHoraInicio = Inicio, Cajeros = cajeros.ToList() };
        }

        private static TurnoCaja Cerrado(TurnoCaja turno)
        {
            return new TurnoCaja { Id = turno.Id, FechaHoraInicio = turno.FechaHoraInicio, FechaHoraCierre = Inicio.AddHours(6), Cajeros = turno.Cajeros };
        }

        // ---------- Inicio de turno ----------

        [Test]
        public void CajaCerrada_ElegirCajero_IniciaElTurnoSinPreguntar()
        {
            var controlador = Controlador(null);
            _turnos.Setup(t => t.IniciarTurno(Ana.Id)).Returns(Turno(10, Ana));

            ResultadoTurno r = controlador.ElegirCajero(Ana);

            Assert.That(r.Estado, Is.EqualTo(EstadoOperacionTurno.TurnoIniciado));
            Assert.That(controlador.TurnoAbierto.Id, Is.EqualTo(10));
            Assert.That(controlador.CajeroVigente, Is.EqualTo(Ana));
            Assert.That(_preguntas, Is.Empty);
            _turnos.Verify(t => t.IniciarTurno(Ana.Id), Times.Once);
        }

        [Test]
        public void ElegirSinEmpleado_SeRechazaSinTocarLaBase()
        {
            var controlador = Controlador(null);

            ResultadoTurno r = controlador.ElegirCajero(null);

            Assert.That(r.Estado, Is.EqualTo(EstadoOperacionTurno.Rechazado));
            Assert.That(r.HayQueRestaurarSeleccion, Is.True);
        }

        // ---------- Cambio de cajero con la caja abierta ----------

        [Test]
        public void CajaAbierta_ElegirOtro_PreguntaSiCerrarLaCajaDelVigente()
        {
            var controlador = Controlador(Turno(10, Ana, Luis));

            controlador.ElegirCajero(Marta);

            Assert.That(_preguntas, Has.Count.EqualTo(1));
            Assert.That(_preguntas[0], Does.Contain("Ana y Luis"));
            Assert.That(_preguntas[0], Does.Contain("Marta"));
        }

        [Test]
        public void CajaAbierta_ElegirOtro_RespondeNo_NoTocaLaBaseYRestauraAlVigente()
        {
            TurnoCaja abierto = Turno(10, Ana);
            var controlador = Controlador(abierto);
            _respuesta = false;

            ResultadoTurno r = controlador.ElegirCajero(Luis);

            Assert.That(r.Estado, Is.EqualTo(EstadoOperacionTurno.Cancelado));
            Assert.That(r.HayQueRestaurarSeleccion, Is.True);
            Assert.That(r.TurnoCerrado, Is.Null);
            Assert.That(controlador.TurnoAbierto, Is.SameAs(abierto));
            Assert.That(controlador.CajeroVigente, Is.EqualTo(Ana));
            // MockBehavior.Strict: cualquier llamada a CerrarEIniciar / CerrarTurno / IniciarTurno fallaría la prueba.
            _turnos.Verify(t => t.ObtenerTurnoAbierto(), Times.Once);
        }

        [Test]
        public void CajaAbierta_ElegirOtro_RespondeSi_CierraEIniciaYDevuelveElTurnoCerradoParaImprimir()
        {
            TurnoCaja abierto = Turno(10, Ana);
            var controlador = Controlador(abierto);
            _respuesta = true;
            _turnos.Setup(t => t.CerrarEIniciar(10, Luis.Id)).Returns(Cerrado(abierto));
            _turnos.Setup(t => t.ObtenerTurnoAbierto()).Returns(Turno(11, Luis));

            ResultadoTurno r = controlador.ElegirCajero(Luis);

            Assert.That(r.Estado, Is.EqualTo(EstadoOperacionTurno.CerradoYCambiado));
            Assert.That(r.TurnoCerrado.Id, Is.EqualTo(10));
            Assert.That(r.TurnoCerrado.FechaHoraCierre, Is.Not.Null);
            Assert.That(controlador.TurnoAbierto.Id, Is.EqualTo(11));
            Assert.That(controlador.CajeroVigente, Is.EqualTo(Luis));
            _turnos.Verify(t => t.CerrarEIniciar(10, Luis.Id), Times.Once);
        }

        [Test]
        public void CajaAbierta_ElegirAQuienYaAtiende_NoPreguntaNiTocaLaBase()
        {
            var controlador = Controlador(Turno(10, Ana, Luis));

            ResultadoTurno r = controlador.ElegirCajero(Luis);

            Assert.That(r.Estado, Is.EqualTo(EstadoOperacionTurno.SinCambios));
            Assert.That(_preguntas, Is.Empty);
        }

        // ---------- Sumar cajeros (hasta 3) ----------

        [Test]
        public void SumarCajero_ConLugar_LoAgregaSinCerrar()
        {
            var controlador = Controlador(Turno(10, Ana, Luis));
            _turnos.Setup(t => t.SumarCajero(10, Marta.Id)).Returns(Turno(10, Ana, Luis, Marta));

            ResultadoTurno r = controlador.SumarCajero(Marta);

            Assert.That(r.Estado, Is.EqualTo(EstadoOperacionTurno.CajeroSumado));
            Assert.That(controlador.TurnoAbierto.Cajeros, Has.Count.EqualTo(3));
            Assert.That(_preguntas, Is.Empty);
        }

        [Test]
        public void SumarCajero_ConTresYa_SeRechazaSinTocarLaBase()
        {
            var controlador = Controlador(Turno(10, Ana, Luis, Marta));

            ResultadoTurno r = controlador.SumarCajero(Pedro);

            Assert.That(r.Estado, Is.EqualTo(EstadoOperacionTurno.Rechazado));
            Assert.That(r.Mensaje, Does.Contain("hasta 3"));
            Assert.That(controlador.TurnoAbierto.Cajeros, Has.Count.EqualTo(3));
        }

        [Test]
        public void SumarCajero_ElQueYaEsta_SeRechaza()
        {
            var controlador = Controlador(Turno(10, Ana));

            Assert.That(controlador.SumarCajero(Ana).Estado, Is.EqualTo(EstadoOperacionTurno.Rechazado));
        }

        [Test]
        public void SumarCajero_SinCajaAbierta_SeRechaza()
        {
            var controlador = Controlador(null);

            Assert.That(controlador.SumarCajero(Ana).Estado, Is.EqualTo(EstadoOperacionTurno.Rechazado));
        }

        // ---------- Cerrar caja ----------

        [Test]
        public void CerrarCaja_SinCajaAbierta_SeRechaza()
        {
            var controlador = Controlador(null);

            Assert.That(controlador.CerrarCaja().Estado, Is.EqualTo(EstadoOperacionTurno.Rechazado));
            Assert.That(_preguntas, Is.Empty);
        }

        [Test]
        public void CerrarCaja_RespondeNo_NoCierra()
        {
            TurnoCaja abierto = Turno(10, Ana);
            var controlador = Controlador(abierto);
            _respuesta = false;

            ResultadoTurno r = controlador.CerrarCaja();

            Assert.That(r.Estado, Is.EqualTo(EstadoOperacionTurno.Cancelado));
            Assert.That(controlador.TurnoAbierto, Is.SameAs(abierto));
            Assert.That(_preguntas.Single(), Does.Contain("Ana"));
        }

        [Test]
        public void CerrarCaja_RespondeSi_CierraYDevuelveElTurnoParaImprimir()
        {
            TurnoCaja abierto = Turno(10, Ana, Luis);
            var controlador = Controlador(abierto);
            _respuesta = true;
            _turnos.Setup(t => t.CerrarTurno(10)).Returns(Cerrado(abierto));

            ResultadoTurno r = controlador.CerrarCaja();

            Assert.That(r.Estado, Is.EqualTo(EstadoOperacionTurno.CajaCerrada));
            Assert.That(r.TurnoCerrado.FechaHoraCierre, Is.EqualTo(Inicio.AddHours(6)));
            Assert.That(r.TurnoCerrado.NombresCajeros, Is.EqualTo("Ana y Luis"));
            Assert.That(controlador.TurnoAbierto, Is.Null);
            Assert.That(controlador.CajeroVigente, Is.Null);
            _turnos.Verify(t => t.CerrarTurno(10), Times.Once);
        }
    }
}
