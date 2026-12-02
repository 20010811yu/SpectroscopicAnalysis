using Microsoft.Data.Sqlite;
using SpectroscopicAnalysis.Host.Data.Database;
using SpectroscopicAnalysis.Host.Data.Models;
using SpectroscopicAnalysis.Host.Data.Repositories;

namespace SpectroscopicAnalysis.Host.Data;

/// <summary>
/// 演示种子数据：标样按电解铝厂行业标配（设置样 3、控制样 6 低/中/高各 2、类型标准化样 8 合金系列，
/// 总 17 块；架位对齐货架示意 A01–E05）；单事务、幂等，仅空库注入。
/// </summary>
public sealed class SeedData
{
    private readonly Db _db;
    private readonly ISctSampleRepository _samples;

    public SeedData(Db db, ISctSampleRepository samples)
    {
        _db = db;
        _samples = samples;
    }

    /// <summary>
    /// 仅空库首次注入演示数据：两张主档表（SCT_Sample 与 Production_Sample）都为空才播种。
    /// 库中一旦有数据（含删除后残留）不再重播——删除的数据不会在下次启动恢复；生产数据由人工录入替代。
    /// </summary>
    public void SeedIfEmpty()
    {
        using var conn = _db.Open();
        foreach (var table in new[] { "SCT_Sample", "Production_Sample" })
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM {table}";
            if ((long)cmd.ExecuteScalar()! > 0)
            {
                return;     // 任一主档表非空即视为已有数据，不播种
            }
        }

