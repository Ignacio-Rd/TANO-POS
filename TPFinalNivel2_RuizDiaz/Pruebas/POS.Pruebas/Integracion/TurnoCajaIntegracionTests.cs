using System;
using System.Linq;
using Dominio;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // Turnos de caja contra SQL Server: inicio y cierre con la hora de la base, hasta 3 cajeros, un solo turno abierto,
    // cambio de cajero encadenado y el informe filtrado por la franja EXACTA del turno (con pagos mixtos).
    [TestFixture]
    [Category("Integracion")]
    public class TurnoCajaIntegracionTests : BaseIntegracion
    {
        private TurnoCajaNegocio _negocio;

        [SetUp]
        public void SinTurnoAbierto()
        {
            _negocio = new TurnoCajaNegocio();
            // Dentro de la transacción de la prueba: al terminar se deshace.
            Ejecutar("UPDATE TurnosCaja SET FechaHoraCierre = FechaHoraInicio WHERE FechaHoraCierre IS NULL");
        }

        private static int CrearEmpleado(bool activo = true)
        {
            return Insertar("INSERT INTO Empleados (Nombre, Activo) VALUES (@n, @a)",
                            P("@n", "Cajero prueba " + Guid.NewGuid().ToString("N").Substring(0, 10)), P("@a", activo));
        }

        private static DateTime AhoraEnLaBase()
        {
            return Escalar<DateTime>("SELECT GETDATE()");
        }

        private static int TurnosAbiertos()
        {
            return Escalar<int>("SELECT COUNT(*) FROM TurnosCaja WHERE FechaHoraCierre IS NULL");
        }

        // ---------- Inicio ----------

        [Test]
        public void IniciarTurno_RegistraLaHoraDeInicioYElCajero()
        {
            int ana = CrearEmpleado();
            DateTime antes = AhoraEnLaBase();

            TurnoCaja turno = _negocio.IniciarTurno(ana);

            Assert.That(turno.Abierto, Is.True);
            Assert.That(turno.FechaHoraInicio, Is.InRange(antes.AddSeconds(-1), AhoraEnLaBase().AddSeconds(1)));
            Assert.That(turno.Cajeros.Select(c => c.Id), Is.EqualTo(new[] { ana }));
            Assert.That(_negocio.ObtenerTurnoAbierto().Id, Is.EqualTo(turno.Id));
        }

        [Test]
        public void IniciarTurno_ConOtroAbierto_SeRechazaYQuedaUnoSolo()
        {
            _negocio.IniciarTurno(CrearEmpleado());

            Assert.Throws<InvalidOperationException>(() => _negocio.IniciarTurno(CrearEmpleado()));
            Assert.That(TurnosAbiertos(), Is.EqualTo(1));
        }

        [Test]
        public void IniciarTurno_ConEmpleadoInactivo_SeRechaza()
        {
            Assert.Throws<InvalidOperationException>(() => _negocio.IniciarTurno(CrearEmpleado(activo: false)));
            Assert.That(TurnosAbiertos(), Is.EqualTo(0));
        }

        // ---------- Hasta 3 cajeros ----------

        [Test]
        public void SumarCajeros_HastaTres_ElCuartoSeRechaza()
        {
            TurnoCaja turno = _negocio.IniciarTurno(CrearEmpleado());
            _negocio.SumarCajero(turno.Id, CrearEmpleado());
            TurnoCaja conTres = _negocio.SumarCajero(turno.Id, CrearEmpleado());

            Assert.That(conTres.Cajeros, Has.Count.EqualTo(3));
            var ex = Assert.Throws<InvalidOperationException>(() => _negocio.SumarCajero(turno.Id, CrearEmpleado()));
            Assert.That(ex.Message, Does.Contain("hasta 3"));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM TurnosCajaEmpleados WHERE IdTurno = @t", P("@t", turno.Id)), Is.EqualTo(3));
        }

        [Test]
        public void SumarCajero_ElMismoDosVeces_SeRechaza()
        {
            int ana = CrearEmpleado();
            TurnoCaja turno = _negocio.IniciarTurno(ana);

            Assert.Throws<InvalidOperationException>(() => _negocio.SumarCajero(turno.Id, ana));
            Assert.That(_negocio.ObtenerTurno(turno.Id).Cajeros, Has.Count.EqualTo(1));
        }

        [Test]
        public void SumarCajero_AUnTurnoCerrado_SeRechaza()
        {
            TurnoCaja turno = _negocio.IniciarTurno(CrearEmpleado());
            _negocio.CerrarTurno(turno.Id);

            Assert.Throws<InvalidOperationException>(() => _negocio.SumarCajero(turno.Id, CrearEmpleado()));
        }

        // ---------- Cierre ----------

        [Test]
        public void CerrarTurno_RegistraLaHoraDeCierreYLaCajaQuedaCerrada()
        {
            TurnoCaja turno = _negocio.IniciarTurno(CrearEmpleado());

            TurnoCaja cerrado = _negocio.CerrarTurno(turno.Id);

            Assert.That(cerrado.FechaHoraCierre, Is.Not.Null);
            Assert.That(cerrado.FechaHoraCierre.Value, Is.GreaterThanOrEqualTo(cerrado.FechaHoraInicio));
            Assert.That(cerrado.Cajeros, Has.Count.EqualTo(1));
            Assert.That(_negocio.ObtenerTurnoAbierto(), Is.Null);
        }

        [Test]
        public void CerrarTurno_DosVeces_LaSegundaSeRechazaYNoCambiaLaHora()
        {
            TurnoCaja turno = _negocio.IniciarTurno(CrearEmpleado());
            DateTime cierre = _negocio.CerrarTurno(turno.Id).FechaHoraCierre.Value;

            Assert.Throws<InvalidOperationException>(() => _negocio.CerrarTurno(turno.Id));
            Assert.That(_negocio.ObtenerTurno(turno.Id).FechaHoraCierre, Is.EqualTo(cierre));
        }

        // ---------- Cambio de cajero con la caja abierta ----------

        [Test]
        public void CerrarEIniciar_CierraElVigenteYAbreOtroQueEmpiezaJustoDespues()
        {
            int ana = CrearEmpleado(), luis = CrearEmpleado();
            TurnoCaja turno = _negocio.IniciarTurno(ana);

            TurnoCaja cerrado = _negocio.CerrarEIniciar(turno.Id, luis);
            TurnoCaja nuevo = _negocio.ObtenerTurnoAbierto();

            Assert.That(cerrado.Id, Is.EqualTo(turno.Id));
            Assert.That(cerrado.FechaHoraCierre, Is.Not.Null);
            Assert.That(nuevo.Id, Is.Not.EqualTo(turno.Id));
            Assert.That(nuevo.Cajeros.Select(c => c.Id), Is.EqualTo(new[] { luis }));
            Assert.That(nuevo.FechaHoraInicio, Is.GreaterThan(cerrado.FechaHoraCierre.Value));
            Assert.That((nuevo.FechaHoraInicio - cerrado.FechaHoraCierre.Value).TotalMilliseconds, Is.LessThan(10));
            Assert.That(TurnosAbiertos(), Is.EqualTo(1));
        }

        [Test]
        public void CerrarEIniciar_ConEmpleadoInactivo_NoCierraNada()
        {
            TurnoCaja turno = _negocio.IniciarTurno(CrearEmpleado());

            Assert.Throws<InvalidOperationException>(() => _negocio.CerrarEIniciar(turno.Id, CrearEmpleado(activo: false)));
            Assert.That(_negocio.ObtenerTurnoAbierto().Id, Is.EqualTo(turno.Id), "todo o nada: el turno vigente sigue abierto");
        }

        // ---------- Informe por la franja exacta del turno ----------

        private static void VentaEfectivo(DateTime fecha, decimal total)
        {
            Ejecutar("INSERT INTO Ventas (Fecha, Total, id_metodo) VALUES (@f, @t, @m)",
                     P("@f", fecha), P("@t", total), P("@m", IdMetodo("Efectivo")));
        }

        // Una venta pagada con dos medios (efectivo + débito), sin recargo.
        private static void VentaMixta(DateTime fecha, decimal efectivo, decimal debito)
        {
            int idEfectivo = IdMetodo("Efectivo"), idDebito = IdMetodo("Débito");
            int venta = Insertar("INSERT INTO Ventas (Fecha, Total, id_metodo) VALUES (@f, @t, @m)",
                                 P("@f", fecha), P("@t", efectivo + debito), P("@m", efectivo >= debito ? idEfectivo : idDebito));
            Ejecutar("INSERT INTO PagosVenta (IdVenta, Orden, id_metodo, MontoBase, Porcentaje, Recargo, Total) VALUES " +
                     "(@v, 1, @e, @me, 0, 0, @me), (@v, 2, @d, @md, 0, 0, @md)",
                     P("@v", venta), P("@e", idEfectivo), P("@me", efectivo), P("@d", idDebito), P("@md", debito));
        }

        private static int TurnoFijo(DateTime inicio, DateTime cierre, int empleado)
        {
            int id = Insertar("INSERT INTO TurnosCaja (FechaHoraInicio, FechaHoraCierre) VALUES (@i, @c)", P("@i", inicio), P("@c", cierre));
            Ejecutar("INSERT INTO TurnosCajaEmpleados (IdTurno, IdEmpleado) VALUES (@t, @e)", P("@t", id), P("@e", empleado));
            return id;
        }

        [Test]
        public void InformeDelTurno_SoloCuentaLoDeLaFranjaExacta_ConPagosMixtos()
        {
            var inicio = new DateTime(2002, 4, 10, 10, 15, 30);
            var cierre = new DateTime(2002, 4, 10, 14, 45, 10);
            TurnoCaja turno = _negocio.ObtenerTurno(TurnoFijo(inicio, cierre, CrearEmpleado()));

            VentaEfectivo(inicio.AddSeconds(-1), 1000m);   // un segundo antes de abrir: afuera
            VentaEfectivo(inicio, 10m);                    // justo al abrir: adentro
            VentaMixta(inicio.AddHours(2), 300m, 200m);    // en el medio, pago mixto: adentro
            VentaEfectivo(cierre, 20m);                    // justo al cerrar: adentro
            VentaEfectivo(cierre.AddSeconds(1), 2000m);    // un segundo después de cerrar: afuera

            InformeCaja informe = new Venta_Por_Producto_Negocio()
                .ObtenerResumenInforme(turno.FechaHoraInicio, turno.FechaHoraCierre.Value);

            Assert.That(informe.EfectivoVentas, Is.EqualTo(330m));
            Assert.That(informe.DesgloseMetodos.Single(m => m.Nombre == "Débito").Total, Is.EqualTo(200m));
            Assert.That(informe.VentasConPagoMixto, Is.EqualTo(1));
            Assert.That(informe.TotalGeneralRecaudado, Is.EqualTo(530m));
        }

        [Test]
        public void TurnosEncadenados_UnaVentaNuncaCaeEnLosDosInformes()
        {
            int ana = CrearEmpleado(), luis = CrearEmpleado();
            TurnoCaja primero = _negocio.IniciarTurno(ana);
            TurnoCaja cerrado = _negocio.CerrarEIniciar(primero.Id, luis);
            TurnoCaja segundo = _negocio.ObtenerTurnoAbierto();
            DateTime finSegundo = segundo.FechaHoraInicio.AddMinutes(5);

            // Los turnos son de "ahora": puede haber otras ventas de hoy en la base de pruebas, así que se mide la diferencia.
            var informes = new Venta_Por_Producto_Negocio();
            decimal primeroAntes = informes.ObtenerResumenInforme(cerrado.FechaHoraInicio, cerrado.FechaHoraCierre.Value).EfectivoVentas;
            decimal segundoAntes = informes.ObtenerResumenInforme(segundo.FechaHoraInicio, finSegundo).EfectivoVentas;

            VentaEfectivo(cerrado.FechaHoraCierre.Value, 7m);   // en el instante del cierre: solo en el primero
            VentaEfectivo(segundo.FechaHoraInicio, 11m);        // en el instante del nuevo inicio: solo en el segundo

            decimal primeroDespues = informes.ObtenerResumenInforme(cerrado.FechaHoraInicio, cerrado.FechaHoraCierre.Value).EfectivoVentas;
            decimal segundoDespues = informes.ObtenerResumenInforme(segundo.FechaHoraInicio, finSegundo).EfectivoVentas;

            Assert.That(primeroDespues - primeroAntes, Is.EqualTo(7m));
            Assert.That(segundoDespues - segundoAntes, Is.EqualTo(11m));
        }
    }
}
