using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using Negocio_.Calculos;
using Negocios;

namespace Negocio_
{
    // Qué artículos toca un cambio masivo y cuáles quedan afuera.
    public class AlcanceAjuste
    {
        public string Tipo { get; set; }            // "MARCA", "RUBRO", "CODIGO"
        public int IdSeleccion { get; set; }        // Id de marca o de rubro (0 = todos los rubros)
        public string Codigo { get; set; }          // solo para "CODIGO"
        public string Descripcion { get; set; }     // texto para el informe ("Marca: Coca")
        public int IdMarcaExcluida { get; set; }    // 0 = ninguna
        public string MarcaExcluidaNombre { get; set; }
        public List<string> CodigosExcluidos { get; set; } = new List<string>();

        // Los que el usuario sacó a mano de la lista "Productos a modificar" (con la X). Van por Id, no por código:
        // así también se puede quitar un artículo sin código. No tocan el "EXCEPTO CÓDIGOS" que escribió el usuario.
        public HashSet<int> IdsExcluidos { get; set; } = new HashSet<int>();
        public List<string> ExcluidosDescripcion { get; set; } = new List<string>();   // para el informe (código o nombre)

        // SQL Server acepta hasta 2100 parámetros por consulta: quitar a mano más que esto no tiene sentido.
        public const int MaximoExcluidosManuales = 2000;

        private static readonly char[] SeparadoresDeCodigos = { ',', ';', ' ', '\t', '\r', '\n' };

        // Lo que se escribe en "EXCEPTO CÓDIGOS": separa por coma (también punto y coma o espacio),
        // descarta vacíos (",,", coma al final) y repetidos. Sin texto devuelve una lista vacía.
        public static List<string> ParsearCodigos(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
                return new List<string>();

            return texto.Split(SeparadoresDeCodigos, StringSplitOptions.RemoveEmptyEntries)
                        .Select(c => c.Trim())
                        .Where(c => c.Length > 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
        }
    }

    // Un artículo tal como está hoy, para la lista "Productos a modificar" de la pantalla de cambio de precios.
    public class FilaVistaPrevia
    {
        public int Id { get; set; }
        public string Codigo { get; set; }
        public string Nombre { get; set; }
        public int Stock { get; set; }
        public decimal PrecioCosto { get; set; }
        public decimal? Precio { get; set; }        // la columna admite NULL
    }

    public class ResumenAjuste
    {
        public int Id { get; set; }
        public DateTime Fecha { get; set; }
        public string Usuario { get; set; }
        public string Alcance { get; set; }
        public string TipoAjuste { get; set; }
        public decimal Valor { get; set; }
        public string Excepciones { get; set; }
        public bool Revertido { get; set; }
        public DateTime? FechaRevertido { get; set; }
        public int CantidadArticulos { get; set; }
    }

    public class ResultadoRollback
    {
        public int Revertidos { get; set; }
        public int Omitidos { get; set; }   // artículos cuyo precio se tocó después del cambio: no se pisan
    }

