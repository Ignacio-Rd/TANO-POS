using System;
using System.Collections.Generic;
using System.Linq;
using Dominio;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // Igual que en el programa: SIN TransactionScope de afuera, así TurnoCajaNegocio usa su propia transacción local
    // (lo que pasa en la caja real). Lo que se crea se borra al final y los turnos que estaban abiertos se reabren.
    [TestFixture]
    [Category("Integracion")]
    public class TurnoCajaTransaccionRealIntegracionTests : BaseConexion
    {
        private readonly List<int> _empleados = new List<int>();
        private List<int> _abiertosAntes;

        [SetUp]
        public void CerrarLosAbiertos()
        {
            _abiertosAntes = new List<int>();
            int id;
            while ((id = Escalar<int>("SELECT TOP 1 Id FROM TurnosCaja WHERE FechaHoraCierre IS NULL")) != 0)
            {
                _abiertosAntes.Add(id);
                Ejecutar("UPDATE TurnosCaja SET FechaHoraCierre = FechaHoraInicio WHERE Id = @id", P("@id", id));
            }
        }

        [TearDown]
        public void Limpiar()
        {
            foreach (int empleado in _empleados)
            {
                Ejecutar("DELETE FROM TurnosCaja WHERE Id IN (SELECT IdTurno FROM TurnosCajaEmpleados WHERE IdEmpleado = @e)", P("@e", empleado));
                Ejecutar("DELETE FROM Empleados WHERE Id = @e", P("@e", empleado));
            }
            _empleados.Clear();

            foreach (int id in _abiertosAntes)
                Ejecutar("UPDATE TurnosCaja SET FechaHoraCierre = NULL WHERE Id = @id", P("@id", id));
        }

        private int CrearEmpleado(bool activo = true)
        {
            int id = Insertar("INSERT INTO Empleados (Nombre, Activo) VALUES (@n, @a)",
                              P("@n", "Cajero real " + Guid.NewGuid().ToString("N").Substring(0, 10)), P("@a", activo));
            _empleados.Add(id);
            return id;
        }

        [Test]
        public void InicioSumaYCierre_QuedanGuardados()
        {
            var negocio = new TurnoCajaNegocio();
            int ana = CrearEmpleado(), luis = CrearEmpleado();

            TurnoCaja turno = negocio.IniciarTurno(ana);
            negocio.SumarCajero(turno.Id, luis);
            negocio.CerrarTurno(turno.Id);

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM TurnosCajaEmpleados WHERE IdTurno = @t", P("@t", turno.Id)), Is.EqualTo(2));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM TurnosCaja WHERE Id = @t AND FechaHoraCierre IS NOT NULL", P("@t", turno.Id)), Is.EqualTo(1));
        }

        [Test]
        public void CerrarEIniciar_QueFalla_NoDejaLaCajaCerradaASolas()
        {
            var negocio = new TurnoCajaNegocio();
            TurnoCaja turno = negocio.IniciarTurno(CrearEmpleado());

            Assert.Throws<InvalidOperationException>(() => negocio.CerrarEIniciar(turno.Id, CrearEmpleado(activo: false)));

            Assert.That(negocio.ObtenerTurnoAbierto().Id, Is.EqualTo(turno.Id));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM TurnosCaja WHERE FechaHoraCierre IS NULL"), Is.EqualTo(1));
        }

        [Test]
        public void ElCuartoCajero_SeRechazaTambienConTransaccionLocal()
        {
            var negocio = new TurnoCajaNegocio();
            TurnoCaja turno = negocio.IniciarTurno(CrearEmpleado());
            negocio.SumarCajero(turno.Id, CrearEmpleado());
            negocio.SumarCajero(turno.Id, CrearEmpleado());

            Assert.Throws<InvalidOperationException>(() => negocio.SumarCajero(turno.Id, CrearEmpleado()));
            Assert.That(negocio.ObtenerTurno(turno.Id).Cajeros, Has.Count.EqualTo(3));
        }
    }
}
