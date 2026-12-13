using System.Linq;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // El método FIADO se reconoce por su NOMBRE, no por un id fijo (antes el programa suponía que era el 11):
    // en una base reinstalada o recuperada donde FIADO tenga otro id, la deuda de los clientes tiene que seguir bien.
    [TestFixture]
    [Category("Integracion")]
    public class FiadoPorNombreIntegracionTests : BaseIntegracion
    {
        private static void InsertarVenta(decimal total, int idMetodo, int idCliente)
        {
            Ejecutar("INSERT INTO Ventas (Fecha, Total, id_metodo, IdCliente) VALUES (GETDATE(), @t, @m, @c)",
                     P("@t", total), P("@m", idMetodo), P("@c", idCliente));
        }

        [Test]
        public void IdsMetodoPago_Fiado_EsElIdDelMetodoLlamadoFIADO()
        {
            Assert.That(IdsMetodoPago.Fiado, Is.EqualTo(IdMetodo("FIADO")));
        }

        [Test]
        public void DeudaDelCliente_SeCalculaPorElNombreFIADO_AunqueNoSeaElId11()
        {
            int cliente = CrearCliente();

            // Se simula una base donde el viejo id deja de ser FIADO y FIADO pasa a tener otro id.
            int idViejo = IdMetodo("FIADO");
            Ejecutar("UPDATE metodos_de_pago SET metodo_pago = 'FIADO_VIEJO' WHERE id_metodo = @id", P("@id", idViejo));
            int idNuevo = Insertar("INSERT INTO metodos_de_pago (metodo_pago, porcentaje) VALUES ('FIADO', 0)");

            InsertarVenta(500m, idNuevo, cliente);   // fiado de verdad: cuenta
            InsertarVenta(300m, idViejo, cliente);   // ya no es FIADO: no cuenta como deuda

            decimal deuda = new ClienteNegocio().ObtenerDeudaActual(cliente);
            var historial = new ClienteNegocio().ListarHistorial(cliente);

            Assert.That(deuda, Is.EqualTo(500m));
            Assert.That(historial.Select(h => h.Total), Is.EquivalentTo(new[] { 500m }));
        }

        [Test]
        public void DeudaDelCliente_RestaLosPagosAlTotalFiado()
        {
            int cliente = CrearCliente();
            int fiado = IdMetodo("FIADO");
            InsertarVenta(400m, fiado, cliente);
            new ClienteNegocio().RegistrarPago(cliente, 150m, IdMetodo("Efectivo"));

            Assert.That(new ClienteNegocio().ObtenerDeudaActual(cliente), Is.EqualTo(250m));
        }
    }
}
