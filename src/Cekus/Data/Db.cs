using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;

namespace Cekus.Data
{
    /// <summary>SQL Server erişimi için küçük yardımcılar.</summary>
    public static class Db
    {
        public static string BaglantiCumlesi { get; set; } = "";

        public static SqlConnection Ac()
        {
            var c = new SqlConnection(BaglantiCumlesi);
            c.Open();
            return c;
        }

        static SqlCommand Komut(SqlConnection c, SqlTransaction tx, string sql, (string Ad, object Deger)[] p)
        {
            var cmd = new SqlCommand(sql, c, tx) { CommandTimeout = 60 };
            if (p != null)
            {
                foreach (var (ad, deger) in p)
                {
                    if (deger == null || deger is DBNull)
                        cmd.Parameters.Add(new SqlParameter(ad, SqlDbType.NVarChar, 4000) { Value = DBNull.Value });
                    else
                        cmd.Parameters.AddWithValue(ad, deger);
                }
            }
            return cmd;
        }

        public static DataTable Tablo(string sql, params (string, object)[] p)
        {
            using var c = Ac();
            using var cmd = Komut(c, null, sql, p);
            using var da = new SqlDataAdapter(cmd);
            var dt = new DataTable();
            da.Fill(dt);
            return dt;
        }

        public static int Calistir(string sql, params (string, object)[] p)
        {
            using var c = Ac();
            using var cmd = Komut(c, null, sql, p);
            return cmd.ExecuteNonQuery();
        }

        public static object Deger(string sql, params (string, object)[] p)
        {
            using var c = Ac();
            using var cmd = Komut(c, null, sql, p);
            var o = cmd.ExecuteScalar();
            return o is DBNull ? null : o;
        }

        public static int Calistir(SqlConnection c, SqlTransaction tx, string sql, params (string, object)[] p)
        {
            using var cmd = Komut(c, tx, sql, p);
            return cmd.ExecuteNonQuery();
        }

        public static object Deger(SqlConnection c, SqlTransaction tx, string sql, params (string, object)[] p)
        {
            using var cmd = Komut(c, tx, sql, p);
            var o = cmd.ExecuteScalar();
            return o is DBNull ? null : o;
        }

        public static DataTable Tablo(SqlConnection c, SqlTransaction tx, string sql, params (string, object)[] p)
        {
            using var cmd = Komut(c, tx, sql, p);
            using var da = new SqlDataAdapter(cmd);
            var dt = new DataTable();
            da.Fill(dt);
            return dt;
        }

        /// <summary>
        /// Alan adı → değer sözlüğünden INSERT (id null ise) veya UPDATE cümlesi kurar ve çalıştırır; kaydın Id'sini döndürür.
        /// Alan adları programın kendi kodundan gelir (kullanıcı girdisi değildir).
        /// </summary>
        public static int Kaydet(SqlConnection c, SqlTransaction tx, string tablo, int? id, IDictionary<string, object> alanlar)
        {
            var p = new List<(string, object)>();
            int i = 0;
            var adlar = new List<string>();
            foreach (var kv in alanlar)
            {
                adlar.Add(kv.Key);
                p.Add(($"@p{i++}", kv.Value));
            }
            if (id == null)
            {
                var sql = $"INSERT INTO dbo.[{tablo}]({string.Join(",", adlar.ConvertAll(a => $"[{a}]"))}) OUTPUT INSERTED.Id VALUES({string.Join(",", p.ConvertAll(x => x.Item1))})";
                return Convert.ToInt32(Deger(c, tx, sql, p.ToArray()));
            }
            var set = new List<string>();
            for (int k = 0; k < adlar.Count; k++) set.Add($"[{adlar[k]}]={p[k].Item1}");
            p.Add(("@id", id.Value));
            Calistir(c, tx, $"UPDATE dbo.[{tablo}] SET {string.Join(",", set)} WHERE Id=@id", p.ToArray());
            return id.Value;
        }

        public static int Kaydet(string tablo, int? id, IDictionary<string, object> alanlar)
        {
            using var c = Ac();
            return Kaydet(c, null, tablo, id, alanlar);
        }
    }

    /// <summary>DataGrid'de doğrudan düzenlenip kaydedilebilen tablo (SqlCommandBuilder ile).</summary>
    public sealed class DuzenlenebilirTablo
    {
        readonly SqlDataAdapter _da;
        readonly SqlCommandBuilder _cb;
        readonly Dictionary<string, object> _varsayilan;

        public DataTable Tablo { get; private set; }

        public DuzenlenebilirTablo(string select, Dictionary<string, object> varsayilan = null)
        {
            _da = new SqlDataAdapter(select, new SqlConnection(Db.BaglantiCumlesi))
            {
                MissingSchemaAction = MissingSchemaAction.AddWithKey
            };
            _cb = new SqlCommandBuilder(_da);
            _varsayilan = varsayilan;
            Yenile();
        }

        public void Yenile()
        {
            var dt = new DataTable();
            _da.Fill(dt);
            if (_varsayilan != null)
                foreach (var kv in _varsayilan)
                    if (dt.Columns.Contains(kv.Key))
                        dt.Columns[kv.Key].DefaultValue = kv.Value;
            Tablo = dt;
        }

        public int Kaydet() => _da.Update(Tablo);
    }
}
