using System;
using System.Collections.Generic;
using Dominio;
using Negocios;

namespace Negocio_
{
    // "Informe de artículos": qué artículos se vendieron en un período, cuántas unidades de cada uno y cuánto stock les queda.
    // Cuenta las unidades que salieron con cualquier medio de pago (las fiadas también), igual que "Ventas por producto".
    // Las ventas eliminadas no cuentan: se borran de Ventas y pasan a la auditoría.
    public class InformeArticulosNegocio
    {
        // Una fila por artículo (agrupado por Id), ordenado por nombre. Los artículos sin ventas en el período no aparecen.
        // Usa @desde y @hasta, que cada método define (como parámetros o calculados en el servidor).
        private const string ConsultaVendidos = @"
SELECT
    A.Codigo,
    A.Nombre,
    A.Descripcion,
    SUM(VP.Cantidad) AS CantidadVendida,
    A.Stock AS StockActual
FROM Venta_Por_Producto VP
INNER JOIN Ventas V ON VP.IdVenta = V.Id
INNER JOIN ARTICULOS A ON VP.IdArticulo = A.Id
WHERE V.Fecha >= @desde
  AND V.Fecha <= @hasta
GROUP BY A.Id, A.Codigo, A.Nombre, A.Descripcion, A.Stock
HAVING SUM(VP.Cantidad) > 0
ORDER BY A.Nombre, A.Codigo";

        // Lo vendido en las últimas 24 horas hasta este momento, con la hora del servidor (GETDATE()).
        public List<ArticuloVendido> ListarVendidosUltimas24Horas()
        {
            AccesoDATOS datos = new AccesoDATOS();
            datos.SetearConsultaClear(@"
DECLARE @hasta DATETIME = GETDATE();
DECLARE @desde DATETIME = DATEADD(HOUR, -24, @hasta);" + ConsultaVendidos);
            return Leer(datos);
        }

        // Lo vendido entre dos momentos (ambos incluidos).
        public List<ArticuloVendido> ListarVendidos(DateTime desde, DateTime hasta)
        {
            if (desde > hasta)
                throw new ArgumentException("El inicio del período no puede ser posterior al fin.", nameof(desde));

            AccesoDATOS datos = new AccesoDATOS();
            datos.SetearConsultaClear(ConsultaVendidos);
            datos.setearParametro("@desde", desde);
            datos.setearParametro("@hasta", hasta);
            return Leer(datos);
        }

        private static List<ArticuloVendido> Leer(AccesoDATOS datos)
        {
            var lista = new List<ArticuloVendido>();
            try
            {
                datos.EjecutarLectura();
                while (datos.Lector.Read())
                {
                    lista.Add(new ArticuloVendido
                    {
                        Codigo = datos.Lector["Codigo"] as string ?? "",
                        Nombre = datos.Lector["Nombre"] as string ?? "",
                        Descripcion = datos.Lector["Descripcion"] as string ?? "",
                        CantidadVendida = Convert.ToInt32(datos.Lector["CantidadVendida"]),
                        StockActual = Convert.ToInt32(datos.Lector["StockActual"])
                    });
                }
                return lista;
            }
            finally
            {
                datos.CerrarConexion();
            }
        }
    }
}