        SeedDemo();
    }

    /// <summary>操作日志种子行数（无外键表，承担大部分数据量；标样收敛到 17 块标配后由本表保住全表总量 > 10 万行）。</summary>
    private const int LogSeedCount = 80000;

    /// <summary>生产样种子条数（配套扩容；每 Completed 样再带 1~2 条分析结果）。</summary>
    private const int ProductionSeedTargetCount = 10000;

    /// <summary>
    /// 注入演示样品与各子表数据（INSERT OR IGNORE 幂等，单事务）。
    /// 标样配置按电解铝厂行业标准（任务清单补充）：设置样 3 块（2–4）、控制样 6 块低/中/高各 2（3–6）、
    /// 类型标准化样 8 个合金系列（5–10），总 17 块（12–25）；架位全部落在货架示意 A01–E05（RackDirectory 5×5）。
    /// </summary>
    public void SeedDemo()
    {
        var samples = new List<SctSample>
        {
            // 设置样（Setting-up/漂移校正样）×3：适中含量、稳定性好，日常标准化用
            new() { SampleId = "SUS-101", SampleType = SampleType.SettingUp, RackPosition = "A01", InitialThickness = 12.0, CurrentThickness = 11.8, MinThickness = 8.0, UsageCount = 18, MaxUsageCount = 50, Status = SampleStatus.Normal, LastUseTime = DateTime.Parse("2026-11-09 08:02"), LastHeightCheckTime = DateTime.Parse("2026-11-08 08:00") },
            new() { SampleId = "SUS-102", SampleType = SampleType.SettingUp, RackPosition = "A02", InitialThickness = 11.5, CurrentThickness = 11.4, MinThickness = 8.0, UsageCount = 12, MaxUsageCount = 50, Status = SampleStatus.Normal, LastUseTime = DateTime.Parse("2026-11-09 09:40"), LastHeightCheckTime = DateTime.Parse("2026-11-07 08:00") },
            new() { SampleId = "SUS-103", SampleType = SampleType.SettingUp, RackPosition = "A03", InitialThickness = 12.0, CurrentThickness = 8.5, MinThickness = 8.0, UsageCount = 48, MaxUsageCount = 50, Status = SampleStatus.NeedMeasure, LastUseTime = DateTime.Parse("2026-11-09 10:12"), LastHeightCheckTime = DateTime.Parse("2026-11-05 14:20") },
            // 控制样/检查样（Control Sample）×6：覆盖纯铝/变形铝/铸造铝三大类别牌号，与生产样/类型标准化样一致
            new() { SampleId = "CTL-101", SampleType = SampleType.Control, AlloyType = "纯铝-Al99.85", RackPosition = "B01", InitialThickness = 17.0, CurrentThickness = 16.9, MinThickness = 6.0, UsageCount = 22, MaxUsageCount = 60, Status = SampleStatus.Normal, LastHeightCheckTime = DateTime.Parse("2026-11-06 08:00") },
            new() { SampleId = "CTL-102", SampleType = SampleType.Control, AlloyType = "纯铝-Al99.70", RackPosition = "B02", InitialThickness = 17.5, CurrentThickness = 17.5, MinThickness = 6.0, UsageCount = 0, MaxUsageCount = 60, Status = SampleStatus.Normal },
            new() { SampleId = "CTL-103", SampleType = SampleType.Control, AlloyType = "变形铝-1060", RackPosition = "B03", InitialThickness = 19.0, CurrentThickness = 18.6, MinThickness = 6.0, UsageCount = 41, MaxUsageCount = 60, Status = SampleStatus.Normal, LastHeightCheckTime = DateTime.Parse("2026-11-08 08:00") },
            new() { SampleId = "CTL-104", SampleType = SampleType.Control, AlloyType = "变形铝-3003", RackPosition = "B04", InitialThickness = 18.5, CurrentThickness = 18.2, MinThickness = 6.0, UsageCount = 15, MaxUsageCount = 60, Status = SampleStatus.Normal, LastHeightCheckTime = DateTime.Parse("2026-11-04 08:00") },
            new() { SampleId = "CTL-105", SampleType = SampleType.Control, AlloyType = "铸造铝-ZL101-S", RackPosition = "B05", InitialThickness = 18.0, CurrentThickness = 17.8, MinThickness = 6.0, UsageCount = 9, MaxUsageCount = 60, Status = SampleStatus.Normal, LastHeightCheckTime = DateTime.Parse("2026-11-08 08:00") },
            new() { SampleId = "CTL-106", SampleType = SampleType.Control, AlloyType = "铸造铝-ZL104-S", RackPosition = "C01", InitialThickness = 18.0, CurrentThickness = 17.6, MinThickness = 6.0, UsageCount = 30, MaxUsageCount = 60, Status = SampleStatus.Normal, LastHeightCheckTime = DateTime.Parse("2026-11-03 08:00") },
            // 类型标准化样（Type Standardization）×8：覆盖纯铝/变形铝/铸造铝三大类别，AlloyType 与
            // 注册表单合成格式一致（"类别-牌号"，如"纯铝-Al99.70"/"铸造铝-ZL104-S"），保证生产样合金切换可精确匹配
            new() { SampleId = "TS-AL9985", SampleType = SampleType.TypeStd, AlloyType = "纯铝-Al99.85", RackPosition = "C02", InitialThickness = 15.0, CurrentThickness = 14.7, MinThickness = 7.0, UsageCount = 28, MaxUsageCount = 40, Status = SampleStatus.Normal, LastHeightCheckTime = DateTime.Parse("2026-10-30 16:00") },
            new() { SampleId = "TS-AL9970", SampleType = SampleType.TypeStd, AlloyType = "纯铝-Al99.70", RackPosition = "C03", InitialThickness = 16.0, CurrentThickness = 15.5, MinThickness = 7.0, UsageCount = 8, MaxUsageCount = 40, Status = SampleStatus.Normal, LastHeightCheckTime = DateTime.Parse("2026-11-02 09:30") },
            new() { SampleId = "TS-1060", SampleType = SampleType.TypeStd, AlloyType = "变形铝-1060", RackPosition = "C04", InitialThickness = 15.5, CurrentThickness = 15.2, MinThickness = 7.0, UsageCount = 20, MaxUsageCount = 40, Status = SampleStatus.Normal, LastHeightCheckTime = DateTime.Parse("2026-11-01 09:30") },
            new() { SampleId = "TS-3003", SampleType = SampleType.TypeStd, AlloyType = "变形铝-3003", RackPosition = "C05", InitialThickness = 16.0, CurrentThickness = 15.2, MinThickness = 7.0, UsageCount = 12, MaxUsageCount = 40, Status = SampleStatus.Normal, LastHeightCheckTime = DateTime.Parse("2026-11-01 09:30") },
            new() { SampleId = "TS-5052", SampleType = SampleType.TypeStd, AlloyType = "变形铝-5052", RackPosition = "D01", InitialThickness = 15.0, CurrentThickness = 14.9, MinThickness = 7.0, UsageCount = 5, MaxUsageCount = 40, Status = SampleStatus.Normal },
            new() { SampleId = "TS-6063", SampleType = SampleType.TypeStd, AlloyType = "变形铝-6063", RackPosition = "D02", InitialThickness = 16.5, CurrentThickness = 16.0, MinThickness = 7.0, UsageCount = 35, MaxUsageCount = 40, Status = SampleStatus.Normal, LastHeightCheckTime = DateTime.Parse("2026-10-28 16:00") },
            new() { SampleId = "TS-ZL101S", SampleType = SampleType.TypeStd, AlloyType = "铸造铝-ZL101-S", RackPosition = "D03", InitialThickness = 16.0, CurrentThickness = 15.6, MinThickness = 7.0, UsageCount = 17, MaxUsageCount = 40, Status = SampleStatus.Normal, LastHeightCheckTime = DateTime.Parse("2026-11-05 09:30") },
            new() { SampleId = "TS-ZL104S", SampleType = SampleType.TypeStd, AlloyType = "铸造铝-ZL104-S", RackPosition = "D04", InitialThickness = 16.0, CurrentThickness = 15.2, MinThickness = 7.0, UsageCount = 12, MaxUsageCount = 40, Status = SampleStatus.Normal, LastHeightCheckTime = DateTime.Parse("2026-11-01 09:30") },
        };

        using var conn = _db.Open();
        using var tx = conn.BeginTransaction();

        foreach (var s in samples)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT OR IGNORE INTO SCT_Sample (SampleID, SampleType, AlloyType, RackPosition,
                    InitialThickness, CurrentThickness, MinThickness, UsageCount, MaxUsageCount,
                    Status, LastUseTime, LastHeightCheckTime, IsActive)
                VALUES ($id, $type, $alloy, $rack, $initThk, $curThk, $minThk, $usage, $maxUsage,
                    $status, $lastUse, $lastHeight, 1)
                """;
            cmd.Parameters.AddWithValue("$id", s.SampleId);
                cmd.Parameters.AddWithValue("$type", s.SampleType);
            cmd.Parameters.AddWithValue("$alloy", (object?)s.AlloyType ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$rack", (object?)s.RackPosition ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$initThk", s.InitialThickness);
            cmd.Parameters.AddWithValue("$curThk", s.CurrentThickness);
            cmd.Parameters.AddWithValue("$minThk", s.MinThickness);
            cmd.Parameters.AddWithValue("$usage", s.UsageCount);
            cmd.Parameters.AddWithValue("$maxUsage", s.MaxUsageCount);
            cmd.Parameters.AddWithValue("$status", s.Status);
            cmd.Parameters.AddWithValue("$lastUse", (object?)s.LastUseTime?.ToString("yyyy-MM-dd HH:mm:ss") ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$lastHeight", (object?)s.LastHeightCheckTime?.ToString("yyyy-MM-dd HH:mm:ss") ?? DBNull.Value);
            cmd.ExecuteNonQuery();
        }

        // 设置样-102 标准值（演示）
        InsertCertifiedValue(conn, tx, "SUS-102", "Si", 0.0812, 0.0008);
        InsertCertifiedValue(conn, tx, "SUS-102", "Fe", 0.2045, 0.0015);
        InsertCertifiedValue(conn, tx, "SUS-102", "Cu", 0.0018, 0.0002);

        // 控制样-103 控制限（±2σ 示例）
        InsertControlLimit(conn, tx, "CTL-103", "Si", 0.90, 0.70, "Sigma");
        InsertControlLimit(conn, tx, "CTL-103", "Fe", 0.28, 0.14, "Sigma");
        InsertControlLimit(conn, tx, "CTL-103", "Mg", 1.05, 0.85, "Sigma");

        // 批量子表数据：标准值/控制限/校正系数/操作日志各 ≥5000 行（确定性生成）
        SeedBulkSubTables(conn, tx, samples);

        // 生产样独立档案表：≥10000 条（多日期入库）+ 分析结果（每样 1~2 条）
        SeedProductionSamples(conn, tx);

        tx.Commit();
    }

    /// <summary>
    /// 批量生成子表演示数据（确定性：按索引取模，每次种子一致；标样为 17 块行业标配，见 SeedDemo）：
    /// 标准值 = 每样品 2 个元素 × 17 样品 = 34 行；
    /// 控制限 = 6 块控制样 × 5 元素（轮转）= 30 行；
    /// 校正系数 = 4 方法 × 10 元素 × 125 版本 = 5000 行（来源轮转设置样/类型标准化样共 11 块）；
    /// 操作日志 = 80000 行（轮转类型/结果状态，时间递减，样品轮转 17 块）。
    /// </summary>
    private static void SeedBulkSubTables(SqliteConnection conn, SqliteTransaction tx, List<SctSample> samples)
    {
        var elements = new[] { "Si", "Fe", "Cu", "Mg", "Mn", "Zn", "Cr", "Ni", "Ti", "V" };
        var methods = new[] { "GB/T 7999-A", "GB/T 7999-B", "ASTM E1251-A", "ASTM E1251-B" };
        var opTypes = new[] { "Standardization", "ControlCheck", "HeightMeasure" };
        var controlSamples = samples.Where(s => s.SampleType == SampleType.Control).ToList();
        var baseTime = DateTime.Parse("2026-11-10 08:00");

        // 标准值：每个样品 2 个元素（轮转取元素表），34 行
        for (var i = 0; i < samples.Count; i++)
        {
            var s = samples[i];
            InsertCertifiedValue(conn, tx, s.SampleId, elements[i % elements.Length], 0.05 + (i % 90) / 100.0, 0.001 + (i % 5) / 10000.0);
            InsertCertifiedValue(conn, tx, s.SampleId, elements[(i + 3) % elements.Length], 0.10 + (i % 50) / 100.0, 0.002 + (i % 3) / 10000.0);
        }

        // 控制限：6 块控制样 × 5 个元素（轮转）= 30 行
        for (var i = 0; i < controlSamples.Count; i++)
        {
            var s = controlSamples[i];
            for (var j = 0; j < 5; j++)
            {
                var element = elements[(i + j) % elements.Length];
                var upper = 0.60 + ((i + j) % 20) / 20.0;
                var limitType = ((i + j) % 3) switch { 0 => "Sigma", 1 => "Percent", _ => "Absolute" };
                InsertControlLimit(conn, tx, s.SampleId, element, upper, upper - 0.20, limitType);
            }
        }

        // 校正系数：4 方法 × 10 元素 × 125 版本 = 5000 行（来源必填，轮转控样/类型标准化样）
        SeedCoefficients(conn, tx, samples);

        // 操作日志：80000 行（类型/结果轮转，时间按小时递减，关联样品轮转；无外键表承担主要数据量）
        for (var i = 0; i < LogSeedCount; i++)
        {
            var opType = opTypes[i % opTypes.Length];
            var status = (i % 10) switch { 8 => "Warning", 9 => "Fail", _ => "Success" };
            var reason = opType switch
            {
                "Standardization" => i % 4 == 0 ? "类型标准化超期" : "累计激发次数到达",
                "ControlCheck" => i % 3 == 0 ? "定时插入" : "人工触发",
                _ => "测高提醒触发",
            };
            var sampleId = samples[i % samples.Count].SampleId;   // 操作日志轮转引用 17 块标配标样
            InsertOperationLog(conn, tx, i + 1, sampleId, opType, reason,
                baseTime.AddHours(-i).ToString("yyyy-MM-dd HH:mm:ss"), status);
        }
    }

    /// <summary>
    /// 校正系数表为空时重填演示系数（幂等）：来源仅控样/类型标准化样两类、必填（轮转分配），
    /// 有效性仅生效时间最新版本为当前有效（IsCurrent）。配合 DbInitializer 的一次性旧表重建使用。
    /// </summary>
    public void SeedCoefficientsIfEmpty()
    {
        using var conn = _db.Open();
        using (var count = conn.CreateCommand())
        {
            count.CommandText = "SELECT COUNT(*) FROM CorrectionCoefficient";
            if ((long)count.ExecuteScalar()! > 0)
            {
                return;     // 已有数据不重填（含用户录入的真实系数）
            }
        }

        // 来源样品：仅控样与类型标准化样（任务清单硬性约束；DB 触发器同规则强制）
        var sources = new List<SctSample>();
        using (var query = conn.CreateCommand())
        {
            query.CommandText = "SELECT SampleID, SampleType FROM SCT_Sample WHERE SampleType IN ('SettingUp','TypeStd')";
            using var reader = query.ExecuteReader();
            while (reader.Read())
            {
                sources.Add(new SctSample
                {
                    SampleId = reader.GetString(0),
                    SampleType = reader.GetString(1),
                });
            }
        }

        if (sources.Count == 0)
        {
            return;         // 无来源样品可引用，留待样品录入后再填
        }

        using var tx = conn.BeginTransaction();
        SeedCoefficients(conn, tx, sources);
        tx.Commit();
    }

    /// <summary>生成演示校正系数：4 方法 × 10 元素 × 125 版本 = 5000 行；来源必填（控样/类型标准化样轮转）；IsCurrent 仅最新版本为 1。</summary>
    private static void SeedCoefficients(SqliteConnection conn, SqliteTransaction tx, List<SctSample> candidates)
    {
        // 来源仅允许控样/类型标准化样（任务清单硬性约束；DB 触发器同规则强制）
        var sources = candidates.Where(s => s.SampleType is SampleType.SettingUp or SampleType.TypeStd).ToList();
        if (sources.Count == 0)
        {
            return;
        }

        var elements = new[] { "Si", "Fe", "Cu", "Mg", "Mn", "Zn", "Cr", "Ni", "Ti", "V" };
        var methods = new[] { "GB/T 7999-A", "GB/T 7999-B", "ASTM E1251-A", "ASTM E1251-B" };
        var baseTime = DateTime.Parse("2026-11-10 08:00");

        foreach (var method in methods)
        {
            foreach (var element in elements)
            {
                for (var v = 1; v <= 125; v++)
                {
                    InsertCoefficient(conn, tx, method, element, 1.0 + (v % 50) / 100.0, -0.5 + (v % 30) / 100.0,
                        baseTime.AddDays(-125 + v).ToString("yyyy-MM-dd HH:mm:ss"),
                        sources[v % sources.Count].SampleId,
                        v == 125, v);
                }
            }
        }
    }

    private static void InsertCertifiedValue(SqliteConnection conn, SqliteTransaction tx, string sampleId, string element, double value, double uncertainty)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT OR IGNORE INTO SCT_CertifiedValue (SampleID, Element, CertifiedValue, Unit, Uncertainty)
            VALUES ($sid, $element, $value, '%', $unc)
            """;
        cmd.Parameters.AddWithValue("$sid", sampleId);
        cmd.Parameters.AddWithValue("$element", element);
        cmd.Parameters.AddWithValue("$value", value);
        cmd.Parameters.AddWithValue("$unc", uncertainty);
        cmd.ExecuteNonQuery();
    }

    private static void InsertControlLimit(SqliteConnection conn, SqliteTransaction tx, string sampleId, string element, double upper, double lower, string limitType)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT OR IGNORE INTO ControlLimit (SampleID, Element, UpperLimit, LowerLimit, LimitType)
            VALUES ($sid, $element, $upper, $lower, $type)
            """;
        cmd.Parameters.AddWithValue("$sid", sampleId);
        cmd.Parameters.AddWithValue("$element", element);
        cmd.Parameters.AddWithValue("$upper", upper);
        cmd.Parameters.AddWithValue("$lower", lower);
        cmd.Parameters.AddWithValue("$type", limitType);
        cmd.ExecuteNonQuery();
    }

    /// <summary>插入校正系数（版本化；不含操作者字段——身份内容已移除）。</summary>
    private static void InsertCoefficient(SqliteConnection conn, SqliteTransaction tx, string methodId, string element,
        double slope, double intercept, string effectiveTime, string? sourceSampleId, bool isCurrent, int version)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT OR IGNORE INTO CorrectionCoefficient (MethodID, Element, Slope, Intercept, EffectiveTime,
                SourceSampleID, IsCurrent, Version)
            VALUES ($method, $element, $slope, $intercept, $time, $source, $current, $version)
            """;
        cmd.Parameters.AddWithValue("$method", methodId);
        cmd.Parameters.AddWithValue("$element", element);
        cmd.Parameters.AddWithValue("$slope", slope);
        cmd.Parameters.AddWithValue("$intercept", intercept);
        cmd.Parameters.AddWithValue("$time", effectiveTime);
        cmd.Parameters.AddWithValue("$source", (object?)sourceSampleId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$current", isCurrent ? 1 : 0);
        cmd.Parameters.AddWithValue("$version", version);
        cmd.ExecuteNonQuery();
    }

    /// <summary>插入操作日志（审计留痕，全字段演示值）。</summary>
    private static void InsertOperationLog(SqliteConnection conn, SqliteTransaction tx, long logId, string sampleId,
        string opType, string triggerReason, string operationTime, string resultStatus)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT OR IGNORE INTO SCT_OperationLog (LogID, SampleID, OperationType, TriggerReason,
                RawIntensity, MeasuredConc, CorrectedConc, IsPass, ThicknessBefore, ThicknessAfter,
                CoeffBefore, CoeffAfter, OperationTime, ResultStatus)
            VALUES ($logId, $sid, $opType, $reason, $raw, $measured, $corrected, $isPass,
                $thkBefore, $thkAfter, $coeffBefore, $coeffAfter, $time, $status)
            """;
        cmd.Parameters.AddWithValue("$logId", logId);
        cmd.Parameters.AddWithValue("$sid", sampleId);
        cmd.Parameters.AddWithValue("$opType", opType);
        cmd.Parameters.AddWithValue("$reason", triggerReason);
        cmd.Parameters.AddWithValue("$raw", $"{{\"I\":{1000 + logId % 500}.5,\"Bg\":{80 + logId % 20}.2}}");
        cmd.Parameters.AddWithValue("$measured", $"{{\"Si\":{0.1 + logId % 50 / 100.0:0.00}}}");
        cmd.Parameters.AddWithValue("$corrected", $"{{\"Si\":{0.1 + logId % 45 / 100.0:0.00}}}");
        cmd.Parameters.AddWithValue("$isPass", resultStatus == "Success" ? 1 : 0);
        cmd.Parameters.AddWithValue("$thkBefore", 10.0 + logId % 100 / 10.0);
        cmd.Parameters.AddWithValue("$thkAfter", 9.9 + logId % 90 / 10.0);
        cmd.Parameters.AddWithValue("$coeffBefore", "{\"a\":1.05,\"b\":-0.20}");
        cmd.Parameters.AddWithValue("$coeffAfter", "{\"a\":1.06,\"b\":-0.21}");
        cmd.Parameters.AddWithValue("$time", operationTime);
        cmd.Parameters.AddWithValue("$status", resultStatus);
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// 生产样演示数据（确定性）：10000 条生产样（入库时间近 30 天内多日期分布；架位落生产样独立编号空间 P01–P25，
    /// 不占 SCT 货架 A01–E05；与标样占用互不冲突）
    /// + 每样 1~2 条分析结果（共约 7500 条，原始/校正后双存、系数版本可追溯）。
    /// </summary>
    private static void SeedProductionSamples(SqliteConnection conn, SqliteTransaction tx)
    {
        // 牌号轮转：与类型标准化样 8 个系列一致（"类别-牌号"格式，纯铝/变形铝/铸造铝），保证合金切换类型标准化可匹配
        var alloys = new[]
        {
            "纯铝-Al99.85", "纯铝-Al99.70", "变形铝-1060", "变形铝-3003",
            "变形铝-5052", "变形铝-6063", "铸造铝-ZL101-S", "铸造铝-ZL104-S",
        };
        var methods = new[] { "GB/T 7999-A", "ASTM E1251-A" };
        var baseTime = DateTime.Parse("2026-11-10 08:00");

        for (var seq = 1; seq <= ProductionSeedTargetCount; seq++)
        {
            // 状态轮转：10 个一组 [待分析×5, 已完成×5]；每组第 10 个为"分析失败回退待分析"样（记录失败原因）
            var status = seq % 10 <= 5 ? ProductionStatus.Pending : ProductionStatus.Completed;
            var failureReason = seq % 10 == 0 ? "激发异常，光谱强度不稳定，需重新分析" : null;
            var created = baseTime.AddDays(-(seq % 30)).AddMinutes(seq % 1440); // 近 30 天多日期分布
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = """
                    INSERT OR IGNORE INTO Production_Sample (SampleID, SampleType, AlloyType,
                        RackPosition, AssociatedMethod, Status, CreatedTime, Remark, FailureReason)
                    VALUES ($id, 'Production', $alloy, $rack, $method, $status, $created, $remark, $failure)
                    """;
                cmd.Parameters.AddWithValue("$id", $"PRD-G{seq:000}");
                cmd.Parameters.AddWithValue("$alloy", alloys[seq % alloys.Length]);
                cmd.Parameters.AddWithValue("$rack", $"P{seq % 25 + 1:00}");   // 生产样独立编号空间 P01–P25 循环复用
                cmd.Parameters.AddWithValue("$method", methods[seq % methods.Length]);
                cmd.Parameters.AddWithValue("$status", status);
                cmd.Parameters.AddWithValue("$created", created.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.Parameters.AddWithValue("$failure", (object?)failureReason ?? DBNull.Value);
                cmd.Parameters.AddWithValue("$remark", seq % 20 == 0 ? "加急样品" : "常规生产分析");
                cmd.ExecuteNonQuery();
            }

            // 分析结果：仅已完成样生成（每样 1~2 条）；待分析样无结果——分析失败意味着本次测量未产生有效数据，同样不落结果
            if (status != ProductionStatus.Completed)
            {
                continue;
            }
            var resultCount = seq % 2 + 1;
            for (var r = 0; r < resultCount; r++)
            {
                var measured = 0.10 + seq % 80 / 100.0 + r * 0.01;
                var corrected = measured * (1.0 + (seq % 15 - 7) / 200.0);
                var resultStatus = seq % 9 == 0 ? AnalysisResultStatus.Warning : AnalysisResultStatus.Success;
                var isPass = resultStatus == AnalysisResultStatus.Success;
                using var cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                // 元素值确定性生成：Si/Fe 给实测+校正值（牌号相关演示浓度），Cu/Mg 低浓度轮转，其余元素留空（NULL）
                var measuredSi = 0.05 + seq % 60 / 100.0;
                var measuredFe = 0.10 + seq % 40 / 100.0;
                var correctedSi = measuredSi * (1.0 + (seq % 15 - 7) / 200.0);
                var correctedFe = measuredFe * (1.0 + (seq % 12 - 5) / 200.0);
                var hasCu = seq % 3 == 0;
                var hasMg = seq % 4 == 0;
                var elementCols = "Measured_Si, Corrected_Si, Measured_Fe, Corrected_Fe, " +
                    (hasCu ? "Measured_Cu, Corrected_Cu, " : "") + (hasMg ? "Measured_Mg, Corrected_Mg, " : "");
                var elementVals = $"$msi, $csi, $mfe, $cfe, " + (hasCu ? "$mcu, $ccu, " : "") + (hasMg ? "$mmg, $cmg, " : "");
                cmd.CommandText = $"""
                    INSERT INTO Analysis_Result (SampleID, RawIntensity,
                        {elementCols}
                        CoeffVersion, IsPass, ResultStatus, ArchivePosition, OperationTime)
                    VALUES ($id, $raw,
                        {elementVals}
                        $coeff, $pass, $status, $archive, $time)
                    """;
                cmd.Parameters.AddWithValue("$id", $"PRD-G{seq:000}");
                cmd.Parameters.AddWithValue("$raw", $"{{\"Si\":{1000 + seq % 500}.5,\"Fe\":{200 + seq % 90}.2}}");
                cmd.Parameters.AddWithValue("$msi", measuredSi);
                cmd.Parameters.AddWithValue("$csi", correctedSi);
                cmd.Parameters.AddWithValue("$mfe", measuredFe);
                cmd.Parameters.AddWithValue("$cfe", correctedFe);
                if (hasCu)
                {
                    cmd.Parameters.AddWithValue("$mcu", 0.001 + seq % 5 / 100.0);
                    cmd.Parameters.AddWithValue("$ccu", 0.001 + seq % 4 / 100.0);
                }
                if (hasMg)
                {
                    cmd.Parameters.AddWithValue("$mmg", 0.002 + seq % 6 / 100.0);
                    cmd.Parameters.AddWithValue("$cmg", 0.002 + seq % 5 / 100.0);
                }
                cmd.Parameters.AddWithValue("$coeff", seq % 125 + 1);
                cmd.Parameters.AddWithValue("$pass", isPass ? 1 : 0);
                cmd.Parameters.AddWithValue("$status", resultStatus);
                cmd.Parameters.AddWithValue("$archive", $"A-{seq % 40:00}-{r + 1}");
                cmd.Parameters.AddWithValue("$time", created.AddMinutes(5 + r).ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.ExecuteNonQuery();
            }
        }
    }
}
