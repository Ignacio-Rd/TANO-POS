using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using Dominio;
using NUnit.Framework;
using TPFinalNivel2_RuizDiaz.Informes;

namespace POS.Pruebas.Unitarias
{
    // Informe de caja compartido (Ver informe de fondos, ver en pantalla y cierre del turno),
    // dibujado sobre un bitmap del tamaño de una hoja A4 (sin impresora).
    [TestFixture]
    [Category("Unitaria")]
    public class ImpresionInformeCajaTests
    {
        private static readonly DateTime Inicio = new DateTime(2026, 12, 19, 8, 15, 30);
        private static readonly DateTime Cierre = new DateTime(2026, 12, 19, 14, 2, 5);

        private static InformeCaja Informe(int metodos)
        {
            return new InformeCaja
            {
                EfectivoVentas = 1000m,
                DesgloseMetodos = Enumerable.Range(1, metodos)
                    .Select(i => new MetodoResumen { Nombre = "Medio " + i, Total = 100m * i, GastosVarios = 5m, PagosProveedores = 10m })
                    .ToList()
            };
        }

        private static TurnoCaja TurnoCerrado()
        {
            return new TurnoCaja
            {
                Id = 42,
                FechaHoraInicio = Inicio,
                FechaHoraCierre = Cierre,
                Cajeros = new List<Empleado> { new Empleado { Id = 1, Nombre = "Ana" }, new Empleado { Id = 2, Nombre = "Luis" } }
            };
        }

        private static int ImprimirTodo(ImpresionInformeCaja impresion)
        {
            var hoja = new Rectangle(0, 0, 827, 1169);
            var margenes = new Rectangle(50, 50, 727, 1069);
            impresion.Reiniciar();
            using (var bmp = new Bitmap(827, 1169))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.PageUnit = GraphicsUnit.Display;
                for (int hojas = 1; hojas <= 50; hojas++)
                {
                    var e = new PrintPageEventArgs(g, margenes, hoja, new PageSettings());
                    impresion.DibujarPagina(e);
                    if (!e.HasMorePages)
                        return hojas;
                }
            }
            Assert.Fail("la impresión no termina nunca");
            return -1;
        }

        [Test]
        public void UnMedioSinSalidas_UnaHoja()
        {
            var informe = new InformeCaja
            {
                EfectivoVentas = 1000m,
                DesgloseMetodos = new List<MetodoResumen> { new MetodoResumen { Nombre = "Débito", Total = 500m } }
            };
            var impresion = new ImpresionInformeCaja(informe, Inicio, Cierre);
            Assert.That(ImprimirTodo(impresion), Is.EqualTo(1));
        }

        [Test]
        public void MuchosMedios_VariasHojasYTermina()
        {
            var impresion = new ImpresionInformeCaja(Informe(25), Inicio, Cierre);
            Assert.That(ImprimirTodo(impresion), Is.GreaterThan(1));
        }

        // La vista previa dibuja las hojas y "Imprimir" las vuelve a dibujar: la segunda pasada tiene que salir igual.
        [Test]
        public void DibujarDosVeces_SaleLaMismaCantidadDeHojas()
        {
            var impresion = new ImpresionInformeCaja(Informe(25), Inicio, Cierre);
            int primera = ImprimirTodo(impresion);
            Assert.That(ImprimirTodo(impresion), Is.EqualTo(primera));
        }

        [Test]
        public void ParaTurno_TituloConElNumeroDeTurno()
        {
            var impresion = ImpresionInformeCaja.ParaTurno(Informe(1), TurnoCerrado());

            Assert.That(impresion.Titulo, Does.Contain("TURNO N° 42"));
            Assert.That(ImprimirTodo(impresion), Is.InRange(1, 2));
        }

        [Test]
        public void ParaTurno_ConElTurnoAbierto_NoSePuede()
        {
            TurnoCaja abierto = TurnoCerrado();
            abierto.FechaHoraCierre = null;

            Assert.Throws<InvalidOperationException>(() => ImpresionInformeCaja.ParaTurno(Informe(1), abierto));
        }

        [Test]
        public void Enganchar_NoCambiaElNombreDelDocumento()
        {
            // ServicioImpresion busca el trabajo en la cola por el nombre que le pone él.
            using (var documento = new PrintDocument { DocumentName = "Ticket POS abc" })
            {
                new ImpresionInformeCaja(Informe(1), Inicio, Cierre).Enganchar(documento);
                Assert.That(documento.DocumentName, Is.EqualTo("Ticket POS abc"));
            }
        }
    }
}
