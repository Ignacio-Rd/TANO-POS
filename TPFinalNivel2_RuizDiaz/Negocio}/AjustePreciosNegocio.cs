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

                        var where = new List<string>();
                        var cmdUpd = new SqlCommand { Connection = cn, Transaction = tx };

                        switch (alcance.Tipo)
                        {
                            case "MARCA": where.Add("IdMarca = @idSel"); cmdUpd.Parameters.AddWithValue("@idSel", alcance.IdSeleccion); break;
                            case "RUBRO": if (alcance.IdSeleccion != 0) { where.Add("IdCategoria = @idSel"); cmdUpd.Parameters.AddWithValue("@idSel", alcance.IdSeleccion); } break;
                            case "CODIGO": where.Add("Codigo = @codigo"); cmdUpd.Parameters.AddWithValue("@codigo", alcance.Codigo); break;
                            default: throw new ArgumentException("Alcance desconocido: " + alcance.Tipo);
                        }
                        if (alcance.IdMarcaExcluida != 0)
                        {
                            where.Add("IdMarca <> @idMarcaEx");
                            cmdUpd.Parameters.AddWithValue("@idMarcaEx", alcance.IdMarcaExcluida);
                        }
                        for (int i = 0; i < alcance.CodigosExcluidos.Count; i++)
                        {
                            where.Add("Codigo <> @ex" + i);
                            cmdUpd.Parameters.AddWithValue("@ex" + i, alcance.CodigosExcluidos[i]);
                        }

                        cmdUpd.CommandText = update +
                            " OUTPUT @idAjuste, inserted.Id, inserted.Codigo, inserted.Nombre, " +
                            "ISNULL(deleted.PrecioCosto,0), ISNULL(inserted.PrecioCosto,0), ISNULL(deleted.Precio,0), ISNULL(inserted.Precio,0) " +
                            "INTO AJUSTES_PRECIOS_DETALLE (IdAjuste, IdArticulo, Codigo, Nombre, CostoAntes, CostoDespues, PrecioAntes, PrecioDespues)" +
                            (where.Count > 0 ? " WHERE " + string.Join(" AND ", where) : "");
                        cmdUpd.Parameters.AddWithValue("@idAjuste", idAjuste);
                        cmdUpd.Parameters.AddWithValue("@val", valor);
                        int tocados = cmdUpd.ExecuteNonQuery();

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

        private static string TextoExcepciones(AlcanceAjuste a)
        {
            var partes = new List<string>();
            if (a.IdMarcaExcluida != 0) partes.Add("Marca: " + a.MarcaExcluidaNombre);
            if (a.CodigosExcluidos.Count > 0) partes.Add("Códigos: " + string.Join(", ", a.CodigosExcluidos));
            return partes.Count == 0 ? null : string.Join(" | ", partes);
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
