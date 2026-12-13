using System;
using System.Data.SqlClient;
using Dominio;
using Negocio_;
using Negocios;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // Regresión: la capa de negocio relanzaba los errores con "throw ex;", que BORRA la pila de llamadas:
    // el registro de errores decía que todo había fallado en la línea del throw y no mostraba dónde ocurrió de verdad.
    // Con "throw;" la pila llega hasta la consulta que falló.
    [TestFixture]
    [Category("Integracion")]
    public class ErroresConservanOrigenTests : BaseConexion
    {
        [Test]
        public void AgregarMarca_ConUnNombreMasLargoQueLaColumna_ElErrorConservaDondeOcurrio()
        {
            var marca = new Marca { Descripcion = new string('x', 200) };   // MARCAS.Descripcion admite 50

            var error = Assert.Throws<SqlException>(() => new MarcasNegocio().agregarMarca(marca));

            Assert.That(error.StackTrace, Does.Contain("agregarMarca"));
            Assert.That(error.StackTrace, Does.Contain("EjecutarAccion"), "la pila debe llegar hasta el acceso a datos");
            Assert.That(error.StackTrace, Does.Contain("System.Data.SqlClient"), "y hasta la llamada a la base");
        }

        [Test]
        public void AgregarProveedor_ConUnNombreMasLargoQueLaColumna_ElErrorConservaDondeOcurrio()
        {
            var proveedor = new Proveedor { Nombre = new string('p', 300) };   // PROVEEDORES.Nombre admite 100

            var error = Assert.Throws<SqlException>(() => new ProveedorNegocio().agregar(proveedor));

            Assert.That(error.StackTrace, Does.Contain("EjecutarAccion"));
            Assert.That(error.StackTrace, Does.Contain("System.Data.SqlClient"));
        }
    }
}
