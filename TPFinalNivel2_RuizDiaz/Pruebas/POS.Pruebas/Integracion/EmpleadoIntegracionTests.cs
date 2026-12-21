using System;
using System.Collections.Generic;
using System.Linq;
using Dominio;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // ABM de empleados contra SQL Server: alta normalizada, sin nombres repetidos, orden alfabético y baja lógica.
    [TestFixture]
    [Category("Integracion")]
    public class EmpleadoIntegracionTests : BaseIntegracion
    {
        private EmpleadoNegocio _negocio;
        private string _sufijo;

        [SetUp]
        public void Preparar()
        {
            _negocio = new EmpleadoNegocio();
            _sufijo = Guid.NewGuid().ToString("N").Substring(0, 8);
        }

        private string Nombre(string nombre) { return nombre + " " + _sufijo; }

        private List<Empleado> Mios(bool soloActivos)
        {
            return _negocio.Listar(soloActivos).Where(e => e.Nombre.EndsWith(_sufijo)).ToList();
        }

        [Test]
        public void Agregar_QuedaActivoYConElNombreSinEspaciosDeMas()
        {
            int id = _negocio.Agregar("   Ana    María " + _sufijo + "  ");

            Empleado ana = Mios(true).Single();
            Assert.That(ana.Id, Is.EqualTo(id));
            Assert.That(ana.Nombre, Is.EqualTo("Ana María " + _sufijo));
            Assert.That(ana.Activo, Is.True);
        }

        [Test]
        public void Listar_OrdenaPorNombre()
        {
            _negocio.Agregar(Nombre("Zulema"));
            _negocio.Agregar(Nombre("ana"));
            _negocio.Agregar(Nombre("Marcos"));

            Assert.That(Mios(true).Select(e => e.Nombre.Split(' ')[0]), Is.EqualTo(new[] { "ana", "Marcos", "Zulema" }));
        }

        [Test]
        public void Agregar_NombreVacio_SeRechaza()
        {
            Assert.Throws<InvalidOperationException>(() => _negocio.Agregar("   "));
        }

        [Test]
        public void Agregar_NombreRepetidoConOtrasMayusculas_SeRechaza()
        {
            _negocio.Agregar(Nombre("Luis"));

            Assert.Throws<InvalidOperationException>(() => _negocio.Agregar(Nombre("LUIS")));
            Assert.That(Mios(false), Has.Count.EqualTo(1));
        }

        [Test]
        public void Modificar_AlNombreDeOtro_SeRechaza_ConSuPropioNombreSePuede()
        {
            int ana = _negocio.Agregar(Nombre("Ana"));
            _negocio.Agregar(Nombre("Luis"));

            Assert.Throws<InvalidOperationException>(() => _negocio.Modificar(ana, Nombre("luis")));
            _negocio.Modificar(ana, Nombre("ANA"));

            Assert.That(Mios(true).Single(e => e.Id == ana).Nombre, Is.EqualTo(Nombre("ANA")));
        }

        [Test]
        public void Desactivar_DejaDeAparecerEnLaCajaPeroNoSeBorra()
        {
            int ana = _negocio.Agregar(Nombre("Ana"));

            _negocio.CambiarEstado(ana, false);

            Assert.That(Mios(true), Is.Empty);
            Assert.That(Mios(false).Single().Activo, Is.False);

            _negocio.CambiarEstado(ana, true);
            Assert.That(Mios(true).Single().Id, Is.EqualTo(ana));
        }

        [Test]
        public void Desactivar_AQuienAtiendeEnLaCajaAbierta_SeRechaza()
        {
            Ejecutar("UPDATE TurnosCaja SET FechaHoraCierre = FechaHoraInicio WHERE FechaHoraCierre IS NULL");
            int ana = _negocio.Agregar(Nombre("Ana"));
            new TurnoCajaNegocio().IniciarTurno(ana);

            Assert.Throws<InvalidOperationException>(() => _negocio.CambiarEstado(ana, false));
            Assert.That(Mios(true).Single().Activo, Is.True);
        }
    }
}
