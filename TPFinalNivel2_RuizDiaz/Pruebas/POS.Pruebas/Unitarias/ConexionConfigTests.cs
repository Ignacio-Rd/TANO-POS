using System;
using System.Configuration;
using Negocios;
using NUnit.Framework;

namespace POS.Pruebas.Unitarias
{
    // Sin la cadena de conexión en el .config el programa no debe conectarse "por las suyas" a una base escrita en el código.
    [TestFixture]
    [NUnit.Framework.Category("Unitaria")]
    public class ConexionConfigTests
    {
        [Test]
        public void Resolver_SinLaConexionConfigurada_LanzaUnErrorClaro()
        {
            var error = Assert.Throws<InvalidOperationException>(() => ConexionConfig.Resolver(null));

            StringAssert.Contains("CatalogoDB", error.Message);
            StringAssert.Contains(".config", error.Message);
        }

        [TestCase("")]
        [TestCase("   ")]
        public void Resolver_ConUnaCadenaVacia_LanzaUnErrorClaro(string vacia)
        {
            var configurada = new ConnectionStringSettings("CatalogoDB", vacia);

            Assert.Throws<InvalidOperationException>(() => ConexionConfig.Resolver(configurada));
        }

        [Test]
        public void Resolver_ConUnaCadenaValida_LaDevuelveTalCual()
        {
            var configurada = new ConnectionStringSettings("CatalogoDB", "server=.\\OTRA; database=MI_BASE; integrated security=true");

            Assert.That(ConexionConfig.Resolver(configurada), Is.EqualTo("server=.\\OTRA; database=MI_BASE; integrated security=true"));
        }

        [Test]
        public void Cadena_EnLasPruebas_ViniendoDelAppConfig_ApuntaALaBaseDePruebas()
        {
            // Las pruebas traen su propio app.config: la conexión sale de ahí y nunca de la base de producción.
            Assert.That(ConexionConfig.Cadena, Does.Contain("CATALOGO_DB_TEST"));
        }
    }
}