    // Cambio masivo de precios con informe (antes/después por artículo) y deshacer del último cambio.
    public class AjustePreciosNegocio
    {
        public int Aplicar(AlcanceAjuste alcance, decimal valor, string tipoAjuste)
        {
            string update = AjusteDePrecios.SentenciaUpdate(tipoAjuste);

            using (var cn = new SqlConnection(ConexionConfig.Cadena))
            {
                cn.Open();
                using (var tx = cn.BeginTransaction())
                {
                    try
                    {
                        int idAjuste;
                        using (var cmd = new SqlCommand(
                            "INSERT INTO AJUSTES_PRECIOS (Usuario, Alcance, TipoAjuste, Valor, Excepciones) " +
                            "VALUES (@usu, @alc, @tipo, @val, @exc); SELECT CAST(SCOPE_IDENTITY() AS INT);", cn, tx))
                        {
                            cmd.Parameters.AddWithValue("@usu", Environment.UserName);
                            cmd.Parameters.AddWithValue("@alc", alcance.Descripcion ?? "");
                            cmd.Parameters.AddWithValue("@tipo", tipoAjuste);
                            cmd.Parameters.AddWithValue("@val", valor);
                            cmd.Parameters.AddWithValue("@exc", (object)TextoExcepciones(alcance) ?? DBNull.Value);
                            idAjuste = (int)cmd.ExecuteScalar();
                        }

                        int tocados;
                        using (var cmdUpd = new SqlCommand { Connection = cn, Transaction = tx })
                        {
                            cmdUpd.CommandText = update +
                                " OUTPUT @idAjuste, inserted.Id, inserted.Codigo, inserted.Nombre, " +
                                "ISNULL(deleted.PrecioCosto,0), ISNULL(inserted.PrecioCosto,0), ISNULL(deleted.Precio,0), ISNULL(inserted.Precio,0) " +
                                "INTO AJUSTES_PRECIOS_DETALLE (IdAjuste, IdArticulo, Codigo, Nombre, CostoAntes, CostoDespues, PrecioAntes, PrecioDespues)" +
                                Filtro(alcance, cmdUpd.Parameters);
                            cmdUpd.Parameters.AddWithValue("@idAjuste", idAjuste);
                            cmdUpd.Parameters.AddWithValue("@val", valor);
                            tocados = cmdUpd.ExecuteNonQuery();
                        }

                        if (tocados == 0)
                        {
                            tx.Rollback();
                            return 0;
                        }

                        tx.Commit();
                        return idAjuste;
                    }
                    catch
                    {
                        try { tx.Rollback(); } catch { }
                        throw;
                    }
                }
            }
        }

        // El WHERE que eligen los artículos de un cambio masivo. Lo usan Aplicar (el UPDATE) y VistaPrevia (la lista de la
        // pantalla): por eso lo que se ve en la lista es exactamente lo que se va a modificar. Todo va por parámetros.
        // Las excepciones no dejan afuera a los artículos sin código o sin marca: "excepto la marca X" no debe saltear
        // un artículo que no tiene marca (en SQL, NULL <> X no es verdadero y antes quedaban sin aumentar).
        // Devuelve "" (sin filtro: todos los rubros) o " WHERE ...".
        public static string Filtro(AlcanceAjuste alcance, SqlParameterCollection parametros)
        {
            if (alcance == null) throw new ArgumentNullException(nameof(alcance));

            var where = new List<string>();
            switch (alcance.Tipo)
            {
                case "MARCA":
                    where.Add("IdMarca = @idSel");
                    parametros.AddWithValue("@idSel", alcance.IdSeleccion);
                    break;
                case "RUBRO":
                    if (alcance.IdSeleccion != 0)
                    {
                        where.Add("IdCategoria = @idSel");
                        parametros.AddWithValue("@idSel", alcance.IdSeleccion);
                    }
                    break;
                case "CODIGO":
                    where.Add("Codigo = @codigo");
                    parametros.AddWithValue("@codigo", (object)alcance.Codigo ?? DBNull.Value);
                    break;
                default:
                    throw new ArgumentException("Alcance desconocido: " + alcance.Tipo);
            }

            if (alcance.IdMarcaExcluida != 0)
            {
                where.Add("(IdMarca IS NULL OR IdMarca <> @idMarcaEx)");
                parametros.AddWithValue("@idMarcaEx", alcance.IdMarcaExcluida);
            }

            List<string> codigos = alcance.CodigosExcluidos ?? new List<string>();
            if (codigos.Count > 0)
            {
                var nombres = new List<string>();
                for (int i = 0; i < codigos.Count; i++)
                {
                    nombres.Add("@ex" + i);
                    parametros.AddWithValue("@ex" + i, codigos[i]);
                }
                where.Add("(Codigo IS NULL OR Codigo NOT IN (" + string.Join(", ", nombres) + "))");
            }

            // Los quitados a mano de la lista (en los tres modos: marca, rubro y código).
            HashSet<int> ids = alcance.IdsExcluidos;
            if (ids != null && ids.Count > 0)
            {
                if (ids.Count > AlcanceAjuste.MaximoExcluidosManuales)
                    throw new InvalidOperationException("Quitaste demasiados productos de la lista (" + ids.Count +
                        "). Usá un filtro más chico (otro rubro o marca) o \"EXCEPTO CÓDIGOS\".");

                var nombres = new List<string>();
                int i = 0;
                foreach (int id in ids.OrderBy(x => x))
                {
                    nombres.Add("@idEx" + i);
                    parametros.AddWithValue("@idEx" + i, id);
                    i++;
                }
                where.Add("Id NOT IN (" + string.Join(", ", nombres) + ")");
            }

            return where.Count > 0 ? " WHERE " + string.Join(" AND ", where) : "";
        }

