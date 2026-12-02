using System.IO;
using Microsoft.Data.Sqlite;
using SpectroscopicAnalysis.Host.Correction;
using SpectroscopicAnalysis.Host.Data.Database;
using SpectroscopicAnalysis.Host.Data.Models;
using SpectroscopicAnalysis.Host.Data.Repositories;

namespace SpectroscopicAnalysis.Tests;

/// <summary>
/// 判定标准表（Grading_Standard）SQLite 集成测试：首次建表写入 51 个具体牌号（纯铝 8 + 铸造铝 43，无泛化行）、
/// 删行后重启不复活、存量旧库一次性增量补齐 GB/T 1173-2013（不复活已删旧牌号）、新增/查询/删除及唯一约束。
/// </summary>
public sealed class GradingStandardRepositoryTests
{
    [Fact]
    public void EnsureCreated_首次建表写入51个具体牌号且无泛化类别行()
    {
        var path = Path.Combine(Path.GetTempPath(), $"grading_{Guid.NewGuid():N}.db");
        try
        {
            var db = new Db(path);
            new DbInitializer(db).EnsureCreated();
            var repo = new GradingStandardRepository(db);

            var all = repo.GetAll();
            Assert.Equal(51, all.Count);
            Assert.Equal(8, all.Count(s => s.Category == CompositionStandards.RawAluminumAlloyPrefix));
            Assert.Equal(43, all.Count(s => s.Category == CompositionStandards.CastingAlloyPrefix));
            // 仅具体牌号入库，不存在泛化的 "GB/T 1196" 或 "GB/T 1173" 牌号名
            Assert.DoesNotContain(all, s => s.Grade.Contains("GB/T", StringComparison.OrdinalIgnoreCase));

            // 既有牌号限值完整往返（纯铝 Al99.70 与铸造铝 ZL101-S/ZL101H）
            var al9970 = repo.GetByAlloyType("纯铝-Al99.70");
            Assert.NotNull(al9970);
            Assert.Equal(99.70, al9970.AlMin);
            Assert.Equal(0.10, al9970.ElementLimits["Si"].Max);
            Assert.Equal(0.007, al9970.ElementLimits["Cu"].Max);
            Assert.Equal(3, al9970.ElementLimits["Cu"].Decimals);

            var zl101s = repo.GetByAlloyType("铸造铝-ZL101-S");
            Assert.NotNull(zl101s);
            Assert.Equal(6.50, zl101s.ElementLimits["Si"].Min);
            Assert.Equal(7.50, zl101s.ElementLimits["Si"].Max);
            Assert.Equal(0.5, zl101s.ElementLimits["Fe"].Max);
            Assert.Equal(1, zl101s.ElementLimits["Fe"].Decimals);

            var zl101h = repo.GetByAlloyType("铸造铝-ZL101H");
            Assert.NotNull(zl101h);
            Assert.Equal("ZL101A", zl101h.Alias);

            // 补齐的 GB/T 1173-2013 关键牌号抽查
            var zl102s = repo.GetByAlloyType("铸造铝-ZL102-S");
            var zl102j = repo.GetByAlloyType("铸造铝-ZL102-J");
            Assert.NotNull(zl102s);
            Assert.NotNull(zl102j);
            Assert.Equal("GB/T 1173-2013", zl102s.StandardCode);
            Assert.Equal(0.7, zl102s.ElementLimits["Fe"].Max);
            Assert.Equal(1.0, zl102j.ElementLimits["Fe"].Max);
            Assert.Equal(2.0, zl102s.TotalImpurityMax);
            Assert.Equal(2.2, zl102j.TotalImpurityMax);

            var zl118s = repo.GetByAlloyType("铸造铝-ZL118-S");
            var zl118j = repo.GetByAlloyType("铸造铝-ZL118-J");
            Assert.NotNull(zl118s);
            Assert.NotNull(zl118j);
            Assert.Equal(1.0, zl118s.TotalImpurityMax);
            Assert.Equal(1.5, zl118j.TotalImpurityMax);

            var zl205s = repo.GetByAlloyType("铸造铝-ZL205A-S");
            Assert.NotNull(zl205s);
            Assert.Equal(0.05, zl205s.ElementLimits["V"].Min);
            Assert.Equal(0.3, zl205s.ElementLimits["V"].Max);
            Assert.Equal(0.15, zl205s.ElementLimits["Fe"].Max);

            var zl402s = repo.GetByAlloyType("铸造铝-ZL402-S");
            Assert.NotNull(zl402s);
            // 表 1 主元素 Mn 0.2~0.5 必须保留，不能被表 2 杂质列覆盖
            Assert.Equal(0.2, zl402s.ElementLimits["Mn"].Min);
            Assert.Equal(0.5, zl402s.ElementLimits["Mn"].Max);
            Assert.Equal(1.35, zl402s.TotalImpurityMax);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void 删除牌号后重启EnsureCreated_不会重新恢复已删牌号()
    {
        var path = Path.Combine(Path.GetTempPath(), $"grading_del_{Guid.NewGuid():N}.db");
        try
        {
            var db = new Db(path);
            new DbInitializer(db).EnsureCreated();
            var repo = new GradingStandardRepository(db);
            var target = repo.GetByAlloyType("铸造铝-ZL201")!;

            repo.Delete(target.StandardId);
            Assert.Equal(50, repo.Count());

            // 模拟再次启动运行 EnsureCreated：不应复活已删除的 ZL201
            new DbInitializer(db).EnsureCreated();
            Assert.Equal(50, repo.Count());
            Assert.Null(repo.GetByAlloyType("铸造铝-ZL201"));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void 存量旧库升级EnsureCreated_一次性补齐34条且不复活已删旧牌号()
    {
        var path = Path.Combine(Path.GetTempPath(), $"grading_mig_{Guid.NewGuid():N}.db");
        try
        {
            var db = new Db(path);
            new DbInitializer(db).EnsureCreated();
            var repo = new GradingStandardRepository(db);

            // 模拟存量旧库状态：删掉新增的 34 条与用户曾手动删掉的 ZL201，并将 user_version 归零
            var supplementTypes = CompositionStandards.CreateGb1173SupplementStandards()
                .Select(s => s.AlloyType).ToHashSet(StringComparer.Ordinal);
            foreach (var s in repo.GetAll())
            {
                if (supplementTypes.Contains(s.AlloyType) || s.AlloyType == "铸造铝-ZL201")
                {
                    repo.Delete(s.StandardId);
                }
            }
            using (var conn = db.Open())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA user_version = 0;";
                cmd.ExecuteNonQuery();
            }
            Assert.Equal(16, repo.Count());

            // 升级启动：一次性补齐 34 条（16 + 34 = 50），旧删的 ZL201 绝不复活
            new DbInitializer(db).EnsureCreated();
            Assert.Equal(50, repo.Count());
            Assert.Null(repo.GetByAlloyType("铸造铝-ZL201"));
            Assert.NotNull(repo.GetByAlloyType("铸造铝-ZL102-S"));
            Assert.NotNull(repo.GetByAlloyType("铸造铝-ZL301"));
            Assert.NotNull(repo.GetByAlloyType("铸造铝-ZL402-J"));

            // 升级后用户删除某个新牌号再重启：同样不再复活
            var newTarget = repo.GetByAlloyType("铸造铝-ZL301")!;
            repo.Delete(newTarget.StandardId);
            new DbInitializer(db).EnsureCreated();
            Assert.Equal(49, repo.Count());
            Assert.Null(repo.GetByAlloyType("铸造铝-ZL301"));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void 新增自定义牌号_持久化往返且AlloyType唯一约束生效()
    {
        var path = Path.Combine(Path.GetTempPath(), $"grading_add_{Guid.NewGuid():N}.db");
        try
        {
            var db = new Db(path);
            new DbInitializer(db).EnsureCreated();
            var repo = new GradingStandardRepository(db);

            var custom = new GradingStandard
            {
                Category = CompositionStandards.WroughtAlloyPrefix,
                Grade = "6061",
                AlloyType = "变形铝-6061",
                DisplayName = "6061",
                StandardCode = "GB/T 3190",
                OtherSingleMax = 0.05,
                TotalImpurityMax = 0.15,
                ElementLimits = new Dictionary<string, ElementStandardSpec>
                {
                    ["Si"] = new(0.40, 0.80, 2),
                    ["Mg"] = new(0.80, 1.20, 2),
                    ["Fe"] = new(null, 0.70, 2),
                },
            };

            var id = repo.Insert(custom);
            Assert.True(id > 0);
            var loaded = repo.GetByAlloyType("变形铝-6061");
            Assert.NotNull(loaded);
            Assert.Equal(0.40, loaded.ElementLimits["Si"].Min);
            Assert.Equal(0.80, loaded.ElementLimits["Si"].Max);
            Assert.Equal(0.70, loaded.ElementLimits["Fe"].Max);

            // 重复 AlloyType 触发 SQLite UNIQUE 约束
            Assert.Throws<SqliteException>(() => repo.Insert(custom));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
