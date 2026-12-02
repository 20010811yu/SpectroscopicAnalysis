using Microsoft.Data.Sqlite;
using SpectroscopicAnalysis.Host.Data.Database;
using SpectroscopicAnalysis.Host.Data.Models;

namespace SpectroscopicAnalysis.Host.Data.Repositories;

/// <summary>判定标准仓储 SQLite 实现（参数化 SQL + 事务写库，开发规范第 5 节）。</summary>
public sealed class GradingStandardRepository : IGradingStandardRepository
{
    private const string SelectColumns =
        "StandardID, Category, Grade, AlloyType, DisplayName, Alias, StandardCode, SortOrder, " +
        "AlMin, OtherSingleMax, OtherSingleDecimals, TotalImpurityMax, TotalImpurityDecimals, " +
        "SiMin, SiMax, SiDecimals, FeMin, FeMax, FeDecimals, CuMin, CuMax, CuDecimals, " +
        "MgMin, MgMax, MgDecimals, ZnMin, ZnMax, ZnDecimals, MnMin, MnMax, MnDecimals, " +
        "TiMin, TiMax, TiDecimals, VMin, VMax, VDecimals, GaMin, GaMax, GaDecimals";

    private readonly Db _db;

    public GradingStandardRepository(Db db) => _db = db;

    /// <inheritdoc />
    public IReadOnlyList<GradingStandard> GetAll()
    {
        var list = new List<GradingStandard>();
        using var conn = _db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"""
            SELECT {SelectColumns}
            FROM Grading_Standard
            ORDER BY CASE Category WHEN '纯铝' THEN 1 WHEN '铸造铝' THEN 2 WHEN '变形铝' THEN 3 ELSE 4 END,
                     SortOrder, StandardID
            """;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(Map(reader));
        }

        return list;
    }

    /// <inheritdoc />
    public GradingStandard? GetByAlloyType(string alloyType)
    {
        using var conn = _db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT {SelectColumns} FROM Grading_Standard WHERE AlloyType = $alloy";
        cmd.Parameters.AddWithValue("$alloy", alloyType);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    /// <inheritdoc />
    public long Insert(GradingStandard standard)
    {
        using var conn = _db.Open();
        using var tx = conn.BeginTransaction();
        var id = InsertCore(conn, tx, standard, ignoreDuplicate: false);
        tx.Commit();
        return id;
    }

    /// <inheritdoc />
    public void Delete(long standardId)
    {
        using var conn = _db.Open();
        using var tx = conn.BeginTransaction();
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM Grading_Standard WHERE StandardID = $id";
        cmd.Parameters.AddWithValue("$id", standardId);
        cmd.ExecuteNonQuery();
        tx.Commit();
    }

    /// <inheritdoc />
    public int Count()
    {
        using var conn = _db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM Grading_Standard";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    /// <summary>在既有事务内写入单条判定标准（供仓储 Insert 与 DbInitializer 首次建表初始化共用）。</summary>
    internal static long InsertCore(SqliteConnection conn, SqliteTransaction tx, GradingStandard s, bool ignoreDuplicate)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        var verb = ignoreDuplicate ? "INSERT OR IGNORE" : "INSERT";
        cmd.CommandText = $"""
            {verb} INTO Grading_Standard (
                Category, Grade, AlloyType, DisplayName, Alias, StandardCode, SortOrder,
                AlMin, OtherSingleMax, OtherSingleDecimals, TotalImpurityMax, TotalImpurityDecimals,
                SiMin, SiMax, SiDecimals, FeMin, FeMax, FeDecimals, CuMin, CuMax, CuDecimals,
                MgMin, MgMax, MgDecimals, ZnMin, ZnMax, ZnDecimals, MnMin, MnMax, MnDecimals,
                TiMin, TiMax, TiDecimals, VMin, VMax, VDecimals, GaMin, GaMax, GaDecimals
            ) VALUES (
                $cat, $grade, $alloy, $disp, $alias, $code, $sort,
                $alMin, $otherMax, $otherDec, $totalMax, $totalDec,
                $SiMin, $SiMax, $SiDec, $FeMin, $FeMax, $FeDec, $CuMin, $CuMax, $CuDec,
                $MgMin, $MgMax, $MgDec, $ZnMin, $ZnMax, $ZnDec, $MnMin, $MnMax, $MnDec,
                $TiMin, $TiMax, $TiDec, $VMin, $VMax, $VDec, $GaMin, $GaMax, $GaDec
            );
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$cat", s.Category);
        cmd.Parameters.AddWithValue("$grade", s.Grade);
        cmd.Parameters.AddWithValue("$alloy", s.AlloyType);
        cmd.Parameters.AddWithValue("$disp", (object?)s.DisplayName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$alias", (object?)s.Alias ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$code", s.StandardCode);
        cmd.Parameters.AddWithValue("$sort", s.SortOrder);
        cmd.Parameters.AddWithValue("$alMin", (object?)s.AlMin ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$otherMax", (object?)s.OtherSingleMax ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$otherDec", s.OtherSingleDecimals);
        cmd.Parameters.AddWithValue("$totalMax", (object?)s.TotalImpurityMax ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$totalDec", s.TotalImpurityDecimals);

        foreach (var el in GradingStandard.ElementNames)
        {
            var has = s.ElementLimits.TryGetValue(el, out var spec) && spec is not null && (spec.Min is not null || spec.Max is not null);
            cmd.Parameters.AddWithValue($"${el}Min", has && spec!.Min is not null ? spec.Min.Value : DBNull.Value);
            cmd.Parameters.AddWithValue($"${el}Max", has && spec!.Max is not null ? spec.Max.Value : DBNull.Value);
            cmd.Parameters.AddWithValue($"${el}Dec", has ? spec!.Decimals : DBNull.Value);
        }

        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    private static GradingStandard Map(SqliteDataReader r)
    {
        var item = new GradingStandard
        {
            StandardId = r.GetInt64(0),
            Category = r.GetString(1),
            Grade = r.GetString(2),
            AlloyType = r.GetString(3),
            DisplayName = r.IsDBNull(4) ? null : r.GetString(4),
            Alias = r.IsDBNull(5) ? null : r.GetString(5),
            StandardCode = r.GetString(6),
            SortOrder = r.GetInt32(7),
            AlMin = r.IsDBNull(8) ? null : r.GetDouble(8),
            OtherSingleMax = r.IsDBNull(9) ? null : r.GetDouble(9),
            OtherSingleDecimals = r.GetInt32(10),
            TotalImpurityMax = r.IsDBNull(11) ? null : r.GetDouble(11),
            TotalImpurityDecimals = r.GetInt32(12),
        };

        var col = 13;
        foreach (var el in GradingStandard.ElementNames)
        {
            var min = r.IsDBNull(col) ? (double?)null : r.GetDouble(col);
            var max = r.IsDBNull(col + 1) ? (double?)null : r.GetDouble(col + 1);
            var dec = r.IsDBNull(col + 2) ? 2 : r.GetInt32(col + 2);
            if (min is not null || max is not null)
            {
                item.ElementLimits[el] = new ElementStandardSpec(min, max, dec);
            }

            col += 3;
        }

        return item;
    }
}