        // Los artículos que tocaría Aplicar con este alcance, con sus precios de hoy (ordenados por nombre).
        public List<FilaVistaPrevia> VistaPrevia(AlcanceAjuste alcance)
        {
            var filas = new List<FilaVistaPrevia>();
            using (var cn = new SqlConnection(ConexionConfig.Cadena))
            using (var cmd = new SqlCommand { Connection = cn })
            {
                cmd.CommandText = "SELECT Id, Codigo, Nombre, Stock, PrecioCosto, Precio FROM Articulos" +
                                  Filtro(alcance, cmd.Parameters) + " ORDER BY Nombre, Id";
                cn.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        filas.Add(new FilaVistaPrevia
                        {
                            Id = r.GetInt32(0),
                            Codigo = r.IsDBNull(1) ? "" : r.GetString(1),
                            Nombre = r.IsDBNull(2) ? "" : r.GetString(2),
                            Stock = r.GetInt32(3),
                            PrecioCosto = r.GetDecimal(4),
                            Precio = r.IsDBNull(5) ? (decimal?)null : r.GetDecimal(5)
                        });
                    }
                }
            }
            return filas;
        }

        // Lo que queda en AJUSTES_PRECIOS.Excepciones (NVARCHAR(500)) y se ve en el informe.
        internal const int LargoMaximoExcepciones = 500;

        internal static string TextoExcepciones(AlcanceAjuste a)
        {
            var partes = new List<string>();
            if (a.IdMarcaExcluida != 0) partes.Add("Marca: " + a.MarcaExcluidaNombre);
            if (a.CodigosExcluidos != null && a.CodigosExcluidos.Count > 0) partes.Add("Códigos: " + string.Join(", ", a.CodigosExcluidos));
            if (a.IdsExcluidos != null && a.IdsExcluidos.Count > 0)
            {
                List<string> quienes = a.ExcluidosDescripcion ?? new List<string>();
                partes.Add("Quitados de la lista (" + a.IdsExcluidos.Count + ")" +
                           (quienes.Count > 0 ? ": " + string.Join(", ", quienes) : ""));
            }
            if (partes.Count == 0) return null;

            string texto = string.Join(" | ", partes);
            return texto.Length <= LargoMaximoExcepciones ? texto : texto.Substring(0, LargoMaximoExcepciones - 1) + "…";
        }

