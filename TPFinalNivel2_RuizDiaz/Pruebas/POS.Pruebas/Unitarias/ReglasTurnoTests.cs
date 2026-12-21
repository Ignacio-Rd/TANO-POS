using System.Collections.Generic;
using System.Linq;
using Dominio;
using Negocio_.Calculos;
using NUnit.Framework;

namespace POS.Pruebas.Unitarias
{
    // Reglas de empleados y turnos de caja (sin base de datos).
    [TestFixture]
    [Category("Unitaria")]
    public class ReglasTurnoTests
    {
        private static Empleado E(int id, string nombre) { return new Empleado { Id = id, Nombre = nombre }; }

        private static TurnoCaja TurnoCon(params Empleado[] cajeros)
        {
            return new TurnoCaja { Id = 7, FechaHoraInicio = new System.DateTime(2026, 12, 19, 8, 0, 0), Cajeros = cajeros.ToList() };
        }

        // ---------- Nombre ----------

        [TestCase("  Ana   María  ", "Ana María")]
        [TestCase("Luis", "Luis")]
        [TestCase("   ", "")]
        [TestCase(null, "")]
        public void NormalizarNombre_QuitaEspaciosDeMas(string nombre, string esperado)
        {
            Assert.That(ReglasTurno.NormalizarNombre(nombre), Is.EqualTo(esperado));
        }

        [TestCase("")]
        [TestCase("    ")]
        [TestCase(null)]
        public void ValidarNombre_VacioNoSePermite(string nombre)
        {
            Assert.That(ReglasTurno.ValidarNombre(nombre, new List<Empleado>(), 0), Is.Not.Null);
        }

        [Test]
        public void ValidarNombre_MasLargoQueElMaximo_NoSePermite()
        {
            string largo = new string('a', ReglasTurno.LargoMaximoNombre + 1);
            Assert.That(ReglasTurno.ValidarNombre(largo, new List<Empleado>(), 0), Is.Not.Null);
        }

        [TestCase("ana")]
        [TestCase("ANA")]
        [TestCase("  Ana ")]
        public void ValidarNombre_RepetidoSinImportarMayusculasNiEspacios_NoSePermite(string nombre)
        {
            var existentes = new List<Empleado> { E(1, "Ana"), E(2, "Luis") };
            Assert.That(ReglasTurno.ValidarNombre(nombre, existentes, 0), Does.Contain("Ya existe"));
        }

        [Test]
        public void ValidarNombre_ElMismoEmpleadoPuedeConservarOCorregirSuNombre()
        {
            var existentes = new List<Empleado> { E(1, "Ana"), E(2, "Luis") };
            Assert.That(ReglasTurno.ValidarNombre("ANA", existentes, 1), Is.Null);
        }

        [Test]
        public void ValidarNombre_NombreNuevo_EsValido()
        {
            Assert.That(ReglasTurno.ValidarNombre("Marta", new List<Empleado> { E(1, "Ana") }, 0), Is.Null);
        }

        // ---------- Elegir cajero ----------

        [Test]
        public void SinCajaAbierta_ElegirUnCajero_IniciaElTurno()
        {
            Assert.That(ReglasTurno.DecidirAlElegir(null, 1), Is.EqualTo(AccionAlElegirCajero.IniciarTurno));
        }

        [Test]
        public void ConCajaAbierta_ElegirOtroCajero_HayQueCerrarAntes()
        {
            Assert.That(ReglasTurno.DecidirAlElegir(TurnoCon(E(1, "Ana")), 2), Is.EqualTo(AccionAlElegirCajero.CerrarYCambiar));
        }

        [Test]
        public void ConCajaAbierta_ElegirAQuienYaAtiende_NoCambiaNada()
        {
            var turno = TurnoCon(E(1, "Ana"), E(2, "Luis"));
            Assert.That(ReglasTurno.DecidirAlElegir(turno, 2), Is.EqualTo(AccionAlElegirCajero.YaEstaEnElTurno));
        }

        [Test]
        public void TurnoCerrado_SeTrataComoCajaCerrada()
        {
            var turno = TurnoCon(E(1, "Ana"));
            turno.FechaHoraCierre = turno.FechaHoraInicio.AddHours(4);
            Assert.That(ReglasTurno.DecidirAlElegir(turno, 2), Is.EqualTo(AccionAlElegirCajero.IniciarTurno));
        }

        // ---------- Hasta 3 cajeros ----------

        [Test]
        public void SumarCajero_HastaTresSePuede()
        {
            Assert.That(ReglasTurno.ValidarSumarCajero(TurnoCon(E(1, "Ana")), E(2, "Luis")), Is.Null);
            Assert.That(ReglasTurno.ValidarSumarCajero(TurnoCon(E(1, "Ana"), E(2, "Luis")), E(3, "Marta")), Is.Null);
        }

        [Test]
        public void SumarCajero_ElCuartoSeRechaza()
        {
            var turno = TurnoCon(E(1, "Ana"), E(2, "Luis"), E(3, "Marta"));
            Assert.That(ReglasTurno.ValidarSumarCajero(turno, E(4, "Pedro")), Does.Contain("hasta 3"));
        }

        [Test]
        public void SumarCajero_ElMismoDosVecesSeRechaza()
        {
            Assert.That(ReglasTurno.ValidarSumarCajero(TurnoCon(E(1, "Ana")), E(1, "Ana")), Does.Contain("ya está"));
        }

        [Test]
        public void SumarCajero_SinCajaAbiertaSeRechaza()
        {
            Assert.That(ReglasTurno.ValidarSumarCajero(null, E(1, "Ana")), Is.Not.Null);
        }

        [TestCase(0, true)]
        [TestCase(2, true)]
        [TestCase(3, false)]
        [TestCase(5, false)]
        public void ValidarCantidad_ElMaximoEsTres(int actuales, bool entraOtro)
        {
            Assert.That(ReglasTurno.ValidarCantidad(actuales) == null, Is.EqualTo(entraOtro));
        }

        // ---------- Nombres para el informe ----------

        [Test]
        public void NombresCajeros_SeUnenConComasEY()
        {
            Assert.That(TurnoCon(E(1, "Ana")).NombresCajeros, Is.EqualTo("Ana"));
            Assert.That(TurnoCon(E(1, "Ana"), E(2, "Luis")).NombresCajeros, Is.EqualTo("Ana y Luis"));
            Assert.That(TurnoCon(E(1, "Ana"), E(2, "Luis"), E(3, "Marta")).NombresCajeros, Is.EqualTo("Ana, Luis y Marta"));
            Assert.That(TurnoCon().NombresCajeros, Is.EqualTo(string.Empty));
        }
    }
}