        // El último cambio masivo registrado (esté o no revertido), o null si nunca hubo.
        public ResumenAjuste UltimoAjuste()
        {
            using (var cn = new SqlConnection(ConexionConfig.Cadena))
            using (var cmd = new SqlCommand(
                "SELECT TOP 1 A.Id, A.Fecha, A.Usuario, A.Alcance, A.TipoAjuste, A.Valor, A.Excepciones, A.Revertido, A.FechaRevertido, " +
                "(SELECT COUNT(*) FROM AJUSTES_PRECIOS_DETALLE D WHERE D.IdAjuste = A.Id) Cant " +
                "FROM AJUSTES_PRECIOS A ORDER BY A.Id DESC", cn))
            {
                cn.Open();
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return new ResumenAjuste
                    {
                        Id = r.GetInt32(0),
                        Fecha = r.GetDateTime(1),
                        Usuario = r.IsDBNull(2) ? "" : r.GetString(2),
                        Alcance = r.GetString(3),
                        TipoAjuste = r.GetString(4),
                        Valor = r.GetDecimal(5),
                        Excepciones = r.IsDBNull(6) ? null : r.GetString(6),
                        Revertido = r.GetBoolean(7),
                        FechaRevertido = r.IsDBNull(8) ? (DateTime?)null : r.GetDateTime(8),
                        CantidadArticulos = r.GetInt32(9)
                    };
                }
            }
        }

        public DataTable Detalle(int idAjuste)
        {
            var tabla = new DataTable();
            using (var cn = new SqlConnection(ConexionConfig.Cadena))
            using (var da = new SqlDataAdapter(
                "SELECT Codigo, Nombre, CostoAntes, CostoDespues, PrecioAntes, PrecioDespues " +
                "FROM AJUSTES_PRECIOS_DETALLE WHERE IdAjuste = @id ORDER BY Nombre", cn))
            {
                da.SelectCommand.Parameters.AddWithValue("@id", idAjuste);
                da.Fill(tabla);
            }
            return tabla;
        }

        // Deshace SOLO el último cambio masivo. Un artículo cuyo precio se modificó después del cambio no se pisa.
        public ResultadoRollback DeshacerUltimo()
        {
            using (var cn = new SqlConnection(ConexionConfig.Cadena))
            {
                cn.Open();
                using (var tx = cn.BeginTransaction())
                {
                    try
                    {
                        int id; bool revertido;
                        using (var cmd = new SqlCommand("SELECT TOP 1 Id, Revertido FROM AJUSTES_PRECIOS ORDER BY Id DESC", cn, tx))
                        using (var r = cmd.ExecuteReader())
                        {
                            if (!r.Read()) throw new InvalidOperationException("Todavía no hay cambios masivos para deshacer.");
                            id = r.GetInt32(0);
                            revertido = r.GetBoolean(1);
                        }
                        if (revertido)
                            throw new InvalidOperationException("El último cambio masivo ya fue deshecho. Solo se puede deshacer el último.");

                        int revertidos;
                        using (var cmd = new SqlCommand(
                            "UPDATE A SET A.PrecioCosto = D.CostoAntes, A.Precio = D.PrecioAntes " +
                            "FROM Articulos A INNER JOIN AJUSTES_PRECIOS_DETALLE D ON D.IdArticulo = A.Id " +
                            "WHERE D.IdAjuste = @id AND A.PrecioCosto = D.CostoDespues AND ISNULL(A.Precio,0) = D.PrecioDespues", cn, tx))
                        {
                            cmd.Parameters.AddWithValue("@id", id);
                            revertidos = cmd.ExecuteNonQuery();
                        }

                        int total;
                        using (var cmd = new SqlCommand("SELECT COUNT(*) FROM AJUSTES_PRECIOS_DETALLE WHERE IdAjuste = @id", cn, tx))
                        {
                            cmd.Parameters.AddWithValue("@id", id);
                            total = (int)cmd.ExecuteScalar();
                        }

                        using (var cmd = new SqlCommand("UPDATE AJUSTES_PRECIOS SET Revertido = 1, FechaRevertido = GETDATE() WHERE Id = @id", cn, tx))
                        {
                            cmd.Parameters.AddWithValue("@id", id);
                            cmd.ExecuteNonQuery();
                        }

                        tx.Commit();
                        return new ResultadoRollback { Revertidos = revertidos, Omitidos = total - revertidos };
                    }
                    catch
                    {
                        try { tx.Rollback(); } catch { }
                        throw;
                    }
                }
            }
        }
    }
}
